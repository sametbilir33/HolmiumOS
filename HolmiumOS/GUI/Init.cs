using System;
using System.IO;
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

        private static int _lastMouseX = int.MinValue;
        private static int _lastMouseY = int.MinValue;
        private static bool _lastLeftBtn = false;
        private static bool _lastRightBtn = false;
        private static bool _lastLoggedIn = false;
        private static int _lastSecond = -1;

        public static bool isGuiLoopRunning = true;

        public static void MarkSceneDirty()
        {
            _sceneDirty = true;
        }

        public static void SetDesktopBackground(System.Drawing.Color color)
        {
            _desktopBackground = color;
            _useCustomDesktopBackground = true;
            MarkSceneDirty();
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
            _lastSecond = DateTime.Now.Second;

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
                    _lastMouseX = mx;
                    _lastMouseY = my;
                    _lastLeftBtn = leftBtn;
                    _lastRightBtn = rightBtn;
                    _sceneDirty = true;
                }

                int nowSecond = DateTime.Now.Second;
                if (nowSecond != _lastSecond)
                {
                    _lastSecond = nowSecond;
                    UpdateOpenClocks();
                }

                if (isLoggedIn)
                    Taskbar.UpdateMouse(canvas);

                DesktopManager.UpdateMouse(canvas);
                WindowManager.UpdateMouse(canvas);
                NotificationManager.UpdateMouse(canvas);
                WindowManager.HandleKeyboard();
                NotificationManager.Update();

                if (!_sceneDirty || _sceneCache == null)
                    continue;

                RenderScene(_sceneCache, isLoggedIn);
                canvas.DrawCanvas(_sceneCache, 0, 0);
                canvas.Display();
                _sceneDirty = false;
            }
        }

        private static void UpdateOpenClocks()
        {
            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                if (AppManager.apps[i] is CalendarClock clock)
                    clock.RefreshClock();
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
