using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class TextBox : Control
    {
        public string Text = "";
        public int MaxLength = 30;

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

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static Color BlendAlpha(Color src, float coverage)
        {
            float clamped = Clamp01(coverage);
            int alpha = (int)(src.A * clamped);
            if (alpha <= 0) return Color.FromArgb(0, src.R, src.G, src.B);
            return Color.FromArgb(alpha, src.R, src.G, src.B);
        }

        private static void DrawCornerFillAA(Canvas canvas, Color color, float cx, float cy, float radius, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - radius - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + radius + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - radius - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + radius + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= 0f || dy <= 0f) continue;

                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float coverage = Clamp01(radius - dist + 0.5f);

                    Color pt = BlendAlpha(color, coverage);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void DrawCornerRingAA(Canvas canvas, Color color, float cx, float cy, float outerR, float innerR, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - outerR - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + outerR + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - outerR - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + outerR + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= -1f || dy <= -1f) continue;

                    float posDx = Math.Max(0f, dx);
                    float posDy = Math.Max(0f, dy);
                    float dist = (float)Math.Sqrt(posDx * posDx + posDy * posDy);

                    float outerCov = Clamp01(outerR - dist + 0.5f);
                    float innerCov = innerR > 0f ? Clamp01(dist - innerR + 0.5f) : 1f;
                    float cov = Math.Min(outerCov, innerCov);

                    Color pt = BlendAlpha(color, cov);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void FillRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height) / 2f));
            if (radius <= 0.5f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, height);
                return;
            }

            int rCeil = (int)Math.Ceiling(radius);

            int midX = x + rCeil;
            int midW = width - rCeil * 2;
            if (midW > 0)
                canvas.DrawFilledRectangle(color, midX, y, midW, height);

            int midY = y + rCeil;
            int midH = height - rCeil * 2;
            if (midH > 0)
            {
                canvas.DrawFilledRectangle(color, x, midY, rCeil, midH);
                canvas.DrawFilledRectangle(color, x + width - rCeil, midY, rCeil, midH);
            }

            DrawCornerFillAA(canvas, color, x + radius, y + radius, radius, -1, -1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + radius, radius, 1, -1);
            DrawCornerFillAA(canvas, color, x + radius, y + height - radius, radius, -1, 1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + height - radius, radius, 1, 1);
        }

        private static void DrawRoundedOutlineAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius, float thickness = 1f)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(1f, Math.Min(radius, Math.Min(width, height) / 2f));
            float innerR = Math.Max(0f, radius - thickness);
            int rCeil = (int)Math.Ceiling(radius);

            if (width - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x + rCeil, y, x + width - rCeil - 1, y);
                canvas.DrawLine(color, x + rCeil, y + height - 1, x + width - rCeil - 1, y + height - 1);
            }

            if (height - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x, y + rCeil, x, y + height - rCeil - 1);
                canvas.DrawLine(color, x + width - 1, y + rCeil, x + width - 1, y + height - rCeil - 1);
            }

            DrawCornerRingAA(canvas, color, x + radius, y + radius, radius, innerR, -1, -1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + radius, radius, innerR, 1, -1);
            DrawCornerRingAA(canvas, color, x + radius, y + height - radius, radius, innerR, -1, 1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + height - radius, radius, innerR, 1, 1);
        }

        private void RebuildBoxCache(Color borderColor)
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CORNER_RADIUS, Math.Min(Width, Height) / 2f);

            FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);
            DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius, 1f);

            _lastFocused = Focused;
            _lastHovered = Hovered;
            _lastWidth = Width;
            _lastHeight = Height;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;

            int textHeight = GetFontHeight(font, fontSize);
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
            int textWidth = GetTextWidth(font, displayText, fontSize);

            if (textWidth > availableWidth)
            {
                int startIndex = displayText.Length;

                while (startIndex > 0 && GetTextWidth(font, displayText.Substring(startIndex - 1), fontSize) < availableWidth)
                    startIndex--;

                displayText = displayText.Substring(startIndex);
                textWidth = GetTextWidth(font, displayText, fontSize);
            }

            DrawText(canvas, displayText, font, fontSize, TextColor, textX, textY);

            if (Focused && DateTime.Now.Second % 2 == 0)
            {
                int cursorX = textX + textWidth;

                if (cursorX < X + Width - PADDING)
                    canvas.DrawLine(CursorColor, cursorX, textY, cursorX, textY + textHeight - 1);
            }
        }

        private static int GetFontHeight(Font font, int fontSize)
        {
            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.GetLineHeight(fontSize);

            return font.Height;
        }

        private static int GetTextWidth(Font font, string text, int fontSize)
        {
            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.MeasureString(text, fontSize);

            return font.MeasureString(text);
        }

        private static void DrawText(Canvas canvas, string text, Font font, int fontSize, Color color, int x, int y)
        {
            if (font is TrueTypeFont trueTypeFont)
                canvas.DrawString(text, trueTypeFont, fontSize, color, x, y);
            else
                canvas.DrawString(text, font, color, x, y);
        }

        public override void Click()
        {
            Focused = true;
        }

        public void KeyPressed(KeyEvent keyEvent)
        {
            if (!Focused) return;

            Text ??= "";

            if (keyEvent.Key == Key.Backspace)
            {
                if (!string.IsNullOrEmpty(Text))
                    Text = Text.Substring(0, Text.Length - 1);
            }
            else if (keyEvent.Key == Key.Enter)
            {
                return;
            }
            else if (keyEvent.KeyChar != '\0' && Text.Length < MaxLength)
            {
                Text += keyEvent.KeyChar;
            }
        }
    }
}