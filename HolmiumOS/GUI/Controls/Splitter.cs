using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI;

namespace HolmiumOS.GUI.Controls
{
    public class Splitter : Control
    {
        private bool _wasLeftDown;
        private bool _dragging;
        private int _lastPointer;

        public bool Vertical { get; }
        public Action<int>? OnMoved { get; set; }

        public Splitter(int x, int y, int width, int height, bool vertical = true)
            : base(x, y, width, height)
        {
            Vertical = vertical;
            Cursor = vertical ? CursorType.ResizeE : CursorType.ResizeS;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            bool justPressed = leftDown && !_wasLeftDown;
            _wasLeftDown = leftDown;
            base.UpdateInput(mouseX, mouseY, leftDown);

            int pointer = Vertical ? mouseX : mouseY;
            if (!leftDown)
            {
                _dragging = false;
                return;
            }

            if (justPressed && Contains(mouseX, mouseY))
            {
                _dragging = true;
                _lastPointer = pointer;
            }

            if (!_dragging)
                return;

            int delta = pointer - _lastPointer;
            if (delta == 0)
                return;

            _lastPointer = pointer;
            if (Vertical)
            {
                X += delta;
                BaseX += delta;
            }
            else
            {
                Y += delta;
                BaseY += delta;
            }

            OnMoved?.Invoke(delta);
            Invalidate();
            Init.MarkSceneDirty();
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            Color color = Hovered || _dragging ? ControlVisuals.Accent : ControlVisuals.Border;
            ControlVisuals.FillRoundedRectAA(canvas, color, X, Y, Width, Height,
                Math.Min(3f, Math.Min(Width, Height) / 2f));
        }

        public override void Click()
        {
        }
    }
}
