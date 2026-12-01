using System;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class Slider : Control
    {
        private int _value;
        private bool _dragging;
        private bool _wasLeftDown;

        public int Minimum { get; set; } = 0;
        public int Maximum { get; set; } = 100;
        public int Value
        {
            get => _value;
            set => _value = Math.Max(Minimum, Math.Min(Maximum, value));
        }

        public Action<int>? OnValueChanged;

        public Slider(int x, int y, int width) : base(x, y, width, 28)
        {
            Value = 50;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            bool isHovered = Contains(mouseX, mouseY);
            if (leftDown && isHovered && !_wasLeftDown)
                _dragging = true;
            else if (!leftDown)
                _dragging = false;
            _wasLeftDown = leftDown;

            base.UpdateInput(mouseX, mouseY, leftDown);
            if (_dragging && leftDown) SetFromMouse(mouseX);
        }

        public override void Click() { }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;

            int trackY = Y + Height / 2 - 3;
            int travelWidth = Math.Max(1, Width - 16);
            int filled = 8 + travelWidth * (Value - Minimum) / Math.Max(1, Maximum - Minimum);
            ControlVisuals.Box(canvas, X + 8, trackY, travelWidth, 6, ControlVisuals.SurfaceHover, ControlVisuals.Border, 3f);
            ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.Accent, X + 8, trackY, Math.Max(2, filled - 8), 6, 3f);
            ControlVisuals.Box(canvas, X + filled - 7, Y + Height / 2 - 8, 14, 16,
                Hovered ? ControlVisuals.Text : ControlVisuals.Accent, ControlVisuals.Border, 7f);
        }

        private void SetFromMouse(int mouseX)
        {
            int range = Math.Max(1, Maximum - Minimum);
            int raw = Minimum + (mouseX - (X + 8)) * range / Math.Max(1, Width - 16);
            int previous = Value;
            Value = raw;
            if (Value != previous) OnValueChanged?.Invoke(Value);
        }
    }
}
