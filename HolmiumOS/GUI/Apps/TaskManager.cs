using System.Drawing;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.FileSystem;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Storage;

namespace HolmiumOS.GUI.Apps
{
    public class TaskManager : AppBase
    {
        private TabControl? _tabs;

        private ListBox? _applicationList;
        private Label? _selectedLabel;
        private ListBox? _windowStateList;
        private Label? _summaryAppsLabel;
        private Label? _summaryWindowsLabel;
        private Label? _summaryVisibleLabel;
        private Label? _summaryMinimizedLabel;

        private Label? _ramLabel;
        private Label? _gcLabel;
        private ProgressBar? _ramProgress;
        private LineGraph? _ramGraph;

        private Label? _storageSummaryLabel;
        private Label? _storageUsageLabel;
        private ProgressBar? _storageProgress;
        private ListBox? _storageList;

        private readonly List<AppBase> _listedApps = new List<AppBase>();
        private readonly List<AppSnapshot> _appSnapshot = new List<AppSnapshot>();
        private readonly List<WindowSnapshot> _windowSnapshot = new List<WindowSnapshot>();
        private readonly List<string> _storageLines = new List<string>();

        private AppBase? _selectedApp;
        private long _nextMetricsUpdate;
        private long _nextStorageUpdate;
        private ulong _lastUsedRam = ulong.MaxValue;
        private string _lastGcText = string.Empty;
        private string _lastStorageSummary = string.Empty;
        private string _lastStorageUsage = string.Empty;
        private int _lastRamPercent = -1;
        private int _lastStoragePercent = -1;

        private readonly struct AppSnapshot
        {
            private readonly AppBase _app;
            private readonly Window _window;
            private readonly string _name;
            private readonly string _title;
            private readonly bool _active;
            private readonly bool _minimized;

            public AppSnapshot(AppBase app)
            {
                _app = app;
                _window = app.Window;
                _name = app.Name;
                _title = app.Window.Title;
                _active = app.Window.Active;
                _minimized = app.Window.IsMinimized;
            }

            public bool Matches(AppBase app)
            {
                return ReferenceEquals(_app, app) &&
                       ReferenceEquals(_window, app.Window) &&
                       _name == app.Name &&
                       _title == app.Window.Title &&
                       _active == app.Window.Active &&
                       _minimized == app.Window.IsMinimized;
            }
        }

        private readonly struct WindowSnapshot
        {
            private readonly Window _window;
            private readonly string _title;
            private readonly int _width;
            private readonly int _height;
            private readonly bool _active;
            private readonly bool _minimized;

            public WindowSnapshot(Window window)
            {
                _window = window;
                _title = window.Title;
                _width = window.Width;
                _height = window.Height;
                _active = window.Active;
                _minimized = window.IsMinimized;
            }

            public bool Matches(Window window)
            {
                return ReferenceEquals(_window, window) &&
                       _title == window.Title &&
                       _width == window.Width &&
                       _height == window.Height &&
                       _active == window.Active &&
                       _minimized == window.IsMinimized;
            }
        }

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
            RefreshPerformance();
            RefreshStorage(true);
            _nextMetricsUpdate = DateTime.Now.Ticks + TimeSpan.TicksPerSecond;
            _nextStorageUpdate = DateTime.Now.Ticks + TimeSpan.TicksPerSecond * 3;
            Init.MarkSceneDirty();
        }

        private void BuildInterface()
        {
            if (Window == null)
                return;

            Label headerLabel = new Label("Görev Yöneticisi", 16, 12);
            Label descLabel = new Label("Uygulamalar, sistem kaynakları ve depolama", 16, 36);

            _tabs = new TabControl(16, 66, 680, 520)
            {
                SelectedIndexChanged = _ => Init.MarkSceneDirty()
            };

            BuildApplicationsTab();
            BuildPerformanceTab();
            BuildStorageTab();

            _tabs.SyncTabVisibility();

            Window.AddControl(headerLabel);
            Window.AddControl(descLabel);
            Window.AddControl(_tabs);
            Window.UpdateSize();
        }

        private void BuildApplicationsTab()
        {
            if (_tabs == null)
                return;

            TabPage tab = _tabs.AddTab("Uygulamalar", showCloseButton: false);

            _applicationList = new ListBox(14, 14, 640, 360)
            {
                OnSelectedIndexChanged = OnApplicationSelected
            };

            _selectedLabel = new Label("Seçili uygulama: Yok", 14, 388);

            Button closeButton = new Button("Görevi Sonlandır", 14, 426, 185, 42)
            {
                ClickAction = CloseSelectedApplication
            };

            Button refreshButton = new Button("Yenile", 212, 426, 110, 42)
            {
                ClickAction = RefreshTaskList
            };

            tab.AddControl(_applicationList);
            tab.AddControl(_selectedLabel);
            tab.AddControl(closeButton);
            tab.AddControl(refreshButton);
        }

