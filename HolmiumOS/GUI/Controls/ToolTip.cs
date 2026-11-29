using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class ToolTip : Control
    {
        public string Text { get; set; }

        public ToolTip(string text, int x, int y)
            : base(x, y, ControlVisuals.TextWidth(text ?? "") + 18, ControlVisuals.TextHeight() + 12)
        {
            Text = text ?? "";
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface, ControlVisuals.Border, 6f);
            ControlVisuals.TextAt(canvas, Text, ControlVisuals.Text, X + 9, Y + 6);
        }

        public override void Click() { }
    }
}
