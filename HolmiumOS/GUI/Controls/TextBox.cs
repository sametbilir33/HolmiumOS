using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class TextBox : Control
    {
        public string Text = "";
        public int MaxLength = 30;
        public bool PasswordMode { get; set; }
        public bool ClearOnNextInput { get; set; }
        public Action<string>? TextChanged;
        private bool _clearOnNextInput;

        private const int PADDING = 8;
        private const float CORNER_RADIUS = 8f;

        private static readonly Color BackgroundColor = Color.FromArgb(35, 35, 39);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color FocusBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color HoverBorderColor = Color.FromArgb(115, 115, 125);
        private static readonly Color CursorColor = Color.FromArgb(246, 245, 244);

        private Canvas? _boxCache;
        private bool _lastFocused;
        private bool _lastHovered;
        private int _lastWidth;
        private int _lastHeight;

        public TextBox(int x, int y, int width, int height) : base(x, y, width, height)
        {
            _lastWidth = width;
            _lastHeight = height;
        }

        private void RebuildBoxCache(Color borderColor)
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CORNER_RADIUS, Math.Min(Width, Height) / 2f);

            ControlVisuals.FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius);

            _lastFocused = Focused;
            _lastHovered = Hovered;
            _lastWidth = Width;
            _lastHeight = Height;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            int textHeight = ControlVisuals.TextHeight();
            int textY = Y + (Height - textHeight) / 2;

            Color borderColor = Focused ? FocusBorderColor : Hovered ? HoverBorderColor : BorderColor;

            if (_boxCache == null ||
                _lastFocused != Focused ||
                _lastHovered != Hovered ||
                _lastWidth != Width ||
                _lastHeight != Height)
            {
                RebuildBoxCache(borderColor);
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);

            int textX = X + PADDING;
            int availableWidth = Width - PADDING * 2;

            string displayText = Text ?? "";
            if (PasswordMode)
                displayText = new string('*', displayText.Length);
            int textWidth = ControlVisuals.TextWidth(displayText);

            if (textWidth > availableWidth)
            {
                int startIndex = displayText.Length;

                while (startIndex > 0 && ControlVisuals.TextWidth(displayText.Substring(startIndex - 1)) < availableWidth)
                    startIndex--;

                displayText = displayText.Substring(startIndex);
                textWidth = ControlVisuals.TextWidth(displayText);
            }

            ControlVisuals.TextAt(canvas, displayText, TextColor, textX, textY);

            if (Focused && DateTime.Now.Second % 2 == 0)
            {
                int cursorX = textX + textWidth;

                if (cursorX < X + Width - PADDING)
                    canvas.DrawLine(CursorColor, cursorX, textY, cursorX, textY + textHeight - 1);
            }
        }

        public override void Click()
        {
            Focused = true;
            _clearOnNextInput = ClearOnNextInput;
        }

        public void KeyPressed(KeyEvent keyEvent)
        {
            if (!Focused) return;

            Text ??= "";
            if (keyEvent.Key == Key.Enter)
                return;

            string previousText = Text;
            if (_clearOnNextInput &&
                (keyEvent.Key == Key.Backspace || keyEvent.KeyChar != '\0'))
            {
                Text = "";
                _clearOnNextInput = false;
            }

            if (keyEvent.Key == Key.Backspace)
            {
                if (!string.IsNullOrEmpty(Text))
                    Text = Text.Substring(0, Text.Length - 1);
            }
            else if (keyEvent.KeyChar != '\0' && Text.Length < MaxLength)
            {
                Text += keyEvent.KeyChar;
            }

            if (Text != previousText)
                TextChanged?.Invoke(Text);
        }
    }
}