using System.Drawing;
using HolmiumOS.GUI.Controls;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Apps;
using HolmiumOS.System;

namespace HolmiumOS.GUI
{
    public static class Init
    {
        public static Canvas canvas = null!;

        private static Png? wallpaper;
        private static Canvas? _scaledWallpaperCache;
        private static int _scaledWallpaperWidth;
        private static int _scaledWallpaperHeight;
        private static bool _useCustomDesktopBackground;
        private static Color _desktopBackground = Color.FromArgb(20, 20, 24);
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
        private static long _lastStopwatchUpdateMs;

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

        public static bool IsLiveMode { get; private set; }
        public static string CurrentWallpaperPath { get; private set; } = string.Empty;

        public static string ResourcePath(string path)
        {
            string relativePath = (path ?? string.Empty).TrimStart('/', '\\').Replace('\\', '/');
            return (IsLiveMode ? "/bootmedia/" : "/mnt/boot/") + relativePath;
        }

        public static void SetDesktopBackground(global::System.Drawing.Color color)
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
            _scaledWallpaperCache = null;
            CurrentWallpaperPath = path;
            _useCustomDesktopBackground = false;
            MarkSceneDirty();
            return true;
        }

        public static void Start(bool isLiveMode)
        {
            IsLiveMode = isLiveMode;
            CurrentWallpaperPath = ResourcePath("Resources/Wallpaper.png");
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
                UserConfig.ApplyForCurrentUser();
            }

            PolkitAgent.Initialize();
            _lastLoggedIn = UserManager.IsLoggedIn;
            DateTime startNow = DateTime.Now;
            _lastSecond = startNow.Second;
            _lastMinute = startNow.Minute;
            _lastStopwatchUpdateMs = Environment.TickCount64;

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
                else if (UserManager.IsLocked && !LockScreen.IsActive)
                {
                    LockScreen.Activate();
                }
                else if (!UserManager.IsLocked && LockScreen.IsActive)
                {
                    LockScreen.Deactivate();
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
                long currentTick = Environment.TickCount64;
                if (currentTick - _lastStopwatchUpdateMs >= 10)
                {
                    _lastStopwatchUpdateMs = currentTick;
                    UpdateOpenStopwatches();
                }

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

                if (UserManager.IsLocked)
                {
                    LockScreen.UpdateMouse(canvas);
                    LockScreen.HandleKeyboard();
                    LockScreen.UpdateAnimation();
                    CursorManager.Set(CursorType.Default);
                }
                else
                {
                    bool overWindowContextMenu = WindowManager.ContainsOpenContextMenu(mx, my);
                    if (isLoggedIn && !overWindowContextMenu)
                        Taskbar.UpdateMouse(canvas);

                    if (!Taskbar.MenuOpen && !overWindowContextMenu)
                        DesktopManager.UpdateMouse(canvas);
                    WindowManager.UpdateMouse(canvas);
                    if (WindowManager.activeWindow != null && WindowManager.activeWindow.Dragging)
                        CursorManager.Set(CursorType.Move);
                    else if (WindowManager.activeWindow != null &&
                             WindowManager.activeWindow.Resizing &&
                             !WindowManager.activeWindow.HasOpenPickerPopup)
                        WindowManager.activeWindow.ApplyResizeCursor();
                    else
                    {
                        CursorType hoverCursor = CursorType.Default;
                        Window? pointerWindow = WindowManager.GetWindowAtPointer(mx, my);
                        if (pointerWindow != null)
                        {
                            hoverCursor = pointerWindow.GetHoverCursor(mx, my);
                        }
                        CursorManager.Set(hoverCursor);
                    }
                    if (!WindowManager.ContainsOpenContextMenu(mx, my))
                        NotificationManager.UpdateMouse(canvas);
                    WindowManager.HandleKeyboard();
                    NotificationManager.Update();
                    TaskbarMenu.UpdateScrollAndMouse();
                    TaskbarMenu.UpdateAnimation();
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
                if (AppManager.apps[i] is Clock clock)
                    clock.RefreshClock();
            }
        }

