using System;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class LinkLabel : Control
    {
        private string _text;

        public string Text
        {
            get => _text;
            set
            {
                _text = value ?? "";
                Width = ControlVisuals.TextWidth(_text);
                Height = ControlVisuals.TextHeight();
                Invalidate();
            }
        }

        public Action? ClickAction { get; set; }

        public LinkLabel(string text, int x, int y)
            : base(x, y, ControlVisuals.TextWidth(text ?? ""), ControlVisuals.TextHeight())
        {
            _text = text ?? "";
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null)
                return;

            ControlVisuals.TextAt(canvas, Text, Hovered ? ControlVisuals.Text : ControlVisuals.Accent, X, Y);
            if (Width > 0)
            {
                canvas.DrawLine(Hovered ? ControlVisuals.Text : ControlVisuals.Accent,
                    X, Y + Height - 1, X + Width - 1, Y + Height - 1);
            }
        }

        public override void Click()
        {
            ClickAction?.Invoke();
        }
    }
}
