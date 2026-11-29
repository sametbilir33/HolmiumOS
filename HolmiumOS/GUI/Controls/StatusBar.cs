using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class StatusBar : Control
    {
        public string Text { get; set; }

        public StatusBar(string text, int x, int y, int width) : base(x, y, width, 26)
        {
            Text = text ?? "";
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface);
            ControlVisuals.TextAt(canvas, Text, ControlVisuals.Muted, X + 9,
                Y + (Height - ControlVisuals.TextHeight()) / 2);
        }

        public override void Click() { }
    }
}