        private static void UpdateOpenStopwatches()
        {
            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                if (AppManager.apps[i] is Stopwatch sw)
                    sw.UpdateDisplay();
            }
        }

        private static void RenderScene(Canvas target, bool isLoggedIn)
        {
            if (UserManager.IsLocked)
            {
                if (LockScreen.NeedsSceneUnderneath)
                {
                    DrawDesktopBackground(target);
                    DesktopManager.Draw(target);
                    WindowManager.Draw(target);
                    if (isLoggedIn)
                        Taskbar.Draw(target);
                }

                LockScreen.Draw(target);
                CursorManager.Draw(target);
                return;
            }

            DrawDesktopBackground(target);

            DesktopManager.Draw(target);
            WindowManager.Draw(target);

            if (isLoggedIn && !UserManager.IsLocked)
                Taskbar.Draw(target);

            NotificationManager.Draw(target);
            ToolTip.DrawOverlay(target);
            WindowManager.DrawContextMenuOverlay(target);
            CursorManager.Draw(target);
        }

        internal static void DrawDesktopBackground(Canvas target)
        {
            if (target == null)
                return;

            if (_useCustomDesktopBackground || wallpaper is null)
            {
                target.Clear(_desktopBackground);
                return;
            }

            int screenW = (int)target.Mode.Width;
            int screenH = (int)target.Mode.Height;
            EnsureScaledWallpaper(screenW, screenH);

            if (_scaledWallpaperCache != null)
                target.DrawCanvas(_scaledWallpaperCache, 0, 0);
            else
                target.DrawImage(wallpaper, 0, 0);
        }

        private static void EnsureScaledWallpaper(int screenW, int screenH)
        {
            if (wallpaper == null || screenW <= 0 || screenH <= 0)
                return;

            if (_scaledWallpaperCache != null &&
                _scaledWallpaperWidth == screenW &&
                _scaledWallpaperHeight == screenH)
                return;

            _scaledWallpaperCache = new Canvas(screenW, screenH);
            _scaledWallpaperWidth = screenW;
            _scaledWallpaperHeight = screenH;

            int srcW = (int)wallpaper.Width;
            int srcH = (int)wallpaper.Height;
            if (srcW <= 0 || srcH <= 0)
            {
                _scaledWallpaperCache.Clear(_desktopBackground);
                return;
            }

            if (srcW == screenW && srcH == screenH)
            {
                _scaledWallpaperCache.DrawImage(wallpaper, 0, 0);
                return;
            }

            int[]? raw = wallpaper.RawData;
            if (raw == null || raw.Length < srcW * srcH)
            {
                _scaledWallpaperCache.Clear(_desktopBackground);
                _scaledWallpaperCache.DrawImage(wallpaper, 0, 0);
                return;
            }

            // Cover (aspect-fill) scaling so wallpaper fills any screen size without distortion
            float scale = Math.Max((float)screenW / srcW, (float)screenH / srcH);
            int scaledW = Math.Max(1, (int)Math.Round(srcW * scale));
            int scaledH = Math.Max(1, (int)Math.Round(srcH * scale));
            int offsetX = (scaledW - screenW) / 2;
            int offsetY = (scaledH - screenH) / 2;

            for (int py = 0; py < screenH; py++)
            {
                int sy = Math.Clamp((int)((long)(py + offsetY) * srcH / scaledH), 0, srcH - 1);
                int rowOffset = sy * srcW;

                for (int px = 0; px < screenW; px++)
                {
                    int sx = Math.Clamp((int)((long)(px + offsetX) * srcW / scaledW), 0, srcW - 1);
                    int argb = raw[rowOffset + sx];
                    _scaledWallpaperCache.DrawPoint(
                        Color.FromArgb(255, (argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF),
                        px,
                        py);
                }
            }
        }

        private static Png? LoadWallpaper()
        {
            string path = ResourcePath("Resources/Wallpaper.png");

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