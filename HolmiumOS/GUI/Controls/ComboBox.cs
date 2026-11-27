using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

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
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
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

        private static void DrawArrow(Canvas canvas, Color color, int centerX, int centerY)
        {
            canvas.DrawLine(color, centerX - 5, centerY - 2, centerX, centerY + 3);
            canvas.DrawLine(color, centerX - 5, centerY - 1, centerX, centerY + 4);
            canvas.DrawLine(color, centerX, centerY + 3, centerX + 5, centerY - 2);
            canvas.DrawLine(color, centerX, centerY + 4, centerX + 5, centerY - 1);
        }

        private static int GetTextHeight(Font font, int fontSize)
        {
            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.GetLineHeight(fontSize);

            return font.Height;
        }

        private static void DrawLabel(Canvas canvas, string text, Font font, int fontSize, Color color, int x, int y)
        {
            if (font is TrueTypeFont trueTypeFont)
                canvas.DrawString(text, trueTypeFont, fontSize, color, x, y);
            else
                canvas.DrawString(text, font, color, x, y);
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
                FillRoundedRectAA(_boxCache, ShadowColor, bx, by + 2, Width, Height, effRadius);

            FillRoundedRectAA(_boxCache, background, bx, by, Width, Height, effRadius);
            DrawRoundedOutlineAA(_boxCache, border, bx, by, Width, Height, effRadius, 1f);

            _lastHovered = Hovered;
            _lastPressed = Pressed;
            _lastDropped = IsDropped;
            _lastWidth = Width;
            _lastHeight = Height;
        }

        private void RebuildDropdownCache(Font font, int fontSize)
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

            FillRoundedRectAA(_dropCache, ShadowColor, lx, ly + 3, Width, listHeight, effRadius);
            FillRoundedRectAA(_dropCache, DropdownColor, lx, ly, Width, listHeight, effRadius);
            DrawRoundedOutlineAA(_dropCache, BorderColor, lx, ly, Width, listHeight, effRadius, 1f);

            int textHeight = GetTextHeight(font, fontSize);

            for (int i = 0; i < Items.Count; i++)
            {
                int itemY = ly + i * ItemHeight;

                if (i == SelectedIndex)
                {
                    FillRoundedRectAA(_dropCache, AccentColor, lx + 4, itemY + 2, Width - 8, ItemHeight - 4, ItemRadius);
                }

                Color itemTextColor = i == SelectedIndex ? White : TextColor;
                int textY = itemY + (ItemHeight - textHeight) / 2;

                DrawLabel(_dropCache, Items[i] ?? "", font, fontSize, itemTextColor, lx + 10, textY);
            }

            _lastSelectedIndex = SelectedIndex;
            _lastItemCount = Items.Count;
            _lastDropWidth = Width;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;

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

            DrawArrow(canvas, IsDropped ? TextColor : SecondaryTextColor, arrowCenterX, arrowCenterY);

            if (Items.Count > 0 && SelectedIndex >= 0 && SelectedIndex < Items.Count)
            {
                int textHeight = GetTextHeight(font, fontSize);
                int textY = Y + (Height - textHeight) / 2;
                DrawLabel(canvas, Items[SelectedIndex] ?? "", font, fontSize, TextColor, X + 10, textY);
            }

            if (!IsDropped || Items.Count == 0) return;

            int listY = Y + Height;

            if (_dropCache == null ||
                _lastSelectedIndex != SelectedIndex ||
                _lastItemCount != Items.Count ||
                _lastDropWidth != Width)
            {
                RebuildDropdownCache(font, fontSize);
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
            int absX = windowX + X;
            int absY = windowY + Window.TitleBarHeight + Y;

            int listTop = absY + Height;
            int listBottom = listTop + Items.Count * ItemHeight;

            if (mx >= absX && mx <= absX + Width && my >= listTop && my < listBottom)
            {
                int relativeY = my - listTop;
                int clickedIndex = relativeY / ItemHeight;

                if (clickedIndex >= 0 && clickedIndex < Items.Count)
                {
                    SelectedIndex = clickedIndex;
                    OnSelectedIndexChanged?.Invoke(Items[SelectedIndex]);
                }
            }

            IsDropped = false;
        }
    }
}