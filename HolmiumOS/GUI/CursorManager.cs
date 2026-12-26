using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.GUI
{
    public enum CursorType
    {
        Default,
        Move,
        ResizeN,
        ResizeS,
        ResizeW,
        ResizeE,
        ResizeNW,
        ResizeNE,
        ResizeSW,
        ResizeSE
    }

    public static class CursorManager
    {
        private static Png? defaultCursor;
        private static Png? moveCursor;
        private static Png? resizeNCursor;
        private static Png? resizeSCursor;
        private static Png? resizeWCursor;
        private static Png? resizeECursor;
        private static Png? resizeNWCursor;
        private static Png? resizeNECursor;
        private static Png? resizeSWCursor;
        private static Png? resizeSECursor;

        private static Rectangle _lastDrawnBounds = Rectangle.Empty;

        public static CursorType Current { get; private set; } = CursorType.Default;

        private static bool _hidden;
        public static bool Hidden
        {
            get => _hidden;
            set { if (_hidden == value) return; _hidden = value; InvalidateCurrentPosition(); }
        }

        public static void Initialize()
        {
            defaultCursor = LoadPng(Init.ResourcePath("Resources/Cursor.png"));
            moveCursor = LoadPng(Init.ResourcePath("Resources/CursorMove.png"));
            resizeNCursor = LoadPng(Init.ResourcePath("Resources/CursorResizeN.png"));
            resizeSCursor = LoadPng(Init.ResourcePath("Resources/CursorResizeS.png"));
            resizeWCursor = LoadPng(Init.ResourcePath("Resources/CursorResizeW.png"));
            resizeECursor = LoadPng(Init.ResourcePath("Resources/CursorResizeE.png"));
            resizeNWCursor = LoadPng(Init.ResourcePath("Resources/CursorResizeNW.png"));
            resizeNECursor = LoadPng(Init.ResourcePath("Resources/CursorResizeNE.png"));
            resizeSWCursor = LoadPng(Init.ResourcePath("Resources/CursorResizeSW.png"));
            resizeSECursor = LoadPng(Init.ResourcePath("Resources/CursorResizeSE.png"));
            Current = CursorType.Default;
            _lastDrawnBounds = Rectangle.Empty;
        }

        public static void Set(CursorType type)
        {
            if (Current == type)
                return;

            Current = type;
            InvalidateCurrentPosition();
        }

        public static void Reset()
        {
            if (Current == CursorType.Default)
                return;

            Current = CursorType.Default;
            InvalidateCurrentPosition();
        }

        public static void InvalidateCurrentPosition()
        {
            if (Init.canvas == null)
                return;

            Rectangle currentBounds = GetBounds(MouseManager.X, MouseManager.Y, Init.canvas.Width, Init.canvas.Height);
            if (!_lastDrawnBounds.IsEmpty)
                Init.MarkDirtyRect(_lastDrawnBounds);

            if (!currentBounds.IsEmpty)
                Init.MarkDirtyRect(currentBounds);
        }

        public static Rectangle GetBounds(int mouseX, int mouseY, int screenWidth, int screenHeight)
        {
            Png? img = ResolveCursor(Current);
            if (img is null || screenWidth <= 0 || screenHeight <= 0)
                return Rectangle.Empty;

            GetHotspotOffset(Current, img, out int offsetX, out int offsetY);

            int x = Clamp(mouseX + offsetX, 0, screenWidth - 1);
            int y = Clamp(mouseY + offsetY, 0, screenHeight - 1);
            int w = Math.Min(img.Width, screenWidth - x);
            int h = Math.Min(img.Height, screenHeight - y);

            if (w <= 0 || h <= 0)
                return Rectangle.Empty;

            return new Rectangle(x, y, w, h);
        }

        public static void Draw(Canvas canvas)
        {
            if (canvas is null || Hidden)
                return;

            Png? img = ResolveCursor(Current);
            if (img is null)
                return;

            GetHotspotOffset(Current, img, out int offsetX, out int offsetY);

            int x = Clamp(MouseManager.X + offsetX, 0, canvas.Width - 1);
            int y = Clamp(MouseManager.Y + offsetY, 0, canvas.Height - 1);

            canvas.DrawImage(img, x, y);
            _lastDrawnBounds = new Rectangle(x, y, img.Width, img.Height);
        }

        public static int GetWidth()
        {
            return defaultCursor is null ? 0 : defaultCursor.Width;
        }

        public static int GetHeight()
        {
            return defaultCursor is null ? 0 : defaultCursor.Height;
        }

        private static Png? ResolveCursor(CursorType type)
        {
            return type switch
            {
                CursorType.Move => moveCursor,
                CursorType.ResizeN => resizeNCursor,
                CursorType.ResizeS => resizeSCursor,
                CursorType.ResizeW => resizeWCursor,
                CursorType.ResizeE => resizeECursor,
                CursorType.ResizeNW => resizeNWCursor,
                CursorType.ResizeNE => resizeNECursor,
                CursorType.ResizeSW => resizeSWCursor,
                CursorType.ResizeSE => resizeSECursor,
                _ => defaultCursor
            } ?? defaultCursor;
        }

        private static void GetHotspotOffset(CursorType type, Png img, out int offsetX, out int offsetY)
        {
            offsetX = type == CursorType.Default ? 0 : -(img.Width / 2);
            offsetY = type == CursorType.Default ? 0 : -(img.Height / 2);
        }

        private static Png? LoadPng(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                using FileStream stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read
                );

                return new Png(stream);
            }
            catch (Exception ex)
            {
                LogManager.Error("CursorManager", "Cursor hatasi: " + ex);
                return null;
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            if (min > max)
                return min;

            if (value < min)
                return min;

            if (value > max)
                return max;

            return value;
        }
    }
}