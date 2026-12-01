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

        public void Open(int defaultX = 100, int defaultY = 100)
        {
            this.Window = new Window(this, this.Name, defaultX, defaultY);

            WindowManager.Add(this.Window);
            Load();
        }

        public abstract void Load();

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