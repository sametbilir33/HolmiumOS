using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class ListView : Control
    {
        private const int HeaderHeight = 26;
        private const int RowHeight = 30;
        private const int IconColumnWidth = 28;

        private readonly List<string[]> _rows = new List<string[]>();
        private int _scrollOffset;
        private bool _wasLeftDown;
        private bool _draggingScrollThumb;
        private int _scrollDragOffset;
        private Canvas? _viewCache;
        private int _lastWidth = -1;
        private int _lastHeight = -1;
        private int _lastColumnCount = -1;
        private int _lastRowCount = -1;

        public List<string> Columns { get; } = new List<string>();
        public IReadOnlyList<string[]> Rows => _rows;
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, string[]>? OnSelectedIndexChanged;
        private Func<int, string[], BitmapIcon?>? _itemIconProvider;
        public Func<int, string[], BitmapIcon?>? ItemIconProvider
        {
            get => _itemIconProvider;
            set
            {
                if (_itemIconProvider == value)
                    return;

                _itemIconProvider = value;
                Invalidate();
            }
        }

        private int VisibleRowCount => Math.Max(0, (Height - HeaderHeight - 4) / RowHeight);
        private bool HasVerticalScroll => _rows.Count > VisibleRowCount && VisibleRowCount > 0;

        private void GetScrollThumbBounds(out int y, out int height)
        {
            int trackHeight = Math.Max(1, Height - HeaderHeight - 6);
            height = Math.Min(trackHeight, Math.Max(16, trackHeight * VisibleRowCount / _rows.Count));
            int scrollRange = Math.Max(1, _rows.Count - VisibleRowCount);
            y = HeaderHeight + 3 + (trackHeight - height) * _scrollOffset / scrollRange;
        }

        public ListView(int x, int y, int width, int height) : base(x, y, width, height)
        {
        }

        public override void Invalidate()
        {
            _cacheDirty = true;
            base.Invalidate();
        }

        public void AddRow(params string[] values)
        {
            _rows.Add(values ?? Array.Empty<string>());
            Invalidate();
        }

        public void Clear()
        {
            _rows.Clear();
            SelectedIndex = -1;
            _scrollOffset = 0;
            _draggingScrollThumb = false;
            _wasLeftDown = false;
            Invalidate();
        }

        public void SelectIndex(int index)
        {
            if (index < 0 || index >= _rows.Count)
                return;

            SelectedIndex = index;
            Focused = true;
            OnSelectedIndexChanged?.Invoke(index, _rows[index]);
            Invalidate();
        }

        public void ScrollBy(int rows)
        {
            int maximumOffset = Math.Max(0, _rows.Count - VisibleRowCount);
            int nextOffset = Math.Clamp(_scrollOffset + rows, 0, maximumOffset);
            if (nextOffset == _scrollOffset)
                return;

            ScrollTo(nextOffset);
        }

        private void ScrollTo(int offset)
        {
            int maximumOffset = Math.Max(0, _rows.Count - VisibleRowCount);
            int nextOffset = Math.Clamp(offset, 0, maximumOffset);
            if (nextOffset == _scrollOffset)
                return;

            _scrollOffset = nextOffset;
            Invalidate();
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);

            bool justPressed = leftDown && !_wasLeftDown;
            _wasLeftDown = leftDown;
            if (!leftDown)
                _draggingScrollThumb = false;

            if (!HasVerticalScroll)
                return;

            if (Hovered && MouseManager.ScrollDelta != 0 && HasVerticalScroll)
            {
                ScrollBy(MouseManager.ScrollDelta * 3);
                MouseManager.ResetScrollDelta();
            }

            GetScrollThumbBounds(out int thumbY, out int thumbHeight);
            bool overScrollTrack = Contains(mouseX, mouseY) && mouseX >= X + Width - 9;
            if (justPressed && overScrollTrack)
            {
                int absoluteThumbY = Y + thumbY;
                if (mouseY >= absoluteThumbY && mouseY < absoluteThumbY + thumbHeight)
                {
                    _draggingScrollThumb = true;
                    _scrollDragOffset = mouseY - absoluteThumbY;
                }
                else
                {
                    int page = Math.Max(1, VisibleRowCount);
                    ScrollBy(mouseY < absoluteThumbY ? -page : page);
                }
            }

            if (_draggingScrollThumb && leftDown)
            {
                int trackHeight = Math.Max(1, Height - HeaderHeight - 6);
                int thumbTravel = Math.Max(0, trackHeight - thumbHeight);
                int thumbTop = Math.Clamp(mouseY - Y - HeaderHeight - 3 - _scrollDragOffset, 0, thumbTravel);
                int maximumOffset = Math.Max(1, _rows.Count - VisibleRowCount);
                ScrollTo(thumbTravel == 0 ? 0 : (int)((long)thumbTop * maximumOffset / thumbTravel));
            }
        }

        public override void Click()
        {
            ClickAt(MouseManager.X, MouseManager.Y);
        }

        public override void ClickAt(int mouseX, int mouseY)
        {
            SelectAt(mouseX - X, mouseY - Y);
        }

        public void HandleAbsoluteClick(int mouseX, int mouseY, int absoluteListX, int absoluteListY)
        {
            SelectAt(mouseX - absoluteListX, mouseY - absoluteListY);
        }

        public int GetRowIndexAtAbsolute(int mouseX, int mouseY, int absoluteListX, int absoluteListY)
        {
            int relativeX = mouseX - absoluteListX;
            int relativeY = mouseY - absoluteListY;
            if (relativeX < 0 || relativeX >= Width || relativeY < HeaderHeight + 2 || relativeY >= Height) return -1;
            if (HasVerticalScroll && relativeX >= Width - 9) return -1;
            int row = _scrollOffset + (relativeY - HeaderHeight - 2) / RowHeight;
            return row >= 0 && row < _rows.Count && row - _scrollOffset < VisibleRowCount ? row : -1;
        }

        private void SelectAt(int relativeX, int relativeY)
        {
            if (relativeX < 0 || relativeX >= Width ||
                relativeY < HeaderHeight + 2 || relativeY >= Height)
                return;

            if (HasVerticalScroll && relativeX >= Width - 9)
                return;

            int row = _scrollOffset + (relativeY - HeaderHeight - 2) / RowHeight;
            if (row < _scrollOffset ||
                row >= _rows.Count ||
                row - _scrollOffset >= VisibleRowCount)
                return;

            SelectIndex(row);
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            if (_viewCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastColumnCount != Columns.Count ||
                _lastRowCount != _rows.Count ||
                _cacheDirty)
            {
                RebuildCache();
            }

            if (_viewCache != null)
                canvas.DrawCanvas(_viewCache, X, Y);
        }

        private void RebuildCache()
        {
            if (_viewCache == null || _viewCache.Width != Width || _viewCache.Height != Height)
                _viewCache = new Canvas(Width, Height);

            _viewCache.Clear(Color.Transparent);
            int originalX = X;
            int originalY = Y;
            try
            {
                X = 0;
                Y = 0;
                DrawContent(_viewCache);
            }
            finally
            {
                X = originalX;
                Y = originalY;
            }

            _lastWidth = Width;
            _lastHeight = Height;
            _lastColumnCount = Columns.Count;
            _lastRowCount = _rows.Count;
            _cacheDirty = false;
        }

        private void DrawContent(Canvas canvas)
        {
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface);
            ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.SurfaceHover,
                X + 1, Y + 1, Width - 2, Math.Min(HeaderHeight, Height - 2), 5f);

            int iconWidth = ItemIconProvider == null ? 0 : IconColumnWidth;
            int scrollbarWidth = HasVerticalScroll ? 9 : 0;
            int contentWidth = Math.Max(0, Width - 8 - iconWidth - scrollbarWidth);
            int columnCount = Math.Max(1, Columns.Count);
            int baseColumnWidth = contentWidth / columnCount;
            int extraWidth = contentWidth % columnCount;
            int columnX = X + 4 + iconWidth;

            for (int column = 0; column < columnCount; column++)
            {
                int columnWidth = baseColumnWidth + (column < extraWidth ? 1 : 0);
                if (column < Columns.Count)
                {
                    ControlVisuals.TextAt(canvas,
                        ControlVisuals.Ellipsis(Columns[column] ?? "", columnWidth - 8),
                        ControlVisuals.Text, columnX + 4, Y + 5);
                }

                if (column > 0)
                    canvas.DrawLine(ControlVisuals.Border, columnX, Y + 3, columnX, Y + HeaderHeight - 2);

                columnX += columnWidth;
            }

            int visibleRows = VisibleRowCount;
            int rowTop = Y + HeaderHeight + 2;
            for (int visibleRow = 0; visibleRow < visibleRows; visibleRow++)
            {
                int rowIndex = _scrollOffset + visibleRow;
                if (rowIndex >= _rows.Count)
                    break;

                int rowY = rowTop + visibleRow * RowHeight;
                bool selected = rowIndex == SelectedIndex;
                if (selected)
                {
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.AccentSoft,
                        X + 3, rowY, Width - 6 - scrollbarWidth, RowHeight - 1, 4f);
                }

                string[] values = _rows[rowIndex];
                BitmapIcon? icon = ItemIconProvider?.Invoke(rowIndex, values);
                if (icon != null)
                    icon.Draw(canvas, X + 6, rowY + 4, 22);

                int valueX = X + 4 + iconWidth;
                for (int column = 0; column < columnCount; column++)
                {
                    int columnWidth = baseColumnWidth + (column < extraWidth ? 1 : 0);
                    if (column < values.Length)
                    {
                        ControlVisuals.TextAt(canvas,
                            ControlVisuals.Ellipsis(values[column] ?? "", columnWidth - 8),
                            selected ? ControlVisuals.Text : ControlVisuals.Muted,
                            valueX + 4, rowY + 7);
                    }

                    valueX += columnWidth;
                }

                if (visibleRow < visibleRows - 1 && rowIndex < _rows.Count - 1)
                    canvas.DrawLine(ControlVisuals.Border, X + 4, rowY + RowHeight - 1,
                        X + Width - 5 - scrollbarWidth, rowY + RowHeight - 1);
            }

            if (HasVerticalScroll)
            {
                GetScrollThumbBounds(out int thumbY, out int thumbHeight);
                ControlVisuals.FillRoundedRectAA(canvas,
                    Hovered ? ControlVisuals.Accent : ControlVisuals.Border,
                    X + Width - 6, Y + thumbY, 3, thumbHeight, 1.5f);
            }
        }
    }
}
