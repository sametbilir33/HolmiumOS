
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

        public int BaseX;
        public int BaseY;
        public int BaseWidth;
        public int BaseHeight;

        public bool Visible = true;
        public bool Focused = false;

        public bool Hovered = false;
        public bool Pressed = false;

        protected Canvas? _cache;
        protected bool _cacheDirty = true;

        public CursorType? Cursor { get; set; }

        protected Control(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            BaseX = x;
            BaseY = y;
            BaseWidth = width;
            BaseHeight = height;
        }

        public virtual void Invalidate()
        {
            _cacheDirty = true;
        }

        public abstract void Draw(Canvas canvas);
        public abstract void Click();
        // Controls receive screen-relative coordinates while a window is processing input.
        // This keeps hover feedback consistent without each control duplicating hit testing.
        public virtual void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            bool newHovered = Contains(mouseX, mouseY);
            bool newPressed = newHovered && leftDown;

            if (newHovered != Hovered || newPressed != Pressed)
            {
                Hovered = newHovered;
                Pressed = newPressed;
                Invalidate();
                Init.MarkDirtyRect(X, Y, Width + 1, Height + 1);
            }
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
