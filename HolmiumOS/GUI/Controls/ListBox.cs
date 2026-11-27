using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    public class ListBox : Control
    {
        private readonly List<string> items = new List<string>();

        public IReadOnlyList<string> Items => items;
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, string>? OnSelectedIndexChanged;

        private const int ItemHeight = 36;
        private const float CornerRadius = 8f;
        private const float ItemRadius = 5f;

        private static readonly Color BackgroundColor = Color.FromArgb(38, 38, 42);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color SelectedColor = Color.FromArgb(53, 132, 228);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color White = Color.FromArgb(255, 255, 255);

        private Canvas? _boxCache;
        private int _lastWidth;
        private int _lastHeight;
        private int _lastSelectedIndex = -2;
        private int _lastItemCount = -1;
        private bool _lastFocused;

        public ListBox(int x, int y, int width, int height) : base(x, y, width, height)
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

        private void RebuildCache(Font font, int fontSize)
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            Color borderColor = Focused ? ActiveBorderColor : BorderColor;

            FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);

            int visibleCount = (Height - 4) / ItemHeight;
            int textHeight = font is TrueTypeFont ttf ? ttf.GetLineHeight(fontSize) : font.Height;

            for (int i = 0; i < visibleCount && i < items.Count; i++)
            {
                int itemY = 2 + i * ItemHeight;
                bool selected = i == SelectedIndex;

                if (selected)
                {
                    int pillW = Math.Max(0, Width - 6);
                    int pillH = Math.Min(ItemHeight, Height - itemY - 2);
                    if (pillW > 0 && pillH > 0)
                        FillRoundedRectAA(_boxCache, SelectedColor, 3, itemY, pillW, pillH, Math.Min(ItemRadius, pillH / 2f));
                }

                Color textColor = selected ? White : TextColor;
                int textY = itemY + (ItemHeight - textHeight) / 2;
                string label = items[i] ?? "";

                if (font is TrueTypeFont trueTypeFont)
                    _boxCache.DrawString(label, trueTypeFont, fontSize, textColor, 10, textY);
                else
                    _boxCache.DrawString(label, font, textColor, 10, textY);
            }

            DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius, 1f);

            _lastWidth = Width;
            _lastHeight = Height;
            _lastSelectedIndex = SelectedIndex;
            _lastItemCount = items.Count;
            _lastFocused = Focused;
        }

        public void AddItem(string item)
        {
            items.Add(item ?? "");
        }

        public void AddItems(IEnumerable<string> collection)
        {
            if (collection == null) return;

            foreach (var item in collection)
                items.Add(item ?? "");
        }

        public void Clear()
        {
            items.Clear();
            SelectedIndex = -1;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= items.Count) return;

            items.RemoveAt(index);

            if (SelectedIndex == index)
                SelectedIndex = -1;
            else if (SelectedIndex > index)
                SelectedIndex--;
        }

        public string? GetSelectedItem()
        {
            if (SelectedIndex < 0 || SelectedIndex >= items.Count) return null;
            return items[SelectedIndex];
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;

            if (_boxCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastSelectedIndex != SelectedIndex ||
                _lastItemCount != items.Count ||
                _lastFocused != Focused)
            {
                RebuildCache(font, fontSize);
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);
        }

        public override void Click()
        {
            Focused = true;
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

            int index = relativeY / ItemHeight;

            if (index < 0 || index >= items.Count) return;

            SelectIndex(index);
        }
    }
}