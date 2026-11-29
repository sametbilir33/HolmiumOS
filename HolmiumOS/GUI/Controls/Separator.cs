using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class Separator : Control
    {
        public bool Vertical { get; }
        public Color Color { get; set; } = Color.FromArgb(78, 78, 90);

        public Separator(int x, int y, int length, bool vertical = false)
            : base(x, y, vertical ? 1 : length, vertical ? length : 1)
        {
            Vertical = vertical;
        }

        public override void Draw(Canvas canvas)
        {
            if (Visible) canvas.DrawLine(Color, X, Y, X + Width - 1, Y + Height - 1);
        }

        public override void Click() { }
    }
}