        private void BuildPerformanceTab()
        {
            if (_tabs == null)
                return;

            TabPage tab = _tabs.AddTab("Performans", showCloseButton: false);

            Label ramTitle = new Label("Fiziksel RAM kullanımı", 14, 14);
            _ramLabel = new Label("RAM bilgisi bekleniyor...", 14, 42);
            _ramProgress = new ProgressBar(14, 72, 640, 24);
            Label graphTitle = new Label("RAM kullanım geçmişi", 14, 116);
            _ramGraph = new LineGraph(14, 148, 640, 260);
            _gcLabel = new Label("GC bilgisi bekleniyor...", 14, 428);

            tab.AddControl(ramTitle);
            tab.AddControl(_ramLabel);
            tab.AddControl(_ramProgress);
            tab.AddControl(graphTitle);
            tab.AddControl(_ramGraph);
            tab.AddControl(_gcLabel);
        }

        private void BuildStorageTab()
        {
            if (_tabs == null)
                return;

            TabPage tab = _tabs.AddTab("Depolama", showCloseButton: false);

            _storageSummaryLabel = new Label("Depolama bilgisi bekleniyor...", 14, 14);
            _storageUsageLabel = new Label("/mnt bilgisi bekleniyor...", 14, 44);
            _storageProgress = new ProgressBar(14, 74, 640, 24);
            _storageList = new ListBox(14, 116, 640, 320);

            Button refreshButton = new Button("Depolamayı Tara", 14, 426, 155, 42)
            {
                ClickAction = RefreshStorageNow
            };

            tab.AddControl(_storageSummaryLabel);
            tab.AddControl(_storageUsageLabel);
            tab.AddControl(_storageProgress);
            tab.AddControl(_storageList);
            tab.AddControl(refreshButton);
        }

        public override void Update()
        {
            if (Window == null)
                return;

            if (HasTaskChanges())
                RefreshTaskList();

            long now = DateTime.Now.Ticks;

            if (now < _nextMetricsUpdate)
                return;

            _nextMetricsUpdate = now + TimeSpan.TicksPerSecond;

            bool performanceChanged = RefreshPerformance();

            if (now >= _nextStorageUpdate)
            {
                _nextStorageUpdate = now + TimeSpan.TicksPerSecond * 3;
                bool storageChanged = RefreshStorage(false);

                if (storageChanged && _tabs?.SelectedIndex == 2)
                    Init.MarkSceneDirty();
            }

            if (performanceChanged && _tabs?.SelectedIndex == 1)
                Init.MarkSceneDirty();
        }

        private bool HasTaskChanges()
        {
            int appIndex = 0;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                AppBase? app = AppManager.apps[i];

                if (app == null || app.Window == null)
                    continue;

                if (appIndex >= _appSnapshot.Count || !_appSnapshot[appIndex].Matches(app))
                    return true;

                appIndex++;
            }

            if (appIndex != _appSnapshot.Count)
                return true;

            List<Window> windows = WindowManager.GetWindows();

            if (windows.Count != _windowSnapshot.Count)
                return true;

            for (int i = 0; i < windows.Count; i++)
            {
                if (windows[i] == null || !_windowSnapshot[i].Matches(windows[i]))
                    return true;
            }

