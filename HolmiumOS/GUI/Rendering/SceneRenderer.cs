using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Rendering
{
    public static class SceneRenderer
    {

        public static void Render(Canvas canvas, bool isLoggedIn, bool forceBaseScene)
        {
            RenderWithoutCursor(canvas, isLoggedIn);
            CursorManager.Draw(canvas);
        }

        public static void RenderWithoutCursor(Canvas canvas, bool isLoggedIn)
        {
            if (canvas == null) return;

            if (LoginScreen.IsActive)
            {
                if (LoginScreen.NeedsSceneUnderneath) DrawDesktopScene(canvas, isLoggedIn);
                LoginScreen.Draw(canvas);
                return;
            }

            if (UserManager.IsLocked)
            {
                if (LockScreen.NeedsSceneUnderneath) DrawDesktopScene(canvas, isLoggedIn);
                LockScreen.Draw(canvas);
                return;
            }

            DrawDesktopScene(canvas, isLoggedIn);
            NotificationManager.Draw(canvas);
            ToolTip.DrawOverlay(canvas);
            WindowManager.DrawContextMenuOverlay(canvas);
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