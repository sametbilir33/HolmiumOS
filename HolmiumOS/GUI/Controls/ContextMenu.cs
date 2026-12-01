using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class ContextMenu : Control
    {
        public List<MenuItem> Items { get; set; } = new List<MenuItem>();

        public bool IsOpen { get; private set; }
        public Action? Closed;

        private MenuItem? _hoveredItem;
        private bool _lastLeftDown;
        private int _screenW = 1024;
        private int _screenH = 768;

        private const int ItemHeight = 28;
        private const int SeparatorHeight = 9;
        private const int PadX = 12;
        private const int PadY = 4;
        private const int MinWidth = 150;
        private const float MenuRadius = 8f;
        private const float ItemRadius = 5f;

        private const int ShadowPadX = 3;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 5;

        private static readonly Color MenuBg = Color.FromArgb(45, 45, 50);
        private static readonly Color MenuBorder = ControlVisuals.Border;
        private static readonly Color HoverBg = Color.FromArgb(62, 62, 70);
        private static readonly Color DisabledText = Color.FromArgb(120, 120, 126);
        private static readonly Color ShortcutText = Color.FromArgb(170, 170, 176);
        private static readonly Color ShadowColor = Color.FromArgb(65, 0, 0, 0);

        private Canvas? _menuCache;
        private MenuItem? _lastHighlight;
        private int _lastW;
        private int _lastH;
        private int _lastItemCount = -1;

        public ContextMenu() : base(0, 0, MinWidth, 32)
        {
            Visible = false;
        }

        public MenuItem AddItem(string text, Action? onClick = null, string shortcut = "", bool enabled = true)
        {
            var item = new MenuItem(text, onClick, shortcut) { Enabled = enabled };
            Items.Add(item);
            _lastItemCount = -1;
            RecalculateBounds();
            return item;
        }

        public void AddSeparator()
        {
            Items.Add(MenuItem.Separator());
            _lastItemCount = -1;
            RecalculateBounds();
        }

        public void ClearItems()
        {
            Items.Clear();
            _hoveredItem = null;
            _lastItemCount = -1;
            RecalculateBounds();
        }

        private static int ItemH(MenuItem item) => item.IsSeparator ? SeparatorHeight : ItemHeight;

        private int ComputeWidth()
        {
            int maxText = 0;
            int maxShortcut = 0;

            foreach (var item in Items)
            {
                if (item.IsSeparator) continue;
                maxText = Math.Max(maxText, ControlVisuals.TextWidth(item.Text));
                if (!string.IsNullOrEmpty(item.Shortcut))
                    maxShortcut = Math.Max(maxShortcut, ControlVisuals.TextWidth(item.Shortcut));
            }

            int w = PadX * 2 + maxText;
            if (maxShortcut > 0)
                w += 24 + maxShortcut;

            return Math.Max(MinWidth, w);
        }

        private int ComputeHeight()
        {
            int h = PadY * 2;
            foreach (var item in Items)
                h += ItemH(item);
            return Math.Max(ItemHeight + PadY * 2, h);
        }

        public void RecalculateBounds()
        {
            Width = ComputeWidth();
            Height = ComputeHeight();
            ClampToScreen();
        }

        private void ClampToScreen()
        {
            if (X + Width > _screenW)
                X = Math.Max(0, _screenW - Width);
            if (Y + Height > _screenH)
                Y = Math.Max(0, _screenH - Height);
            if (X < 0) X = 0;
            if (Y < 0) Y = 0;
        }

        public void Show(int screenX, int screenY, int? screenWidth = null, int? screenHeight = null)
        {
            if (screenWidth.HasValue) _screenW = Math.Max(1, screenWidth.Value);
            if (screenHeight.HasValue) _screenH = Math.Max(1, screenHeight.Value);

            Width = ComputeWidth();
            Height = ComputeHeight();
            X = screenX;
            Y = screenY;
            ClampToScreen();

            _hoveredItem = null;
            _lastItemCount = -1;
            _lastLeftDown = MouseManager.LeftButton;
            IsOpen = true;
            Visible = true;
            Invalidate();
            Init.MarkSceneDirty();
        }

        public void Close()
        {
            if (!IsOpen && !Visible) return;
            IsOpen = false;
            Visible = false;
            _hoveredItem = null;
            Closed?.Invoke();
            Init.MarkSceneDirty();
        }

        public bool KeyPressed(KeyEvent keyEvent)
        {
            if (!IsOpen || !Visible) return false;

            if (keyEvent.Key == Key.Escape)
            {
                Close();
                return true;
            }

            return false;
        }

        public override void Invalidate()
        {
            _lastItemCount = -1;
            base.Invalidate();
        }

        public override bool Contains(int mouseX, int mouseY)
        {
            if (!IsOpen || !Visible) return false;
            return mouseX >= X && mouseX < X + Width && mouseY >= Y && mouseY < Y + Height;
        }

        private MenuItem? HitTestItem(int mx, int my)
        {
            if (!Contains(mx, my)) return null;

            int y = Y + PadY;
            foreach (var item in Items)
            {
                int h = ItemH(item);
                if (my >= y && my < y + h)
                    return item.IsSeparator ? null : item;
                y += h;
            }
            return null;
        }

        // true dönerse bu karedeki girdi menü tarafından işlendi/yutuldu.
        public bool Update()
        {
            if (!IsOpen || !Visible) return false;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftDown = MouseManager.LeftButton;
            bool justClicked = leftDown && !_lastLeftDown;
            _lastLeftDown = leftDown;

            MenuItem? nextHover = HitTestItem(mx, my);
            if (nextHover != _hoveredItem)
            {
                _hoveredItem = nextHover;
                _lastItemCount = -1;
                Init.MarkSceneDirty();
            }

            if (justClicked)
            {
                if (Contains(mx, my))
                {
                    if (nextHover != null && nextHover.Enabled)
                    {
                        Action? act = nextHover.OnClick;
                        Close();
                        act?.Invoke();
                    }
                    return true;
                }

                Close();
                return false;
            }

            return Contains(mx, my);
        }

        private void RebuildCache()
        {
            int cacheW = Width + ShadowPadX * 2;
            int cacheH = Height + ShadowPadTop + ShadowPadBottom;

            if (_menuCache == null || _menuCache.Width != cacheW || _menuCache.Height != cacheH)
                _menuCache = new Canvas(cacheW, cacheH);

            _menuCache.Clear(Color.Transparent);

            int mx = ShadowPadX;
            int my = ShadowPadTop;
            float effRadius = Math.Min(MenuRadius, Math.Min(Width, Height) / 2f);

            ControlVisuals.FillRoundedRectAA(_menuCache, ShadowColor, mx, my + 3, Width, Height, effRadius);
            ControlVisuals.FillRoundedRectAA(_menuCache, MenuBg, mx, my, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_menuCache, MenuBorder, mx, my, Width, Height, effRadius);

            int y = my + PadY;
            foreach (var item in Items)
            {
                int h = ItemH(item);
                if (item.IsSeparator)
                {
                    _menuCache.DrawLine(MenuBorder, mx + 8, y + h / 2, mx + Width - 9, y + h / 2);
                }
                else if (item.Enabled && item == _hoveredItem)
                {
                    ControlVisuals.FillRoundedRectAA(_menuCache, HoverBg, mx + 4, y, Width - 8, h, ItemRadius);
                }
                y += h;
            }

            _lastHighlight = _hoveredItem;
            _lastW = Width;
            _lastH = Height;
            _lastItemCount = Items.Count;
        }

        public override void Draw(Canvas canvas)
        {
            if (!IsOpen || !Visible || canvas == null || Width <= 0 || Height <= 0) return;

            _screenW = Math.Max(1, (int)canvas.Mode.Width);
            _screenH = Math.Max(1, (int)canvas.Mode.Height);
            ClampToScreen();

            bool needsRebuild = _cacheDirty ||
                _menuCache == null ||
                _lastHighlight != _hoveredItem ||
                _lastW != Width ||
                _lastH != Height ||
                _lastItemCount != Items.Count;

            if (needsRebuild)
            {
                RebuildCache();
                _cacheDirty = false;
            }

            if (_menuCache != null)
                canvas.DrawCanvas(_menuCache, X - ShadowPadX, Y - ShadowPadTop);

            int fh = ControlVisuals.TextHeight();
            int y = Y + PadY;

            foreach (var item in Items)
            {
                int h = ItemH(item);
                if (!item.IsSeparator)
                {
                    Color col = item.Enabled ? ControlVisuals.Text : DisabledText;
                    int ty = y + (h - fh) / 2;
                    ControlVisuals.TextAt(canvas, item.Text ?? "", col, X + PadX, ty);

                    if (!string.IsNullOrEmpty(item.Shortcut))
                    {
                        int scW = ControlVisuals.TextWidth(item.Shortcut);
                        Color scCol = item.Enabled ? ShortcutText : DisabledText;
                        ControlVisuals.TextAt(canvas, item.Shortcut, scCol, X + Width - PadX - scW, ty);
                    }
                }
                y += h;
            }
        }

        public override void Click()
        {
            Focused = true;
        }
    }
}