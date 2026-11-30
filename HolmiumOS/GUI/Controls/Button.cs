using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class Button : Control
    {
        public string Text;
        public Action? ClickAction;

        // Windows 11 / modern buton köşe yarıçapı ve gölge payı
        private const float CornerRadius = 8f;
        private const int ShadowPadX = 3;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 4;

        private static readonly Color BackgroundColor = Color.FromArgb(53, 53, 57);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color HoverColor = Color.FromArgb(68, 68, 73);
        private static readonly Color HoverBorderColor = Color.FromArgb(110, 110, 120);
        private static readonly Color PressedColor = Color.FromArgb(42, 42, 46);
        private static readonly Color PressedBorderColor = Color.FromArgb(75, 75, 82);
        private static readonly Color ShadowColor = Color.FromArgb(65, 0, 0, 0);

        private Canvas? _buttonCache;
        private bool _lastHovered;
        private bool _lastPressed;
        private int _lastWidth;
        private int _lastHeight;

        public Button(string text, int x, int y, int width, int height) : base(x, y, width, height)
        {
            Text = text ?? "";
            _lastWidth = width;
            _lastHeight = height;
        }

        private void RebuildCache(Color background, Color border)
        {
            int cacheW = Width + ShadowPadX * 2;
            int cacheH = Height + ShadowPadTop + ShadowPadBottom;

            if (_buttonCache == null || _buttonCache.Width != cacheW || _buttonCache.Height != cacheH)
                _buttonCache = new Canvas(cacheW, cacheH);

            _buttonCache.Clear(Color.Transparent);

            int bx = ShadowPadX;
            int by = ShadowPadTop;

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);

            if (!Pressed)
                ControlVisuals.FillRoundedRectAA(_buttonCache, ShadowColor, bx, by + 2, Width, Height, effRadius);

            ControlVisuals.FillRoundedRectAA(_buttonCache, background, bx, by, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_buttonCache, border, bx, by, Width, Height, effRadius);

            _lastHovered = Hovered;
            _lastPressed = Pressed;
            _lastWidth = Width;
            _lastHeight = Height;
            _cacheDirty = false;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Color background = BackgroundColor;
            Color border = BorderColor;

            if (Pressed)
            {
                background = PressedColor;
                border = PressedBorderColor;
            }
            else if (Hovered)
            {
                background = HoverColor;
                border = HoverBorderColor;
            }

            if (_cacheDirty || _buttonCache == null ||
                _lastHovered != Hovered || _lastPressed != Pressed ||
                _lastWidth != Width || _lastHeight != Height)
            {
                RebuildCache(background, border);
            }

            if (_buttonCache != null)
                canvas.DrawCanvas(_buttonCache, X - ShadowPadX, Y - ShadowPadTop);

            string label = Text ?? "";
            int textWidth = ControlVisuals.TextWidth(label);
            int textHeight = ControlVisuals.TextHeight();
            int textX = X + (Width - textWidth) / 2;
            int textY = Y + (Height - textHeight) / 2;

            ControlVisuals.TextAt(canvas, label, ControlVisuals.Text, textX, textY);
        }

        public override void Click()
        {
            ClickAction?.Invoke();
        }
    }
}