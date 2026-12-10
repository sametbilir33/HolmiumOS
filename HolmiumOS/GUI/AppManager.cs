using System.Collections.Generic;

namespace HolmiumOS.GUI
{
    public static class AppManager
    {
        public static List<AppBase> apps = new List<AppBase>();

        public static void Run<T>(int? x = null, int? y = null) where T : AppBase, new()
        {
            int instanceCount = 0;
            for (int i = 0; i < apps.Count; i++)
            {
                if (apps[i] != null && apps[i] is T)
                {
                    instanceCount++;
                }
            }

            int? spawnX = x.HasValue ? x.Value + (instanceCount * 30) : null;
            int? spawnY = y.HasValue ? y.Value + (instanceCount * 30) : null;

            T app = new T();
            apps.Add(app);

            app.Open(spawnX, spawnY);
        }

        public static void Run(AppBase app, int? x = null, int? y = null)
        {
            if (app == null) return;

            int? spawnX = x.HasValue ? x.Value + (apps.Count * 20) : null;
            int? spawnY = y.HasValue ? y.Value + (apps.Count * 20) : null;

            apps.Add(app);
            app.Open(spawnX, spawnY);
        }

        public static void UpdateApps()
        {
            for (int i = 0; i < apps.Count; i++)
            {
                apps[i]?.Update();
            }
        }

        public static void Close(AppBase app)
        {
            if (app == null) return;

            if (apps.Contains(app))
            {
                apps.Remove(app);
            }

            for (int i = 0; i < WindowManager.GetWindows().Count; i++)
            {
                var win = WindowManager.GetWindows()[i];
                if (win != null && win.App == app)
                {
                    WindowManager.GetWindows().RemoveAt(i);
                    if (WindowManager.activeWindow == win)
                    {
                        WindowManager.activeWindow = null;
                    }
                    break;
                }
            }

            app.Close();
        }
    }
}