using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class ComboBox : Control
    {
        public List<string> Items { get; set; } = new List<string>();
        public int SelectedIndex { get; set; } = 0;
        public bool IsDropped { get; private set; } = false;
        public Action<string>? OnSelectedIndexChanged;

        private const int ItemHeight = 36;
        private const float CornerRadius = 8f;
        private const float ItemRadius = 5f;
        private const int ArrowWidth = 32;

        private const int ShadowPadX = 3;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 5;

        private static readonly Color BackgroundColor = Color.FromArgb(42, 42, 46);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color HoverColor = Color.FromArgb(58, 58, 63);
        private static readonly Color PressedColor = Color.FromArgb(35, 35, 39);
        private static readonly Color SecondaryTextColor = Color.FromArgb(175, 175, 182);
        private static readonly Color AccentColor = Color.FromArgb(53, 132, 228);
        private static readonly Color DropdownColor = Color.FromArgb(38, 38, 42);
        private static readonly Color ShadowColor = Color.FromArgb(65, 0, 0, 0);
        private static readonly Color White = Color.FromArgb(255, 255, 255);

        private Canvas? _boxCache;
        private bool _lastHovered;
        private bool _lastPressed;
        private bool _lastDropped;
        private int _lastWidth;
        private int _lastHeight;

        private Canvas? _dropCache;
        private int _lastSelectedIndex = -1;
        private int _lastItemCount = -1;
        private int _lastDropWidth;

        public ComboBox(int x, int y, int width) : base(x, y, width, 36)
        {
            _lastWidth = width;
            _lastHeight = 36;
            _lastDropWidth = width;
        }

        public override void Invalidate()
        {
            _lastSelectedIndex = -1;
            _lastItemCount = -1;
            base.Invalidate();
        }

        private static void DrawArrow(Canvas canvas, Color color, int centerX, int centerY)
        {
            canvas.DrawLine(color, centerX - 5, centerY - 2, centerX, centerY + 3);
            canvas.DrawLine(color, centerX - 5, centerY - 1, centerX, centerY + 4);
            canvas.DrawLine(color, centerX, centerY + 3, centerX + 5, centerY - 2);
            canvas.DrawLine(color, centerX, centerY + 4, centerX + 5, centerY - 1);
        }

        private void RebuildBoxCache(Color background, Color border)
        {
            int cacheW = Width + ShadowPadX * 2;
            int cacheH = Height + ShadowPadTop + ShadowPadBottom;

            if (_boxCache == null || _boxCache.Width != cacheW || _boxCache.Height != cacheH)
                _boxCache = new Canvas(cacheW, cacheH);

            _boxCache.Clear(Color.Transparent);

            int bx = ShadowPadX;
            int by = ShadowPadTop;
            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);

            if (!Pressed)
                ControlVisuals.FillRoundedRectAA(_boxCache, ShadowColor, bx, by + 2, Width, Height, effRadius);

            ControlVisuals.FillRoundedRectAA(_boxCache, background, bx, by, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, border, bx, by, Width, Height, effRadius);

            _lastHovered = Hovered;
            _lastPressed = Pressed;
            _lastDropped = IsDropped;
            _lastWidth = Width;
            _lastHeight = Height;
        }

        private void RebuildDropdownCache()
        {
            int listHeight = Items.Count * ItemHeight;
            int cacheW = Width + ShadowPadX * 2;
            int cacheH = listHeight + ShadowPadTop + ShadowPadBottom;

            if (_dropCache == null || _dropCache.Width != cacheW || _dropCache.Height != cacheH)
                _dropCache = new Canvas(cacheW, cacheH);

            _dropCache.Clear(Color.Transparent);

            int lx = ShadowPadX;
            int ly = ShadowPadTop;
            float effRadius = Math.Min(CornerRadius, Math.Min(Width, listHeight) / 2f);

            ControlVisuals.FillRoundedRectAA(_dropCache, ShadowColor, lx, ly + 3, Width, listHeight, effRadius);
            ControlVisuals.FillRoundedRectAA(_dropCache, DropdownColor, lx, ly, Width, listHeight, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_dropCache, BorderColor, lx, ly, Width, listHeight, effRadius);

            int textHeight = ControlVisuals.TextHeight();

            for (int i = 0; i < Items.Count; i++)
            {
                int itemY = ly + i * ItemHeight;

                if (i == SelectedIndex)
                {
                    ControlVisuals.FillRoundedRectAA(_dropCache, AccentColor, lx + 4, itemY + 2, Width - 8, ItemHeight - 4, ItemRadius);
                }

                Color itemTextColor = i == SelectedIndex ? White : ControlVisuals.Text;
                int textY = itemY + (ItemHeight - textHeight) / 2;

                ControlVisuals.TextAt(_dropCache, Items[i] ?? "", itemTextColor, lx + 10, textY);
            }

            _lastSelectedIndex = SelectedIndex;
            _lastItemCount = Items.Count;
            _lastDropWidth = Width;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Color background = BackgroundColor;
            Color border = IsDropped ? ActiveBorderColor : BorderColor;

            if (Pressed)
                background = PressedColor;
            else if (Hovered)
                background = HoverColor;

            if (_boxCache == null ||
                _lastHovered != Hovered ||
                _lastPressed != Pressed ||
                _lastDropped != IsDropped ||
                _lastWidth != Width ||
                _lastHeight != Height)
            {
                RebuildBoxCache(background, border);
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X - ShadowPadX, Y - ShadowPadTop);

            int arrowCenterX = X + Width - ArrowWidth / 2 - 1;
            int arrowCenterY = Y + Height / 2;

            DrawArrow(canvas, IsDropped ? ControlVisuals.Text : SecondaryTextColor, arrowCenterX, arrowCenterY);

            if (Items.Count > 0 && SelectedIndex >= 0 && SelectedIndex < Items.Count)
            {
                int textHeight = ControlVisuals.TextHeight();
                int textY = Y + (Height - textHeight) / 2;
                ControlVisuals.TextAt(canvas, Items[SelectedIndex] ?? "", ControlVisuals.Text, X + 10, textY);
            }

            if (!IsDropped || Items.Count == 0) return;

            int listY = Y + Height;

            if (_dropCache == null ||
                _lastSelectedIndex != SelectedIndex ||
                _lastItemCount != Items.Count ||
                _lastDropWidth != Width)
            {
                RebuildDropdownCache();
            }

            if (_dropCache != null)
                canvas.DrawCanvas(_dropCache, X - ShadowPadX, listY - ShadowPadTop);
        }

        public override void Click()
        {
            Focused = true;
            IsDropped = !IsDropped;
        }

        public void CloseDropdown()
        {
            IsDropped = false;
        }


        public void HandleAbsoluteClick(int windowX, int windowY, int mx, int my)
        {
            HandleAbsoluteClickAt(windowX + X, windowY + Window.TitleBarHeight + Y, mx, my);
        }

        public void HandleAbsoluteClickAt(int absX, int absY, int mx, int my)
        {
            int listTop = absY + Height;
            int listBottom = listTop + Items.Count * ItemHeight;

            if (mx >= absX && mx <= absX + Width && my >= listTop && my < listBottom)
            {
                int clickedIndex = (my - listTop) / ItemHeight;
                if (clickedIndex >= 0 && clickedIndex < Items.Count)
                {
                    SelectedIndex = clickedIndex;
                    OnSelectedIndexChanged?.Invoke(Items[SelectedIndex]);
                }
            }

            IsDropped = false;
            Invalidate();
        }
    }
}