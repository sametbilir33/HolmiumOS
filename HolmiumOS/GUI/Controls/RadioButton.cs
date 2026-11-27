using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    public class RadioButton : Control
    {
        private Window? _parentWindow;

        public string Text;
        public string GroupName;
        public bool Checked { get; set; }

        private const int CircleSize = 20;
        private const float OuterRadius = 9.5f;
        private const float BorderThickness = 1.2f;
        private const float CheckedRingRadius = 6.2f;
        private const float CheckedDotRadius = 3.2f;

        private static readonly Color BorderColor = Color.FromArgb(110, 110, 116);
        private static readonly Color HoverBorderColor = Color.FromArgb(155, 155, 162);
        private static readonly Color BackgroundColor = Color.FromArgb(42, 42, 46);
        private static readonly Color AccentColor = Color.FromArgb(53, 132, 228);
        private static readonly Color AccentHoverColor = Color.FromArgb(68, 145, 235);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color White = Color.FromArgb(255, 255, 255);

        private Canvas? _circleCache;
        private bool _lastChecked;
        private bool _lastHovered;
        private bool _lastPressed;

        public RadioButton(Window parentWindow, string text, string groupName, int x, int y)
            : base(x, y, (text ?? "").Length * FontManager.UiFontSize + 40, 32)
        {
            _parentWindow = parentWindow;
            Text = text ?? "";
            GroupName = groupName ?? "DefaultGroup";
            Checked = false;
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

        private static void FillDiscAA(Canvas canvas, Color color, float cx, float cy, float radius)
        {
            if (canvas == null || radius <= 0f) return;

            int minX = (int)Math.Floor(cx - radius - 1f);
            int maxX = (int)Math.Ceiling(cx + radius + 1f);
            int minY = (int)Math.Floor(cy - radius - 1f);
            int maxY = (int)Math.Ceiling(cy + radius + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = (px + 0.5f) - cx;
                    float dy = (py + 0.5f) - cy;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float cov = Clamp01(radius - dist + 0.5f);

                    Color pt = BlendAlpha(color, cov);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void DrawCircleRingAA(Canvas canvas, Color color, float cx, float cy, float outerR, float innerR)
        {
            if (canvas == null || outerR <= 0f) return;

            int minX = (int)Math.Floor(cx - outerR - 1f);
            int maxX = (int)Math.Ceiling(cx + outerR + 1f);
            int minY = (int)Math.Floor(cy - outerR - 1f);
            int maxY = (int)Math.Ceiling(cy + outerR + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = (px + 0.5f) - cx;
                    float dy = (py + 0.5f) - cy;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);

                    float outerCov = Clamp01(outerR - dist + 0.5f);
                    float innerCov = innerR > 0f ? Clamp01(dist - innerR + 0.5f) : 1f;
                    float cov = Math.Min(outerCov, innerCov);

                    Color pt = BlendAlpha(color, cov);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private void RebuildCircleCache()
        {
            if (_circleCache == null)
                _circleCache = new Canvas(CircleSize, CircleSize);

            _circleCache.Clear(Color.Transparent);

            float cx = CircleSize * 0.5f;
            float cy = CircleSize * 0.5f;
            Color border = Hovered ? HoverBorderColor : BorderColor;

            FillDiscAA(_circleCache, BackgroundColor, cx, cy, OuterRadius);

            if (Checked)
            {
                Color accent = Pressed ? AccentHoverColor : AccentColor;
                FillDiscAA(_circleCache, accent, cx, cy, CheckedRingRadius);
                FillDiscAA(_circleCache, White, cx, cy, CheckedDotRadius);
            }

            float innerBorderR = Math.Max(0f, OuterRadius - BorderThickness);
            DrawCircleRingAA(_circleCache, border, cx, cy, OuterRadius, innerBorderR);

            _lastChecked = Checked;
            _lastHovered = Hovered;
            _lastPressed = Pressed;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null) return;

            if (_circleCache == null ||
                _lastChecked != Checked ||
                _lastHovered != Hovered ||
                _lastPressed != Pressed)
            {
                RebuildCircleCache();
            }

            int circleY = Y + (Height - CircleSize) / 2;
            if (_circleCache != null)
                canvas.DrawCanvas(_circleCache, X, circleY);

            Font font = FontManager.UiFont;
            string label = Text ?? "";
            int textX = X + CircleSize + 10;

            if (font is TrueTypeFont trueTypeFont)
            {
                int textHeight = trueTypeFont.GetLineHeight(FontManager.UiFontSize);
                int textY = Y + (Height - textHeight) / 2;

                canvas.DrawString(label, trueTypeFont, FontManager.UiFontSize, TextColor, textX, textY);
            }
            else
            {
                int textY = Y + (Height - font.Height) / 2;
                canvas.DrawString(label, font, TextColor, textX, textY);
            }
        }

        public override void Click()
        {
            Focused = true;

            if (Checked) return;

            if (_parentWindow != null)
            {
                int totalControls = _parentWindow.Controls.Count;

                for (int i = 0; i < totalControls; i++)
                {
                    Control? control = _parentWindow.Controls[i];

                    if (control is RadioButton radioButton && radioButton.GroupName == GroupName)
                        radioButton.Checked = false;
                }
            }

            Checked = true;
        }
    }
}