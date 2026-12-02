using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI;

namespace HolmiumOS.GUI.Controls
{
    public class ListBox : Control
    {
        private readonly List<string> items = new List<string>();

        public IReadOnlyList<string> Items => items;
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, string>? OnSelectedIndexChanged;
        public Action<int, string>? OnItemDrag;
        public Func<int, string, BitmapIcon?>? ItemIconProvider { get; set; }

        private const int ItemHeight = 36;
        private const float CornerRadius = 8f;
        private const float ItemRadius = 5f;

        private static readonly Color BackgroundColor = Color.FromArgb(38, 38, 42);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color SelectedColor = Color.FromArgb(53, 132, 228);
        private static readonly Color White = Color.FromArgb(255, 255, 255);

        private Canvas? _boxCache;
        private int _lastWidth;
        private int _lastHeight;
        private int _lastSelectedIndex = -2;
        private int _lastItemCount = -1;
        private bool _lastFocused;
        private int _scrollOffset;
        private int _lastScrollOffset = -1;
        private bool _draggingScrollThumb;
        private bool _scrollThumbHovered;
        private bool _lastScrollThumbHovered;
        private int _scrollDragOffset;
        private bool _wasLeftDown;
        private int _dragStartIndex = -1;
        private int _dragStartX;
        private int _dragStartY;
        private bool _dragStarted;

        private int VisibleItemCount => Math.Max(0, (Height - 4) / ItemHeight);
        private bool HasVerticalScroll => items.Count > VisibleItemCount && VisibleItemCount > 0;

        private void GetScrollThumbBounds(out int x, out int y, out int width, out int height)
        {
            int trackHeight = Math.Max(1, Height - 8);
            height = Math.Min(trackHeight, Math.Max(20, trackHeight * VisibleItemCount / items.Count));
            int scrollRange = Math.Max(1, items.Count - VisibleItemCount);
            y = 4 + (trackHeight - height) * _scrollOffset / scrollRange;
            x = Math.Max(2, Width - 7);
            width = 4;
        }

        public ListBox(int x, int y, int width, int height) : base(x, y, width, height)
        {
            _lastWidth = width;
            _lastHeight = height;
        }

        private void RebuildCache()
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            Color borderColor = Focused ? ActiveBorderColor : BorderColor;

            ControlVisuals.FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);

            int visibleCount = VisibleItemCount;
            int textHeight = ControlVisuals.TextHeight();

            for (int i = 0; i < visibleCount && i < items.Count; i++)
            {
                int itemY = 2 + i * ItemHeight;
                int itemIndex = _scrollOffset + i;
                if (itemIndex >= items.Count)
                    break;

                bool selected = itemIndex == SelectedIndex;

                if (selected)
                {
                    int pillW = Math.Max(0, Width - 6);
                    int pillH = Math.Min(ItemHeight, Height - itemY - 2);
                    if (pillW > 0 && pillH > 0)
                        ControlVisuals.FillRoundedRectAA(_boxCache, SelectedColor, 3, itemY, pillW, pillH, Math.Min(ItemRadius, pillH / 2f));
                }

                Color textColor = selected ? White : ControlVisuals.Text;
                int textY = itemY + (ItemHeight - textHeight) / 2;
                int textX = 10;
                int availableWidth = Math.Max(0, Width - 24);
                BitmapIcon? icon = ItemIconProvider?.Invoke(itemIndex, items[itemIndex]);
                if (icon != null)
                {
                    icon.Draw(_boxCache, 10, itemY + 6, 24);
                    textX = 40;
                    availableWidth = Math.Max(0, Width - textX - 14);
                }

                string label = ControlVisuals.Ellipsis(items[itemIndex] ?? "", availableWidth);

                ControlVisuals.TextAt(_boxCache, label, textColor, textX, textY);
            }

            if (HasVerticalScroll)
            {
                GetScrollThumbBounds(out int thumbX, out int thumbY, out int thumbWidth, out int thumbHeight);
                int drawWidth = _scrollThumbHovered ? 7 : thumbWidth;
                int drawHeight = _scrollThumbHovered
                    ? Math.Min(Math.Max(1, Height - 8), thumbHeight + 4)
                    : thumbHeight;
                int drawX = _scrollThumbHovered ? Math.Max(1, Width - 9) : thumbX;
                int drawY = thumbY - (drawHeight - thumbHeight) / 2;
                ControlVisuals.FillRoundedRectAA(
                    _boxCache,
                    _scrollThumbHovered ? ControlVisuals.Accent : ControlVisuals.Border,
                    drawX,
                    drawY,
                    drawWidth,
                    drawHeight,
                    2f);
            }

