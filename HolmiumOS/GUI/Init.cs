using System;
using System.Drawing;
using System.IO;
using System.Threading;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Apps;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI
{
    public static class Init
    {
        public static Canvas canvas = null!;

        private static Png? wallpaper;
        private static bool _useCustomDesktopBackground;
        private static System.Drawing.Color _desktopBackground = System.Drawing.Color.FromArgb(20, 20, 24);
        private static Canvas? _sceneCache;
        private static bool _sceneDirty = true;
        private static bool _fullSceneDirty = true;
        private static Rectangle _dirtyRect = Rectangle.Empty;

        private static int _lastMouseX = int.MinValue;
        private static int _lastMouseY = int.MinValue;
        private static bool _lastLeftBtn = false;
        private static bool _lastRightBtn = false;
        private static bool _lastLoggedIn = false;
        private static int _lastSecond = -1;
        private static int _lastMinute = -1;

        public static bool isGuiLoopRunning = true;

        public static void MarkSceneDirty()
        {
            _sceneDirty = true;
            _fullSceneDirty = true;
            DirtyRectManager.MarkFullRedraw();
        }

        public static void MarkDirtyRect(int x, int y, int width, int height)
        {
            MarkDirtyRect(new Rectangle(x, y, width, height));
        }

        public static void MarkDirtyRect(Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            if (canvas != null)
            {
                DirtyRectManager.Add(rect, (int)canvas.Width, (int)canvas.Height);
                Rectangle screen = new Rectangle(0, 0, (int)canvas.Width, (int)canvas.Height);
                rect = Rectangle.Intersect(rect, screen);
                if (rect.IsEmpty)
                    return;
            }

            _dirtyRect = _dirtyRect.IsEmpty ? rect : Rectangle.Union(_dirtyRect, rect);
            _sceneDirty = true;
        }

        public static void MarkMovedRect(Rectangle oldRect, Rectangle newRect)
        {
            if (canvas != null)
                DirtyRectManager.AddMove(oldRect, newRect, (int)canvas.Width, (int)canvas.Height);
            MarkDirtyRect(oldRect);
            MarkDirtyRect(newRect);
        }

        public static string CurrentWallpaperPath { get; private set; } = "/cdrom/Resources/Wallpaper.png";

        public static void SetDesktopBackground(System.Drawing.Color color)
        {
            _desktopBackground = color;
            _useCustomDesktopBackground = true;
            MarkSceneDirty();
        }

        public static bool SetWallpaper(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            using FileStream stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read
            );

            wallpaper = new Png(stream);
            CurrentWallpaperPath = path;
            _useCustomDesktopBackground = false;
            MarkSceneDirty();
            return true;
        }

        public static void Start(bool isLiveMode)
        {
            isGuiLoopRunning = true;
            _sceneDirty = true;

            FontManager.Initialize();

            canvas = Canvas.GetFullScreen();
            _sceneCache = new Canvas(canvas.Width, canvas.Height);

            MouseManager.SetScreenSize(canvas.Width, canvas.Height);

            CursorManager.Initialize();

            wallpaper = LoadWallpaper();

            if (isLiveMode)
            {
                if (!UserManager.UserExists("root"))
                    UserManager.CreateRoot("root");

                UserManager.Login("root", "root");
            }

            _lastLoggedIn = UserManager.IsLoggedIn;
            DateTime startNow = DateTime.Now;
            _lastSecond = startNow.Second;
            _lastMinute = startNow.Minute;

            while (isGuiLoopRunning)
            {
                bool isLoggedIn = UserManager.IsLoggedIn;
                if (isLoggedIn != _lastLoggedIn)
                {
                    _lastLoggedIn = isLoggedIn;
                    _sceneDirty = true;
                }

                bool isLoginAppOpen = CheckIfLoginIsOpen();
                if (!isLoggedIn && !isLoginAppOpen)
                {
                    AppManager.Run<Login>(60, 60);
                    _sceneDirty = true;
                }

                int mx = (int)MouseManager.X;
                int my = (int)MouseManager.Y;
                bool leftBtn = MouseManager.LeftButton;
                bool rightBtn = MouseManager.RightButton;

                bool inputChanged =
                    mx != _lastMouseX ||
                    my != _lastMouseY ||
                    leftBtn != _lastLeftBtn ||
                    rightBtn != _lastRightBtn;

                if (inputChanged)
                {
                    if (_lastMouseX != int.MinValue && _lastMouseY != int.MinValue)
                        MarkDirtyRect(_lastMouseX, _lastMouseY, 24, 24);

                    MarkDirtyRect(mx, my, 24, 24);

                    if (leftBtn != _lastLeftBtn || rightBtn != _lastRightBtn)
                        _fullSceneDirty = true;

                    _lastMouseX = mx;
                    _lastMouseY = my;
                    _lastLeftBtn = leftBtn;
                    _lastRightBtn = rightBtn;
                    _sceneDirty = true;
                }

                DateTime now = DateTime.Now;
                if (now.Second != _lastSecond)
                {
                    _lastSecond = now.Second;
                    UpdateOpenClocks();
                }

                if (now.Minute != _lastMinute)
                {
                    _lastMinute = now.Minute;
                    if (isLoggedIn)
                        _sceneDirty = true;
                }

                if (isLoggedIn)
                    Taskbar.UpdateMouse(canvas);

                if (!Taskbar.MenuOpen)
                    DesktopManager.UpdateMouse(canvas);
                WindowManager.UpdateMouse(canvas);
                if (WindowManager.activeWindow != null && WindowManager.activeWindow.Dragging)
                    CursorManager.Set(CursorType.Move);
                else if (WindowManager.activeWindow != null && WindowManager.activeWindow.Resizing)
                    WindowManager.activeWindow.ApplyResizeCursor();
                else
                {
                    CursorType hoverCursor = CursorType.Default;
                    var windows = WindowManager.GetWindows();
                    for (int i = windows.Count - 1; i >= 0; i--)
                    {
                        var w = windows[i];
                        if (w != null && !w.IsMinimized && mx >= w.X - 6 && mx <= w.X + w.Width + 6 && my >= w.Y - 6 && my <= w.Y + w.Height + 6)
                        {
                            hoverCursor = w.GetHoverCursor(mx, my);
                            break;
                        }
                    }
                    CursorManager.Set(hoverCursor);
                }
                NotificationManager.UpdateMouse(canvas);
                WindowManager.HandleKeyboard();
                NotificationManager.Update();
                TaskbarMenu.UpdateScrollAndMouse();
                TaskbarMenu.UpdateAnimation();

                if (!_sceneDirty || _sceneCache == null)
                {
                    Thread.Sleep(10);
                    continue;
                }

                long renderStart = Environment.TickCount64;
                DirtyRectManager.BeginFrame((int)canvas.Width, (int)canvas.Height);
                RenderScene(_sceneCache, isLoggedIn);
                canvas.DrawCanvas(_sceneCache, 0, 0);
                canvas.Display();
                DirtyRectManager.EndFrame(Environment.TickCount64 - renderStart);
                _sceneDirty = false;
                _fullSceneDirty = false;
                _dirtyRect = Rectangle.Empty;
            }
        }

        private static void UpdateOpenClocks()
        {
            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                if (AppManager.apps[i] is CalendarClock clock)
                    clock.RefreshClock();
                else if (AppManager.apps[i] is Stopwatch sw)
                    sw.UpdateDisplay();
            }
        }

        private static void RenderScene(Canvas target, bool isLoggedIn)
        {
            if (!_useCustomDesktopBackground && wallpaper is not null)
                target.DrawImage(wallpaper, 0, 0);
            else
                target.Clear(_desktopBackground);

            DesktopManager.Draw(target);
            WindowManager.Draw(target);

            if (isLoggedIn)
                Taskbar.Draw(target);

            NotificationManager.Draw(target);
            CursorManager.Draw(target);
        }

        private static Png? LoadWallpaper()
        {
            const string path = "/cdrom/Resources/Wallpaper.png";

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

        private static bool CheckIfLoginIsOpen()
        {
            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                if (AppManager.apps[i] is Login)
                    return true;
            }

            return false;
        }
    }
}
