
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI;

namespace HolmiumOS.GUI.Controls
{
    public abstract class Control
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public bool Visible = true;
        public bool Focused = false;

        public bool Hovered = false;
        public bool Pressed = false;

        public CursorType? Cursor { get; set; }

        protected Control(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public abstract void Draw(Canvas canvas);
        public abstract void Click();
        // Controls receive screen-relative coordinates while a window is processing input.
        // This keeps hover feedback consistent without each control duplicating hit testing.
        public virtual void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            Hovered = Contains(mouseX, mouseY);
            Pressed = Hovered && leftDown;
        }
        public virtual bool Contains(int mouseX, int mouseY)
        {
            return mouseX >= X &&
                   mouseX <= X + Width &&
                   mouseY >= Y &&
                   mouseY <= Y + Height;
        }
    }
}
