using System;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI
{
    public abstract class AppBase
    {
        public string Name { get; set; }
        public Window Window { get; set; }
        public BitmapIcon Icon { get; }

        public AppBase(string name)
        {
            this.Name = name;
            Icon = AppIconLibrary.GetAppIcon(GetType().Name);
        }

        public void Open(int? defaultX = null, int? defaultY = null)
        {
            this.Window = new Window(this, this.Name, defaultX ?? 0, defaultY ?? 0);

            WindowManager.Add(this.Window);
            Load();

            if (Init.canvas != null)
            {
                if (defaultX == null)
                    this.Window.X = Math.Max(0, ((int)Init.canvas.Width - this.Window.Width) / 2);

                if (defaultY == null)
                    this.Window.Y = Math.Max(0, ((int)Init.canvas.Height - this.Window.Height) / 2);
            }
        }

        public abstract void Load();

        public virtual void Update()
        { }

        public virtual void Close()
        { }

        public virtual bool OnKeyDown(KeyEvent keyEvent)
        {
            return false;
        }

        public void SendNotification(string title, string message, NotificationType type = NotificationType.Info, int durationSeconds = 5)
        {
            NotificationManager.Add(title, message, type, durationSeconds);
        }
    }
}