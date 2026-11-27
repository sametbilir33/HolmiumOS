using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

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
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);

        private Canvas? _buttonCache;
        private bool _cacheDirty = true;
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
                FillRoundedRectAA(_buttonCache, ShadowColor, bx, by + 2, Width, Height, effRadius);

            FillRoundedRectAA(_buttonCache, background, bx, by, Width, Height, effRadius);
            DrawRoundedOutlineAA(_buttonCache, border, bx, by, Width, Height, effRadius, 1f);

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

            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;
            string label = Text ?? "";

            int textWidth;
            int textHeight;
            int textX;
            int textY;

            if (font is TrueTypeFont trueTypeFont)
            {
                textWidth = trueTypeFont.MeasureString(label, fontSize);
                textHeight = trueTypeFont.GetLineHeight(fontSize);
                textX = X + (Width - textWidth) / 2;
                textY = Y + (Height - textHeight) / 2;
                canvas.DrawString(label, trueTypeFont, fontSize, TextColor, textX, textY);
            }
            else
            {
                textWidth = label.Length * font.Width;
                textHeight = font.Height;
                textX = X + (Width - textWidth) / 2;
                textY = Y + (Height - textHeight) / 2;
                canvas.DrawString(label, font, TextColor, textX, textY);
            }
        }

        public override void Click()
        {
            ClickAction?.Invoke();
        }
    }
}