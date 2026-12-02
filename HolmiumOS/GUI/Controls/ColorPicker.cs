using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class ColorPicker : Control
    {
        private const int PopupHeight = 156;
        private const int Padding = 10;
        private const int SpectrumHeight = 102;
        private const int BrightnessHeight = 12;

        private float _hue = .57f;
        private float _saturation = .67f;
        private float _value = .94f;
        private bool _isDraggingSpectrum;
        private bool _isDraggingBrightness;
        private int _lastMouseX;
        private int _lastMouseY;

        public bool IsOpen { get; private set; }
        public int PopupWidth => Math.Max(260, Width);
        public Color SelectedColor { get; private set; }
        public Action<Color>? OnColorChanged;

        public ColorPicker(int x, int y, int width = 150) : base(x, y, width, 32)
        {
            UpdateSelectedColor(false);
        }

        public void SetSelectedColor(Color color)
        {
            float red = color.R / 255f;
            float green = color.G / 255f;
            float blue = color.B / 255f;
            float maximum = Math.Max(red, Math.Max(green, blue));
            float minimum = Math.Min(red, Math.Min(green, blue));
            float delta = maximum - minimum;

            if (delta <= 0f)
                _hue = 0f;
            else if (maximum == red)
                _hue = ((green - blue) / delta) / 6f;
            else if (maximum == green)
                _hue = (2f + (blue - red) / delta) / 6f;
            else
                _hue = (4f + (red - green) / delta) / 6f;

            if (_hue < 0f)
                _hue += 1f;
            _saturation = maximum <= 0f ? 0f : delta / maximum;
            _value = maximum;
            UpdateSelectedColor(false);
            SelectedColor = Color.FromArgb(255, color.R, color.G, color.B);
            Invalidate();
            Init.MarkSceneDirty();
        }

        public override bool Contains(int mouseX, int mouseY)
        {
            int bottom = IsOpen ? Y + Height + PopupHeight : Y + Height;
            int right = IsOpen ? X + PopupWidth : X + Width;
            return mouseX >= X && mouseX <= right && mouseY >= Y && mouseY <= bottom;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            _lastMouseX = mouseX;
            _lastMouseY = mouseY;
            base.UpdateInput(mouseX, mouseY, leftDown);

            if (!IsOpen || !leftDown)
            {
                _isDraggingSpectrum = false;
                _isDraggingBrightness = false;
                return;
            }

            if (!_isDraggingSpectrum && !_isDraggingBrightness)
            {
                BeginDragAtPoint(mouseX, mouseY);
            }

            ApplyDrag(mouseX, mouseY);
        }

        public override void Click()
        {
            if (_isDraggingSpectrum || _isDraggingBrightness)
                return;

            if (!IsOpen)
            {
                IsOpen = true;
                return;
            }

            if (BeginDragAtPoint(_lastMouseX, _lastMouseY))
            {
                ApplyDrag(_lastMouseX, _lastMouseY);
                return;
            }

            IsOpen = false;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            if (IsOpen && !Focused)
            {
                IsOpen = false;
                _isDraggingSpectrum = false;
                _isDraggingBrightness = false;
            }

            ControlVisuals.Box(canvas, X, Y, Width, Height, Hovered ? ControlVisuals.SurfaceHover : ControlVisuals.Surface, Focused || IsOpen ? ControlVisuals.Accent : ControlVisuals.Border);
            ControlVisuals.Box(canvas, X + 7, Y + 7, 18, 18, SelectedColor, Color.White, 4f);
            ControlVisuals.TextAt(canvas, "Renk seç", ControlVisuals.Text, X + 35, Y + (Height - ControlVisuals.TextHeight()) / 2);
            DrawChevron(canvas, X + Width - 17, Y + Height / 2, IsOpen);

            if (!IsOpen) return;

            int popupY = Y + Height + 4;
            int popupWidth = PopupWidth;
            ControlVisuals.Box(canvas, X, popupY, popupWidth, PopupHeight, ControlVisuals.Surface, ControlVisuals.Border, 8f);
            DrawSpectrum(canvas, X + Padding, popupY + Padding, popupWidth - Padding * 2, SpectrumHeight);
            DrawBrightness(canvas, X + Padding, popupY + Padding + SpectrumHeight + 12, popupWidth - Padding * 2, BrightnessHeight);
        }

        private void DrawSpectrum(Canvas canvas, int x, int y, int width, int height)
        {
            for (int py = 0; py < height; py++)
            {
                float saturation = 1f - py / (float)Math.Max(1, height - 1);
                for (int px = 0; px < width; px++)
                {
                    float hue = px / (float)Math.Max(1, width - 1);
                    if (IsRoundedPixel(px, py, width, height, 6f)) canvas.DrawPoint(FromHsv(hue, saturation, 1f), x + px, y + py);
                }
            }

            int selectorX = x + (int)(_hue * (width - 1));
            int selectorY = y + (int)((1f - _saturation) * (height - 1));
            ControlVisuals.DrawRoundedOutlineAA(canvas, Color.White, selectorX - 4, selectorY - 4, 9, 9, 4f);
        }

        private void DrawBrightness(Canvas canvas, int x, int y, int width, int height)
        {
            for (int px = 0; px < width; px++)
            {
                Color color = FromHsv(_hue, _saturation, px / (float)Math.Max(1, width - 1));
                for (int py = 0; py < height; py++)
                {
                    if (IsRoundedPixel(px, py, width, height, 5f)) canvas.DrawPoint(color, x + px, y + py);
                }
            }

            ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Border, x, y, width, height, 4f);
            int markerX = x + (int)(_value * (width - 1));
            canvas.DrawLine(Color.White, markerX, y - 2, markerX, y + height + 1);
        }

        private void UpdateSelectedColor(bool notify)
        {
            SelectedColor = FromHsv(_hue, _saturation, _value);
            if (notify) OnColorChanged?.Invoke(SelectedColor);
        }

        private bool BeginDragAtPoint(int mouseX, int mouseY)
        {
            int spectrumX = X + Padding;
            int spectrumY = Y + Height + Padding + 4;
            int spectrumWidth = PopupWidth - Padding * 2;
            if (mouseX >= spectrumX && mouseX < spectrumX + spectrumWidth && mouseY >= spectrumY && mouseY < spectrumY + SpectrumHeight)
            {
                _isDraggingSpectrum = true;
                _isDraggingBrightness = false;
                return true;
            }

            int brightnessY = spectrumY + SpectrumHeight + 12;
            if (mouseX >= spectrumX && mouseX < spectrumX + spectrumWidth && mouseY >= brightnessY && mouseY < brightnessY + BrightnessHeight)
            {
                _isDraggingBrightness = true;
                _isDraggingSpectrum = false;
                return true;
            }

            return false;
        }

        private void ApplyDrag(int mouseX, int mouseY)
        {
            int spectrumX = X + Padding;
            int spectrumY = Y + Height + Padding + 4;
            int spectrumWidth = PopupWidth - Padding * 2;

            if (_isDraggingSpectrum)
            {
                _hue = Clamp((mouseX - spectrumX) / (float)Math.Max(1, spectrumWidth - 1));
                _saturation = 1f - Clamp((mouseY - spectrumY) / (float)Math.Max(1, SpectrumHeight - 1));
                UpdateSelectedColor(true);
            }
            else if (_isDraggingBrightness)
            {
                _value = Clamp((mouseX - spectrumX) / (float)Math.Max(1, spectrumWidth - 1));
                UpdateSelectedColor(true);
            }
        }

        private static bool IsRoundedPixel(int x, int y, int width, int height, float radius)
        {
            float cx = x < radius ? radius : (x >= width - radius ? width - radius - 1 : x);
            float cy = y < radius ? radius : (y >= height - radius ? height - radius - 1 : y);
            float dx = x - cx;
            float dy = y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        private static float Clamp(float value) => Math.Max(0f, Math.Min(1f, value));

        private static Color FromHsv(float hue, float saturation, float value)
        {
            float h = (hue - (float)Math.Floor(hue)) * 6f;
            int segment = (int)h;
            float fraction = h - segment;
            float p = value * (1f - saturation);
            float q = value * (1f - fraction * saturation);
            float t = value * (1f - (1f - fraction) * saturation);
            float red = value, green = t, blue = p;

            if (segment == 1) { red = q; green = value; blue = p; }
            else if (segment == 2) { red = p; green = value; blue = t; }
            else if (segment == 3) { red = p; green = q; blue = value; }
            else if (segment == 4) { red = t; green = p; blue = value; }
            else if (segment == 5) { red = value; green = p; blue = q; }

            return Color.FromArgb(255, (int)(red * 255), (int)(green * 255), (int)(blue * 255));
        }

        private static void DrawChevron(Canvas canvas, int x, int y, bool up)
        {
            int direction = up ? -1 : 1;
            canvas.DrawLine(ControlVisuals.Muted, x - 4, y - direction, x, y + direction * 3);
            canvas.DrawLine(ControlVisuals.Muted, x, y + direction * 3, x + 4, y - direction);
        }
    }
}