            return false;
        }

        private void RefreshTaskList()
        {
            if (_applicationList == null || Window == null)
                return;

            AppBase? previousSelection = _selectedApp;

            _applicationList.Clear();
            _listedApps.Clear();
            _appSnapshot.Clear();

            int appCount = 0;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                AppBase? app = AppManager.apps[i];

                if (app == null || app.Window == null)
                    continue;

                string state = app.Window.Active ? "Aktif" : (app.Window.IsMinimized ? "Simge durumunda" : "Arka plan");

                _applicationList.AddItem(app.Name + "  |  " + state);
                _listedApps.Add(app);
                _appSnapshot.Add(new AppSnapshot(app));
                appCount++;
            }

            _selectedApp = null;

            if (previousSelection != null)
            {
                for (int i = 0; i < _listedApps.Count; i++)
                {
                    if (ReferenceEquals(_listedApps[i], previousSelection))
                    {
                        _applicationList.SelectIndex(i);
                        break;
                    }
                }
            }

            if (_selectedLabel != null && _selectedApp == null)
                _selectedLabel.Text = "Seçili uygulama: Yok";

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
            _windowSnapshot.Clear();

            for (int i = 0; i < windows.Count; i++)
            {
                Window? window = windows[i];

                if (window == null)
                    continue;

                _windowSnapshot.Add(new WindowSnapshot(window));

                if (window.IsMinimized)
                    minimizedWindows++;
                else
                    visibleWindows++;

                string state = window.IsMinimized ? "Simge durumunda" : (window.Active ? "Odakta" : "Açık");

                _windowStateList?.AddItem(window.Title + "  |  " + state + "  (" + window.Width + "x" + window.Height + ")");
            }

            if (_summaryAppsLabel != null)
                _summaryAppsLabel.Text = "Çalışan uygulama: " + appCount;

            if (_summaryWindowsLabel != null)
                _summaryWindowsLabel.Text = "Toplam pencere: " + totalWindows;

            if (_summaryVisibleLabel != null)
                _summaryVisibleLabel.Text = "Açık pencere: " + visibleWindows;

            if (_summaryMinimizedLabel != null)
                _summaryMinimizedLabel.Text = "Simge durumunda: " + minimizedWindows;
        }

        private void OnApplicationSelected(int index, string name)
        {
            if (index < 0 || index >= _listedApps.Count)
                return;

            _selectedApp = _listedApps[index];

            if (_selectedLabel != null)
                _selectedLabel.Text = "Seçili uygulama: " + name;

            Init.MarkSceneDirty();
        }

        private void CloseSelectedApplication()
        {
            if (_selectedApp == null)
            {
                SendNotification("Görev Yöneticisi", "Önce bir uygulama seçin.", NotificationType.Warning);
                return;
            }

            AppBase targetApp = _selectedApp;

            if (targetApp == this)
            {
                AppManager.Close(this);
                return;
            }

            string appName = targetApp.Name;
            AppManager.Close(targetApp);
            _selectedApp = null;

            SendNotification("Görev Yöneticisi", appName + " kapatıldı.", NotificationType.Info);
            RefreshTaskList();
        }

        private bool RefreshPerformance()
        {
            if (_ramLabel == null || _ramProgress == null)
                return false;

            ulong totalRam = MemoryDiagnostics.RamSizeBytes;
            ulong pageSize = MemoryDiagnostics.PageSizeBytes;
            ulong freePages = MemoryDiagnostics.FreePages;
            ulong freeRam = freePages * pageSize;

            if (totalRam == 0)
                return false;

            if (freeRam > totalRam)
                freeRam = totalRam;

            ulong usedRam = totalRam - freeRam;
            int ramPercent = ToPercent(usedRam, totalRam);
            bool changed = false;

            if (_lastUsedRam != usedRam || _lastRamPercent != ramPercent)
            {
                _lastUsedRam = usedRam;
                _lastRamPercent = ramPercent;
                _ramLabel.Text = "Kullanılan: " + FormatBytes(usedRam) + " / " + FormatBytes(totalRam) + "    Boş: " + FormatBytes(freeRam) + "    %" + ramPercent;
                _ramProgress.Value = ramPercent;
                changed = true;
            }

            ulong managedHeap = (ulong)Math.Max(0, GC.GetTotalMemory(false));
            string gcText = "Yönetilen heap: " + FormatBytes(managedHeap) +
                            "    GC koleksiyonu: " + MemoryDiagnostics.TotalCollections +
                            "    Serbest bırakılan nesne: " + MemoryDiagnostics.TotalObjectsFreed;

            if (_lastGcText != gcText)
            {
                _lastGcText = gcText;
                if (_gcLabel != null)
                    _gcLabel.Text = gcText;
                changed = true;
            }

            if (_ramGraph != null && _ramGraph.AddSample(ramPercent))
                changed = true;

            return changed;
        }

        private bool RefreshStorage(bool force)
        {
            if (_storageSummaryLabel == null || _storageUsageLabel == null || _storageProgress == null || _storageList == null)
                return false;

            bool changed = false;
            ulong totalDiskBytes = 0;

            IReadOnlyList<HolmiumOS.Storage.Models.DiskInfo> disks = StorageManager.Disks;

            for (int i = 0; i < disks.Count; i++)
                totalDiskBytes += disks[i].SizeBytes;

            string summary = "Aygıt: " + disks.Count +
                             "    Toplam fiziksel kapasite: " + FormatBytes(totalDiskBytes) +
                             "    Bölüm: " + StorageManager.Partitions.Count +
                             "    Bağlı dosya sistemi: " + StorageManager.MountedFileSystems.Count;

            if (_lastStorageSummary != summary)
            {
                _lastStorageSummary = summary;
                _storageSummaryLabel.Text = summary;
                changed = true;
            }

            int storagePercent = 0;
            string usageText;

            if (VfsManager.TryStatFs("/mnt", out VfsStatFs stats) && stats.BlockSize > 0)
            {
                ulong totalBytes = stats.Blocks * stats.BlockSize;
                ulong freeBytes = stats.AvailableBlocks * stats.BlockSize;
                if (freeBytes > totalBytes)
                    freeBytes = totalBytes;

                ulong usedBytes = totalBytes - freeBytes;
                storagePercent = ToPercent(usedBytes, totalBytes);
                usageText = "/mnt kullanılan: " + FormatBytes(usedBytes) +
                            " / " + FormatBytes(totalBytes) +
                            "    Boş: " + FormatBytes(freeBytes) +
                            "    %" + storagePercent;
            }
            else
            {
                usageText = "/mnt dosya sistemi kullanım bilgisi alınamadı.";
            }

            if (_lastStorageUsage != usageText)
            {
                _lastStorageUsage = usageText;
                _storageUsageLabel.Text = usageText;
                changed = true;
            }

            if (_lastStoragePercent != storagePercent)
            {
                _lastStoragePercent = storagePercent;
                _storageProgress.Value = storagePercent;
                changed = true;
            }

            List<string> currentLines = new List<string>();

            for (int i = 0; i < disks.Count; i++)
            {
                HolmiumOS.Storage.Models.DiskInfo disk = disks[i];
                string flags = disk.IsReadOnly ? "Salt okunur" : "Yazılabilir";
                if (disk.IsRemovable)
                    flags += ", Çıkarılabilir";

                currentLines.Add("Disk: " + disk.Name + "  |  " + FormatBytes(disk.SizeBytes) + "  |  " + flags);
            }

            for (int i = 0; i < StorageManager.MountedFileSystems.Count; i++)
            {
                HolmiumOS.Storage.Models.MountedFileSystem mount = StorageManager.MountedFileSystems[i];

                if (VfsManager.TryStatFs(mount.MountPoint, out VfsStatFs mountStats) && mountStats.BlockSize > 0)
                {
                    ulong mountTotal = mountStats.Blocks * mountStats.BlockSize;
                    ulong mountFree = mountStats.AvailableBlocks * mountStats.BlockSize;
                    if (mountFree > mountTotal)
                        mountFree = mountTotal;

                    currentLines.Add("Mount: " + mount.MountPoint +
                                     "  |  " + mount.FileSystem +
                                     "  |  " + FormatBytes(mountTotal - mountFree) +
                                     " / " + FormatBytes(mountTotal));
                }
                else
                {
                    currentLines.Add("Mount: " + mount.MountPoint + "  |  " + mount.FileSystem + "  |  Kullanım bilgisi yok");
                }
            }

            bool linesChanged = force || currentLines.Count != _storageLines.Count;

            if (!linesChanged)
            {
                for (int i = 0; i < currentLines.Count; i++)
                {
                    if (currentLines[i] != _storageLines[i])
                    {
                        linesChanged = true;
                        break;
                    }
                }
            }

            if (linesChanged)
            {
                _storageLines.Clear();
                _storageLines.AddRange(currentLines);
                _storageList.Clear();
                _storageList.AddItems(_storageLines);
                changed = true;
            }

            return changed;
        }

        private void RefreshStorageNow()
        {
            if (RefreshStorage(true))
                Init.MarkSceneDirty();

            _nextStorageUpdate = DateTime.Now.Ticks + TimeSpan.TicksPerSecond * 3;
        }

        private static int ToPercent(ulong value, ulong total)
        {
            if (total == 0)
                return 0;

            return Math.Clamp((int)((double)value * 100.0 / total), 0, 100);
        }

        private static string FormatBytes(ulong bytes)
        {
            const double KB = 1024.0;
            const double MB = 1024.0 * 1024.0;
            const double GB = 1024.0 * 1024.0 * 1024.0;

            if (bytes >= GB)
                return (bytes / GB).ToString("0.00") + " GB";

            if (bytes >= MB)
                return (bytes / MB).ToString("0.00") + " MB";

            if (bytes >= KB)
                return (bytes / KB).ToString("0.00") + " KB";

            return bytes + " B";
        }

        public override void Close()
        {
        }
    }
}