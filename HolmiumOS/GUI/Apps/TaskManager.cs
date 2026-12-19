using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class TaskManager : AppBase
    {
        private TabControl? _tabs;

        private ListBox? _applicationList;
        private Label? _selectedLabel;
        private Button? _closeButton;
        private Button? _refreshButton;

        private Label? _summaryAppsLabel;
        private Label? _summaryWindowsLabel;
        private Label? _summaryVisibleLabel;
        private Label? _summaryMinimizedLabel;
        private ListBox? _windowStateList;

        public TaskManager() : base("Görev Yöneticisi")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Görev Yöneticisi";
            BuildInterface();
            RefreshTaskList();
            Init.MarkSceneDirty();
        }

        private void BuildInterface()
        {
            if (Window == null)
                return;

            Label headerLabel = new Label("Gorev Yoneticisi", 16, 12);
            Label descLabel = new Label("Acik uygulamalar ve pencere durumlari", 16, 36);

            _tabs = new TabControl(16, 66, 480, 440)
            {
                SelectedIndexChanged = _ =>
                {
                    Init.MarkSceneDirty();
                }
            };

            // Sekme 1: Uygulamalar
            TabPage appsTab = _tabs.AddTab("Uygulamalar", showCloseButton: false);

            _applicationList = new ListBox(14, 14, 452, 265)
            {
                OnSelectedIndexChanged = OnApplicationSelected
            };

            _selectedLabel = new Label("Secili uygulama: Yok", 14, 292);

            _closeButton = new Button("Gorevi Sonlandir", 14, 326, 185, 42)
            {
                ClickAction = CloseSelectedApplication
            };

            _refreshButton = new Button("Yenile", 210, 326, 110, 42)
            {
                ClickAction = RefreshTaskList
            };

            appsTab.AddControl(_applicationList);
            appsTab.AddControl(_selectedLabel);
            appsTab.AddControl(_closeButton);
            appsTab.AddControl(_refreshButton);

            // Sekme 2: Sistem
            TabPage systemTab = _tabs.AddTab("Sistem", showCloseButton: false);

            _summaryAppsLabel = new Label("Calisan uygulama: 0", 14, 16);
            _summaryWindowsLabel = new Label("Toplam pencere: 0", 230, 16);
            _summaryVisibleLabel = new Label("Acik pencere: 0", 14, 44);
            _summaryMinimizedLabel = new Label("Simge durumunda: 0", 230, 44);

            _windowStateList = new ListBox(14, 78, 452, 225);

            Button sysRefreshButton = new Button("Durumu Yenile", 14, 326, 155, 42)
            {
                ClickAction = RefreshTaskList
            };

            systemTab.AddControl(_summaryAppsLabel);
            systemTab.AddControl(_summaryWindowsLabel);
            systemTab.AddControl(_summaryVisibleLabel);
            systemTab.AddControl(_summaryMinimizedLabel);
            systemTab.AddControl(_windowStateList);
            systemTab.AddControl(sysRefreshButton);

            _tabs.SyncTabVisibility();

            Window.AddControl(headerLabel);
            Window.AddControl(descLabel);
            Window.AddControl(_tabs);

            Window.UpdateSize();
        }

        private void RefreshTaskList()
        {
            if (_applicationList == null || Window == null)
                return;

            string? previousSelection = _applicationList.GetSelectedItem();
            _applicationList.Clear();

            int appCount = 0;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                AppBase? app = AppManager.apps[i];
                if (app == null || app.Window == null)
                    continue;

                string state = app.Window.Active ? "Aktif" : (app.Window.IsMinimized ? "Simge" : "Arka plan");
                _applicationList.AddItem($"{app.Name}  |  {state}");
                appCount++;
            }

            if (_selectedLabel != null)
                _selectedLabel.Text = "Secili uygulama: Yok";

            if (!string.IsNullOrEmpty(previousSelection))
            {
                for (int i = 0; i < _applicationList.Items.Count; i++)
                {
                    if (_applicationList.Items[i] == previousSelection)
                    {
                        _applicationList.SelectIndex(i);
                        break;
                    }
                }
            }

            RefreshSystemSummary(appCount);
            Init.MarkSceneDirty();
        }

        private void RefreshSystemSummary(int appCount)
        {
            List<Window> windows = WindowManager.GetWindows();
            int totalWindows = windows.Count;
            int minimizedWindows = 0;
            int visibleWindows = 0;

            _windowStateList?.Clear();

            for (int i = 0; i < windows.Count; i++)
            {
                Window? w = windows[i];
                if (w == null)
                    continue;

                if (w.IsMinimized)
                    minimizedWindows++;
                else
                    visibleWindows++;

                string winState = w.IsMinimized
                    ? "Simge durumunda"
                    : (w.Active ? "Odakta" : "Acik");

                _windowStateList?.AddItem($"{w.Title}  |  {winState}  ({w.Width}x{w.Height})");
            }

            if (_summaryAppsLabel != null)
                _summaryAppsLabel.Text = "Calisan uygulama: " + appCount;

            if (_summaryWindowsLabel != null)
                _summaryWindowsLabel.Text = "Toplam pencere: " + totalWindows;

            if (_summaryVisibleLabel != null)
                _summaryVisibleLabel.Text = "Acik pencere: " + visibleWindows;

            if (_summaryMinimizedLabel != null)
                _summaryMinimizedLabel.Text = "Simge durumunda: " + minimizedWindows;
        }

        private void OnApplicationSelected(int index, string name)
        {
            if (_selectedLabel != null)
                _selectedLabel.Text = "Secili uygulama: " + name;
            Init.MarkSceneDirty();
        }

        private void CloseSelectedApplication()
        {
            if (_applicationList == null)
                return;

            int index = _applicationList.SelectedIndex;

            if (index < 0 || index >= _applicationList.Items.Count)
            {
                SendNotification("Gorev Yoneticisi", "Once bir uygulama secin.", NotificationType.Warning);
                return;
            }

            AppBase? targetApp = GetApplicationByListIndex(index);
            if (targetApp == null)
                return;

            if (targetApp == this)
            {
                AppManager.Close(this);
                return;
            }

            string appName = targetApp.Name;
            AppManager.Close(targetApp);

            SendNotification("Gorev Yoneticisi", appName + " kapatildi.", NotificationType.Info);
            RefreshTaskList();
        }

        private AppBase? GetApplicationByListIndex(int listIndex)
        {
            int currentIndex = 0;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                AppBase? app = AppManager.apps[i];
                if (app == null || app.Window == null)
                    continue;

                if (currentIndex == listIndex)
                    return app;

                currentIndex++;
            }

            return null;
        }

        public override void Close()
        {
        }
    }
}