            ControlVisuals.DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius);

            _lastWidth = Width;
            _lastHeight = Height;
            _lastSelectedIndex = SelectedIndex;
            _lastItemCount = items.Count;
            _lastFocused = Focused;
            _lastScrollOffset = _scrollOffset;
            _lastScrollThumbHovered = _scrollThumbHovered;
        }

        public void AddItem(string item)
        {
            items.Add(item ?? "");
            _lastItemCount = -1;
        }

        public void AddItems(IEnumerable<string> collection)
        {
            if (collection == null) return;

            foreach (var item in collection)
                items.Add(item ?? "");
            _lastItemCount = -1;
        }

        public void Clear()
        {
            items.Clear();
            SelectedIndex = -1;
            _scrollOffset = 0;
            _draggingScrollThumb = false;
            _scrollThumbHovered = false;
            _wasLeftDown = false;
            _lastItemCount = -1;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= items.Count) return;

            items.RemoveAt(index);

            if (SelectedIndex == index)
                SelectedIndex = -1;
            else if (SelectedIndex > index)
                SelectedIndex--;

            ScrollBy(0);
            _lastItemCount = -1;
        }

        public string? GetSelectedItem()
        {
            if (SelectedIndex < 0 || SelectedIndex >= items.Count) return null;
            return items[SelectedIndex];
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            if (_boxCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastSelectedIndex != SelectedIndex ||
                _lastItemCount != items.Count ||
                _lastFocused != Focused ||
                _lastScrollOffset != _scrollOffset ||
                _lastScrollThumbHovered != _scrollThumbHovered)
            {
                RebuildCache();
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);
        }

        public override void Click()
        {
            Focused = true;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);

            bool justPressed = leftDown && !_wasLeftDown;
            _wasLeftDown = leftDown;

            if (justPressed && OnItemDrag != null && Contains(mouseX, mouseY) &&
                (!HasVerticalScroll || mouseX < X + Width - 12))
            {
                int row = (mouseY - Y) / ItemHeight;
                int itemIndex = _scrollOffset + row;
                if (row >= 0 && row < VisibleItemCount && itemIndex < items.Count)
                {
                    _dragStartIndex = itemIndex;
                    _dragStartX = mouseX;
                    _dragStartY = mouseY;
                    _dragStarted = false;
                }
            }

            if (!leftDown)
            {
                _dragStartIndex = -1;
                _dragStarted = false;
            }
            else if (!_dragStarted && _dragStartIndex >= 0 &&
                     (Math.Abs(mouseX - _dragStartX) >= 8 || Math.Abs(mouseY - _dragStartY) >= 8))
            {
                _dragStarted = true;
                OnItemDrag?.Invoke(_dragStartIndex, items[_dragStartIndex]);
            }

            if (!leftDown)
                _draggingScrollThumb = false;

            if (!HasVerticalScroll)
            {
                if (_scrollThumbHovered)
                {
                    _scrollThumbHovered = false;
                    Invalidate();
                }
                return;
            }

            if (Hovered)
            {
                int delta = MouseManager.ScrollDelta;
                if (delta != 0)
                {
                    ScrollBy(delta * 3);
                    MouseManager.ResetScrollDelta();
                }
            }

            GetScrollThumbBounds(out _, out int thumbY, out _, out int thumbHeight);
            bool thumbHovered = Contains(mouseX, mouseY) &&
                                mouseX >= X + Width - 12 &&
                                mouseY >= Y + thumbY &&
                                mouseY < Y + thumbY + thumbHeight;
            if (thumbHovered != _scrollThumbHovered)
            {
                _scrollThumbHovered = thumbHovered;
                Invalidate();
            }

            int absoluteThumbY = Y + thumbY;
            int scrollAreaLeft = X + Width - 12;

            if (justPressed && Contains(mouseX, mouseY) && mouseX >= scrollAreaLeft)
            {
                if (mouseY >= absoluteThumbY && mouseY < absoluteThumbY + thumbHeight)
                {
                    _draggingScrollThumb = true;
                    _scrollDragOffset = mouseY - absoluteThumbY;
                }
                else
                {
                    int page = Math.Max(1, VisibleItemCount);
                    ScrollBy(mouseY < absoluteThumbY ? -page : page);
                }
            }

            if (_draggingScrollThumb && leftDown)
            {
                int trackHeight = Math.Max(1, Height - 8);
                int thumbTravel = Math.Max(0, trackHeight - thumbHeight);
                int thumbTop = Math.Clamp(mouseY - Y - 4 - _scrollDragOffset, 0, thumbTravel);
                int maximumOffset = Math.Max(1, items.Count - VisibleItemCount);
                int newOffset = thumbTravel == 0
                    ? 0
                    : (int)((long)thumbTop * maximumOffset / thumbTravel);
                ScrollTo(newOffset);
            }
        }

        public void ScrollBy(int rows)
        {
            int maximumOffset = Math.Max(0, items.Count - VisibleItemCount);
            int newOffset = Math.Clamp(_scrollOffset + rows, 0, maximumOffset);
            ScrollTo(newOffset);
        }

        private void ScrollTo(int newOffset)
        {
            int maximumOffset = Math.Max(0, items.Count - VisibleItemCount);
            newOffset = Math.Clamp(newOffset, 0, maximumOffset);
            if (newOffset == _scrollOffset)
                return;

            _scrollOffset = newOffset;
            Invalidate();
        }

        public void SelectIndex(int index)
        {
            if (index < 0 || index >= items.Count) return;

            SelectedIndex = index;
            Focused = true;
            OnSelectedIndexChanged?.Invoke(index, items[index]);
        }

        public void HandleAbsoluteClick(int absoluteX, int absoluteY, int absoluteListX, int absoluteListY)
        {
            int relativeX = absoluteX - absoluteListX;
            int relativeY = absoluteY - absoluteListY;

            if (relativeX < 0 || relativeX >= Width || relativeY < 0 || relativeY >= Height) return;
            if (HasVerticalScroll && relativeX >= Width - 12)
                return;

            int index = _scrollOffset + relativeY / ItemHeight;

            if (index < _scrollOffset ||
                index >= items.Count ||
                relativeY / ItemHeight >= VisibleItemCount)
                return;

            SelectIndex(index);
        }
    }
}