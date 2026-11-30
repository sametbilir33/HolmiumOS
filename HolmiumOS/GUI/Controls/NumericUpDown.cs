using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class NumericUpDown : Control
    {
        private int _minimum = 0;
        private int _maximum = 100;
        private int _step = 1;
        private int _value = 0;

        public int Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;
                if (_maximum < _minimum)
                    _maximum = _minimum;
                Value = _value;
                Invalidate();
            }
        }

        public int Maximum
        {
            get => _maximum;
            set
            {
                _maximum = value;
                if (_minimum > _maximum)
                    _minimum = _maximum;
                Value = _value;
                Invalidate();
            }
        }

        public int Step
        {
            get => _step;
            set => _step = Math.Max(1, value);
        }

        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, _minimum, _maximum);
                if (_value == clamped) return;
                _value = clamped;
                Invalidate();
                ValueChanged?.Invoke(_value);
            }
        }

        public Action<int>? ValueChanged;

        private const int SpinnerWidth = 24;
        private const int SpinnerGap = 2;
        private const int PaddingX = 8;
        private const float CornerRadius = 8f;
        private const float ButtonRadius = 5f;

        private static readonly Color BackgroundColor = Color.FromArgb(35, 35, 39);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color FocusBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color HoverBorderColor = Color.FromArgb(115, 115, 125);
        private static readonly Color ButtonBg = Color.FromArgb(53, 53, 57);
        private static readonly Color ButtonHoverBg = Color.FromArgb(68, 68, 73);
        private static readonly Color ButtonPressedBg = Color.FromArgb(42, 42, 46);
        private static readonly Color ArrowColor = Color.FromArgb(246, 245, 244);
        private static readonly Color DisabledArrowColor = Color.FromArgb(115, 115, 124);

        private enum SpinnerHit { None, Up, Down }

        private SpinnerHit _hoveredSpinner = SpinnerHit.None;
        private SpinnerHit _pressedSpinner = SpinnerHit.None;

        private Canvas? _boxCache;
        private bool _lastFocused;
        private bool _lastHovered;
        private int _lastWidth;
        private int _lastHeight;
        private SpinnerHit _lastHoverSpinner = SpinnerHit.None;
        private SpinnerHit _lastPressedSpinner = SpinnerHit.None;
        private int _lastValue = int.MinValue;

        public NumericUpDown(int x, int y, int width, int height = 32, int value = 0, int minimum = 0, int maximum = 100, int step = 1)
            : base(x, y, width, height)
        {
            _minimum = minimum;
            _maximum = maximum >= minimum ? maximum : minimum;
            _step = Math.Max(1, step);
            _value = Math.Clamp(value, _minimum, _maximum);
            _lastWidth = width;
            _lastHeight = height;
        }

        public override void Invalidate()
        {
            _lastWidth = -1;
            base.Invalidate();
        }

        public void StepUp()
        {
            long next = (long)_value + _step;
            Value = next > _maximum ? _maximum : (int)next;
        }

        public void StepDown()
        {
            long next = (long)_value - _step;
            Value = next < _minimum ? _minimum : (int)next;
        }

        private void GetSpinnerRects(out int btnX, out int upY, out int upH, out int downY, out int downH)
        {
            btnX = X + Width - SpinnerWidth - 2;
            int totalH = Math.Max(4, Height - 4);
            upH = Math.Max(2, (totalH - SpinnerGap) / 2);
            downH = Math.Max(2, totalH - upH - SpinnerGap);
            upY = Y + 2;
            downY = upY + upH + SpinnerGap;
        }

        private SpinnerHit HitTestSpinner(int mx, int my)
        {
            GetSpinnerRects(out int btnX, out int upY, out int upH, out int downY, out int downH);
            int right = btnX + SpinnerWidth;

            if (mx >= btnX && mx < right)
            {
                if (my >= upY && my < upY + upH)
                    return SpinnerHit.Up;
                if (my >= downY && my < downY + downH)
                    return SpinnerHit.Down;
            }
            return SpinnerHit.None;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            SpinnerHit nextHover = Contains(mouseX, mouseY) ? HitTestSpinner(mouseX, mouseY) : SpinnerHit.None;
            SpinnerHit nextPressed = (nextHover != SpinnerHit.None && leftDown) ? nextHover : SpinnerHit.None;

            bool spinnerChanged = nextHover != _hoveredSpinner || nextPressed != _pressedSpinner;
            _hoveredSpinner = nextHover;
            _pressedSpinner = nextPressed;

            base.UpdateInput(mouseX, mouseY, leftDown);

            if (spinnerChanged)
                Invalidate();
        }

        private static void DrawTriangleUp(Canvas canvas, Color color, int cx, int cy)
        {
            canvas.DrawLine(color, cx - 4, cy + 2, cx, cy - 2);
            canvas.DrawLine(color, cx, cy - 2, cx + 4, cy + 2);
            canvas.DrawLine(color, cx - 3, cy + 2, cx + 3, cy + 2);
        }

        private static void DrawTriangleDown(Canvas canvas, Color color, int cx, int cy)
        {
            canvas.DrawLine(color, cx - 4, cy - 2, cx, cy + 2);
            canvas.DrawLine(color, cx, cy + 2, cx + 4, cy - 2);
            canvas.DrawLine(color, cx - 3, cy - 2, cx + 3, cy - 2);
        }

        private void RebuildCache(Color borderColor)
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            ControlVisuals.FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius);

            int btnX = Width - SpinnerWidth - 2;
            int totalH = Math.Max(4, Height - 4);
            int upH = Math.Max(2, (totalH - SpinnerGap) / 2);
            int downH = Math.Max(2, totalH - upH - SpinnerGap);
            int upY = 2;
            int downY = upY + upH + SpinnerGap;

            bool canUp = _value < _maximum;
            bool canDown = _value > _minimum;

            Color upBg = !canUp ? ButtonBg :
                (_pressedSpinner == SpinnerHit.Up ? ButtonPressedBg :
                (_hoveredSpinner == SpinnerHit.Up ? ButtonHoverBg : ButtonBg));

            Color downBg = !canDown ? ButtonBg :
                (_pressedSpinner == SpinnerHit.Down ? ButtonPressedBg :
                (_hoveredSpinner == SpinnerHit.Down ? ButtonHoverBg : ButtonBg));

            float btnRad = Math.Min(ButtonRadius, Math.Min(SpinnerWidth, upH) / 2f);
            ControlVisuals.FillRoundedRectAA(_boxCache, upBg, btnX, upY, SpinnerWidth, upH, btnRad);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, BorderColor, btnX, upY, SpinnerWidth, upH, btnRad);

            float downRad = Math.Min(ButtonRadius, Math.Min(SpinnerWidth, downH) / 2f);
            ControlVisuals.FillRoundedRectAA(_boxCache, downBg, btnX, downY, SpinnerWidth, downH, downRad);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, BorderColor, btnX, downY, SpinnerWidth, downH, downRad);

            int arrowCx = btnX + SpinnerWidth / 2;
            DrawTriangleUp(_boxCache, canUp ? ArrowColor : DisabledArrowColor, arrowCx, upY + upH / 2);
            DrawTriangleDown(_boxCache, canDown ? ArrowColor : DisabledArrowColor, arrowCx, downY + downH / 2);

            _lastFocused = Focused;
            _lastHovered = Hovered;
            _lastWidth = Width;
            _lastHeight = Height;
            _lastHoverSpinner = _hoveredSpinner;
            _lastPressedSpinner = _pressedSpinner;
            _lastValue = _value;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Color borderColor = Focused ? FocusBorderColor : Hovered ? HoverBorderColor : BorderColor;

            if (_boxCache == null ||
                _lastFocused != Focused ||
                _lastHovered != Hovered ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastHoverSpinner != _hoveredSpinner ||
                _lastPressedSpinner != _pressedSpinner ||
                _lastValue != _value)
            {
                RebuildCache(borderColor);
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);

            int textAreaRight = X + Width - SpinnerWidth - 6;
            int availableW = Math.Max(0, textAreaRight - (X + PaddingX));
            string display = ControlVisuals.Ellipsis(_value.ToString(), availableW);
            int textH = ControlVisuals.TextHeight();
            int textY = Y + (Height - textH) / 2;

            ControlVisuals.TextAt(canvas, display, ControlVisuals.Text, X + PaddingX, textY);
        }

        public override void Click()
        {
            Focused = true;
            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;

            SpinnerHit hit = HitTestSpinner(mx, my);
            if (hit == SpinnerHit.Up)
                StepUp();
            else if (hit == SpinnerHit.Down)
                StepDown();
            else
                Invalidate();
        }
    }
}