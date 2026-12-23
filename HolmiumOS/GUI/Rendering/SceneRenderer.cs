using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Rendering
{
    public static class SceneRenderer
    {
        public static void Render(Canvas canvas, bool isLoggedIn, bool forceBaseScene)
        {
            if (canvas == null)
                return;

            if (LoginScreen.IsActive)
            {
                if (forceBaseScene || LoginScreen.NeedsSceneUnderneath)
                    DrawDesktopScene(canvas, isLoggedIn);

                LoginScreen.Draw(canvas);
                CursorManager.Draw(canvas);
                return;
            }

            if (UserManager.IsLocked)
            {
                if (forceBaseScene || LockScreen.NeedsSceneUnderneath)
                    DrawDesktopScene(canvas, isLoggedIn);

                LockScreen.Draw(canvas);
                CursorManager.Draw(canvas);
                return;
            }

            DrawDesktopScene(canvas, isLoggedIn);
            NotificationManager.Draw(canvas);
            ToolTip.DrawOverlay(canvas);
            WindowManager.DrawContextMenuOverlay(canvas);
            CursorManager.Draw(canvas);
        }

        private static void DrawDesktopScene(Canvas canvas, bool isLoggedIn)
        {
            Init.DrawDesktopBackground(canvas);
            DesktopManager.Draw(canvas);
            WindowManager.Draw(canvas);

            if (isLoggedIn)
                Taskbar.Draw(canvas);
        }
    }
}