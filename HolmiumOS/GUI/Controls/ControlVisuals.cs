using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    internal static class ControlVisuals
    {
        internal static readonly Color Surface = Color.FromArgb(43, 43, 49);
        internal static readonly Color SurfaceHover = Color.FromArgb(58, 58, 67);
        internal static readonly Color Border = Color.FromArgb(91, 91, 104);
        internal static readonly Color Text = Color.FromArgb(244, 245, 248);
        internal static readonly Color Muted = Color.FromArgb(178, 181, 190);
        internal static readonly Color Accent = Color.FromArgb(78, 157, 239);
        internal static readonly Color AccentSoft = Color.FromArgb(72, 78, 157, 239);

        internal static void Box(Canvas canvas, int x, int y, int width, int height, Color fill, Color? border = null, float radius = 7f)
        {
            FillRoundedRectAA(canvas, fill, x, y, width, height, radius);
            DrawRoundedOutlineAA(canvas, border ?? Border, x, y, width, height, radius);
        }

        internal static void FillRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (width <= 0 || height <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height) / 2f));
            if (radius < 1f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, height);
                return;
            }

            int radiusCeiling = (int)Math.Ceiling(radius);
            canvas.DrawFilledRectangle(color, x + radiusCeiling, y, width - radiusCeiling * 2, height);
            canvas.DrawFilledRectangle(color, x, y + radiusCeiling, radiusCeiling, height - radiusCeiling * 2);
            canvas.DrawFilledRectangle(color, x + width - radiusCeiling, y + radiusCeiling, radiusCeiling, height - radiusCeiling * 2);

            DrawCorner(canvas, color, x + radius, y + radius, radius, -1, -1, false);
            DrawCorner(canvas, color, x + width - radius, y + radius, radius, 1, -1, false);
            DrawCorner(canvas, color, x + radius, y + height - radius, radius, -1, 1, false);
            DrawCorner(canvas, color, x + width - radius, y + height - radius, radius, 1, 1, false);
        }

        internal static void DrawRoundedOutlineAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (width <= 0 || height <= 0) return;

            radius = Math.Max(1f, Math.Min(radius, Math.Min(width, height) / 2f));
            int radiusCeiling = (int)Math.Ceiling(radius);
            canvas.DrawLine(color, x + radiusCeiling, y, x + width - radiusCeiling - 1, y);
            canvas.DrawLine(color, x + radiusCeiling, y + height - 1, x + width - radiusCeiling - 1, y + height - 1);
            canvas.DrawLine(color, x, y + radiusCeiling, x, y + height - radiusCeiling - 1);
            canvas.DrawLine(color, x + width - 1, y + radiusCeiling, x + width - 1, y + height - radiusCeiling - 1);
            float innerRadius = Math.Max(0f, radius - 1f);
            DrawCorner(canvas, color, x + radius, y + radius, radius, -1, -1, true, innerRadius);
            DrawCorner(canvas, color, x + width - radius, y + radius, radius, 1, -1, true, innerRadius);
            DrawCorner(canvas, color, x + radius, y + height - radius, radius, -1, 1, true, innerRadius);
            DrawCorner(canvas, color, x + width - radius, y + height - radius, radius, 1, 1, true, innerRadius);
        }

        internal static void DrawCorner(Canvas canvas, Color color, float centerX, float centerY, float radius, int directionX, int directionY, bool ring, float innerRadius = 0f)
        {
            int minX = (int)Math.Floor(centerX - radius - 1f);
            int maxX = (int)Math.Ceiling(centerX + radius + 1f);
            int minY = (int)Math.Floor(centerY - radius - 1f);
            int maxY = (int)Math.Ceiling(centerY + radius + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = directionX < 0 ? centerX - (px + .5f) : px + .5f - centerX;
                    float dy = directionY < 0 ? centerY - (py + .5f) : py + .5f - centerY;
                    if (dx < 0f || dy < 0f) continue;

                    float distance = (float)Math.Sqrt(dx * dx + dy * dy);
                    float coverage = Math.Max(0f, Math.Min(1f, radius - distance + .5f));
                    if (ring)
                        coverage = Math.Min(coverage, Math.Max(0f, Math.Min(1f, distance - innerRadius + .5f)));
                    if (coverage <= 0f) continue;

                    canvas.DrawPoint(Color.FromArgb((int)(color.A * coverage), color.R, color.G, color.B), px, py);
                }
            }
        }

        internal static int TextWidth(string value)
        {
            Font font = FontManager.UiFont;
            return font is TrueTypeFont ttf ? ttf.MeasureString(value ?? "", FontManager.UiFontSize) : font.MeasureString(value ?? "");
        }

        internal static int TextHeight()
        {
            Font font = FontManager.UiFont;
            return font is TrueTypeFont ttf ? ttf.GetLineHeight(FontManager.UiFontSize) : font.Height;
        }

        internal static void TextAt(Canvas canvas, string value, Color color, int x, int y)
        {
            Font font = FontManager.UiFont;
            if (font is TrueTypeFont ttf) canvas.DrawString(value ?? "", ttf, FontManager.UiFontSize, color, x, y);
            else canvas.DrawString(value ?? "", font, color, x, y);
        }

        internal static int TextWidth(string value, int fontSize)
        {
            Font font = FontManager.UiFont;
            return font is TrueTypeFont ttf ? ttf.MeasureString(value ?? "", fontSize) : font.MeasureString(value ?? "");
        }

        internal static int TextHeight(int fontSize)
        {
            Font font = FontManager.UiFont;
            return font is TrueTypeFont ttf ? ttf.GetLineHeight(fontSize) : font.Height;
        }

        internal static void TextAt(Canvas canvas, string value, Color color, int x, int y, int fontSize)
        {
            Font font = FontManager.UiFont;
            if (font is TrueTypeFont ttf) canvas.DrawString(value ?? "", ttf, fontSize, color, x, y);
            else canvas.DrawString(value ?? "", font, color, x, y);
        }

        internal static string Ellipsis(string value, int available)
        {
            value ??= "";
            while (value.Length > 1 && TextWidth(value) > available) value = value.Substring(0, value.Length - 1);
            return value;
        }

        private static readonly Dictionary<(int w, int h, int r, int fill, int border), Canvas> _aaBoxCache
            = new Dictionary<(int, int, int, int, int), Canvas>();

        internal static void BoxCached(Canvas target, int x, int y, int width, int height, Color fill, Color border, float radius = 7f)
        {
            if (width <= 0 || height <= 0) return;
            var key = (width, height, (int)(radius * 10f), fill.ToArgb(), border.ToArgb());
            if (!_aaBoxCache.TryGetValue(key, out Canvas? cached))
            {
                if (_aaBoxCache.Count > 128) _aaBoxCache.Clear();
                cached = new Canvas(width, height);
                cached.Clear(Color.Transparent);
                Box(cached, 0, 0, width, height, fill, border, radius);
                _aaBoxCache[key] = cached;
            }
            target.DrawCanvas(cached, x, y);
        }
    }
}
