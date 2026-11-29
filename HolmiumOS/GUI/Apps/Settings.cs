using System.Drawing;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Settings : AppBase
    {
        private const int TabX = 12;
        private const int TabY = 12;
        private const int TabWidth = 460;
        private const int TabHeight = 380;

        private TabControl? _tabs;
        private Label? _statusLabel;

        public Settings() : base("Ayarlar")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Ayarlar";

            _tabs = new TabControl(TabX, TabY, TabWidth, TabHeight);
            _tabs.SelectedIndexChanged = _ => Init.MarkSceneDirty();

            BuildWallpaperTab(_tabs.AddTab("Duvar Kagidi", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();

            Window.AddControl(_tabs);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildWallpaperTab(TabPage page)
        {
            page.AddControl(new Label("Low-Poly Duvar Kagitlari:", 14, 14));

            int y = 44;
            AddWallpaperButton(page, "Varsayilan", "/cdrom/Resources/Wallpaper.png", 14, y);
            AddWallpaperButton(page, "Cosmos Low-Poly", "/cdrom/Resources/WallpaperCosmos.png", 230, y);

            y += 42;
            AddWallpaperButton(page, "Holmium Low-Poly", "/cdrom/Resources/WallpaperHolmium.png", 14, y);
            AddWallpaperButton(page, "Gunbatimi Low-Poly", "/cdrom/Resources/WallpaperSunset.png", 230, y);

            y += 54;
            page.AddControl(new Label("Duz Renk Temalar:", 14, y));

            y += 30;
            AddColorButton(page, "Koyu Gri", Color.FromArgb(20, 20, 24), 14, y);
            AddColorButton(page, "Gece Mavisi", Color.FromArgb(18, 28, 48), 160, y);
            AddColorButton(page, "Zumrut", Color.FromArgb(16, 44, 42), 306, y);

            y += 56;
            _statusLabel = new Label("Aktif: " + Init.CurrentWallpaperPath, 14, y);
            page.AddControl(_statusLabel);
        }

        private void AddWallpaperButton(TabPage page, string title, string path, int x, int y)
        {
            var btn = new Button(title, x, y, 204, 34);
            btn.ClickAction = () =>
            {
                if (Init.SetWallpaper(path))
                {
                    if (_statusLabel != null)
                        _statusLabel.Text = "Aktif: " + title;
                    NotificationManager.Add("Ayarlar", title + " duvar kagidi uygulandi.", NotificationType.Success, 3);
                }
                else
                {
                    NotificationManager.Add("Hata", "Duvar kagidi yuklenemedi: " + path, NotificationType.Error, 4);
                }
            };
            page.AddControl(btn);
        }

        private void AddColorButton(TabPage page, string title, Color color, int x, int y)
        {
            var btn = new Button(title, x, y, 136, 34);
            btn.ClickAction = () =>
            {
                Init.SetDesktopBackground(color);
                if (_statusLabel != null)
                    _statusLabel.Text = "Aktif: " + title + " (Duz Renk)";
                NotificationManager.Add("Ayarlar", title + " arka plan uygulandi.", NotificationType.Info, 3);
            };
            page.AddControl(btn);
        }
    }
}
