using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Apps;
using HolmiumOS.System;
using HolmiumOS.Storage;
using System.Threading;
using HolmiumOS.GUI.Rendering;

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
        private static bool _sceneDirty = true;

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
            DirtyRectManager.MarkFullRedraw();
        }

        public static void MarkDirtyRect(int x, int y, int width, int height) =>
            MarkDirtyRect(new Rectangle(x, y, width, height));

        public static void MarkDirtyRect(Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            int screenW = canvas?.Width ?? 0;
            int screenH = canvas?.Height ?? 0;
            if (screenW > 0 && screenH > 0)
                DirtyRectManager.Add(rect, screenW, screenH);

            _sceneDirty = true;
        }

        public static void MarkCursorDirtyRect(Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            int screenW = canvas?.Width ?? 0;
            int screenH = canvas?.Height ?? 0;
            if (screenW > 0 && screenH > 0) DirtyRectManager.Add(rect, screenW, screenH);
        }

        public static void MarkMovedRect(Rectangle oldRect, Rectangle newRect)
        {
            MarkDirtyRect(oldRect);
            MarkDirtyRect(newRect);
        }

        public static bool IsLiveMode { get; private set; }
        public static string CurrentWallpaperPath { get; private set; } = string.Empty;

        public static string ResourcePath(string path)
        {
            string relativePath = (path ?? string.Empty).TrimStart('/', '\\').Replace('\\', '/');
            string root = StorageManager.IsLiveMode ? StorageManager.BootMedia?.MountPoint ?? string.Empty : "/mnt/boot";
            return string.IsNullOrEmpty(root) ? string.Empty : root.TrimEnd('/') + "/" + relativePath;
        }

        public static void SetDesktopBackground(Color color)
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
            DirtyRectManager.MarkFullRedraw();

            FontManager.Initialize();

            RenderEngine renderer = new RenderEngine(new CosmosDisplayBackend());
            if (!renderer.TryAcquireSurface(out Canvas initialSurface, out _))
                throw new InvalidOperationException("No primary display is available.");

            canvas = initialSurface;
            MouseManager.SetScreenSize(canvas.Width, canvas.Height);

            CursorManager.Initialize();

            wallpaper = LoadWallpaper();

            if (isLiveMode)
            {
                if (!UserManager.UserExists("root"))
                    UserManager.CreateRoot("root");

                UserManager.Login("root", "root");
                UserConfig.ApplyForCurrentUser();
                AppManager.Run(new MessageBox("Live Mode", "Live mode acik."));
            }

            PolkitAgent.Initialize();
            _lastLoggedIn = UserManager.IsLoggedIn;
            DateTime startNow = DateTime.Now;
            _lastSecond = startNow.Second;
            _lastMinute = startNow.Minute;

            while (isGuiLoopRunning)
            {
                if (!renderer.TryAcquireSurface(out Canvas activeCanvas, out bool surfaceChanged))
                {
                    Thread.Sleep(10);
                    continue;
                }

                if (surfaceChanged)
                {
                    canvas = activeCanvas;
                    MouseManager.SetScreenSize(canvas.Width, canvas.Height);
                    MarkSceneDirty();
                }

                bool isLoggedIn = UserManager.IsLoggedIn;
                if (isLoggedIn != _lastLoggedIn)
                {
                    _lastLoggedIn = isLoggedIn;
                    MarkSceneDirty();
                }

                if (!isLoggedIn && !LoginScreen.IsActive)
                {
                    LoginScreen.Activate();
                }
                else if (isLoggedIn && LoginScreen.IsActive)
                {
                    LoginScreen.Deactivate();
                }

                if (UserManager.IsLocked && !LockScreen.IsActive)
                {
                    LockScreen.Activate();
                }
                else if (!UserManager.IsLocked && LockScreen.IsActive)
                {
                    LockScreen.Deactivate();
                }

                int mx = MouseManager.X;
                int my = MouseManager.Y;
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
                        MarkCursorDirtyRect(CursorManager.GetBounds(_lastMouseX, _lastMouseY, canvas.Width, canvas.Height));

                    MarkCursorDirtyRect(CursorManager.GetBounds(mx, my, canvas.Width, canvas.Height));

                    if (leftBtn != _lastLeftBtn || rightBtn != _lastRightBtn)
                        MarkSceneDirty();

                    _lastMouseX = mx;
                    _lastMouseY = my;
                    _lastLeftBtn = leftBtn;
                    _lastRightBtn = rightBtn;
                }

                DateTime now = DateTime.Now;
                AppManager.UpdateApps();

                if (now.Second != _lastSecond)
                {
                    _lastSecond = now.Second;
                }

                if (now.Minute != _lastMinute)
                {
                    _lastMinute = now.Minute;
                    if (isLoggedIn)
                        MarkSceneDirty();
                }

                if (LoginScreen.IsActive)
                {
                    LoginScreen.UpdateMouse(canvas);
                    LoginScreen.HandleKeyboard();
                    LoginScreen.UpdateAnimation();
                    CursorManager.Set(CursorType.Default);
                }
                else if (UserManager.IsLocked)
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
                    do WindowManager.HandleKeyboard(); while (KeyboardManager.KeyAvailable);
                    NotificationManager.Update();
                    TaskbarMenu.UpdateScrollAndMouse();
                    TaskbarMenu.UpdateAnimation();
                }

                if (_sceneDirty || DirtyRectManager.IsFullRedraw || DirtyRectManager.Count > 0)
                {
                    bool sceneDirty = _sceneDirty;
                    _sceneDirty = false;

                    if (!renderer.RenderFrame(isLoggedIn, surfaceChanged, sceneDirty))
                        _sceneDirty = true;
                }

                if (!_sceneDirty && !DirtyRectManager.IsFullRedraw && DirtyRectManager.Count == 0)
                    Thread.Sleep(1);
            }
        }

        private static void RenderScene(Canvas target, bool isLoggedIn)
        {
            if (LoginScreen.IsActive)
            {
                LoginScreen.Draw(target);
                CursorManager.Draw(target);
                return;
            }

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
            Controls.ToolTip.DrawOverlay(target);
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

            int screenW = target.Mode.Width;
            int screenH = target.Mode.Height;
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

            int srcW = wallpaper.Width;
            int srcH = wallpaper.Height;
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
    }
}