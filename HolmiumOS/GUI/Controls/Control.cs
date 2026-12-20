
using Cosmos.Kernel.System.Graphics;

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
        public bool Enabled = true;
        public bool Focused = false;

        public bool Hovered = false;
        public bool Pressed = false;
        public Action? Clicked;

        public CursorType? Cursor { get; set; }
        public string? ToolTipText { get; set; }
        protected Canvas? _cache;
        protected bool _cacheDirty = true;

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
            Init.MarkDirtyRect(X, Y, Width, Height);
        }

        protected Canvas EnsureCache(int width, int height)
        {
            int w = Math.Max(1, width);
            int h = Math.Max(1, height);
            if (_cache == null || _cache.Width != w || _cache.Height != h)
                _cache = new Canvas(w, h);
            _cache.Clear(global::System.Drawing.Color.Transparent);
            return _cache;
        }

        public abstract void Draw(Canvas canvas);
        public abstract void Click();
        public virtual void ClickAt(int mouseX, int mouseY)
        {
            Click();
            Clicked?.Invoke();
        }

        // Controls receive screen-relative coordinates while a window is processing input.
        // This keeps hover feedback consistent without each control duplicating hit testing.
        public virtual void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            if (!Enabled)
            {
                if (Hovered || Pressed || Focused)
                {
                    Hovered = false;
                    Pressed = false;
                    Focused = false;
                    Invalidate();
                    Init.MarkDirtyRect(X, Y, Width + 1, Height + 1);
                }
                return;
            }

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
