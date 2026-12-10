using System.Drawing;
using System.IO;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Settings : AppBase
    {
        private const int TabX = 12;
        private const int TabY = 12;
        private const int TabWidth = 468;
        private const int TabHeight = 424;

        private TabControl? _tabs;
        private Label? _statusLabel;

        private readonly (string Title, string Path)[] _wallpapers =
        {
            ("Varsayilan", Init.ResourcePath("Resources/Wallpaper.png")),
            ("Cosmos", Init.ResourcePath("Resources/WallpaperCosmos.png")),
            ("Holmium", Init.ResourcePath("Resources/WallpaperHolmium.png")),
            ("Gunbatimi", Init.ResourcePath("Resources/WallpaperSunset.png"))
        };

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
            page.AddControl(new Label("Duvar Kagitlari:", 14, 12));

            int cardW = 206;
            int picH = 82;
            int btnH = 28;
            int colGap = 16;
            int rowGap = 14;
            int startX = 14;
            int startY = 34;

            for (int i = 0; i < _wallpapers.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;

                int x = startX + col * (cardW + colGap);
                int y = startY + row * (picH + btnH + 6 + rowGap);

                string title = _wallpapers[i].Title;
                string path = _wallpapers[i].Path;

                var pic = new PictureBox(x, y, cardW, picH);
                pic.SizeMode = PictureBoxSizeMode.Zoom;
                pic.LoadFromFile(path);
                page.AddControl(pic);

                var applyBtn = new Button($"{title} Uygula", x, y + picH + 4, cardW, btnH);
                applyBtn.ClickAction = () =>
                {
                    if (Init.SetWallpaper(path))
                    {
                        SetStatusFileName(path);
                        Init.MarkSceneDirty();
                        NotificationManager.Add("Ayarlar", Path.GetFileName(path) + " uygulandi.", NotificationType.Success, 3);
                    }
                    else
                    {
                        NotificationManager.Add("Hata", "Yuklenemedi: " + Path.GetFileName(path), NotificationType.Error, 4);
                    }
                };
                page.AddControl(applyBtn);
            }

            int colorSectionY = startY + 2 * (picH + btnH + 6 + rowGap) + 2;
            page.AddControl(new Label("Duz Renk Temalar:", 14, colorSectionY));

            int colorBtnY = colorSectionY + 24;
            AddColorButton(page, "Koyu Gri", Color.FromArgb(20, 20, 24), 14, colorBtnY);
            AddColorButton(page, "Gece Mavisi", Color.FromArgb(18, 28, 48), 162, colorBtnY);
            AddColorButton(page, "Zumrut", Color.FromArgb(16, 44, 42), 310, colorBtnY);

            _statusLabel = new Label("", 14, colorBtnY + 42);
            SetStatusFileName(Init.CurrentWallpaperPath);
            page.AddControl(_statusLabel);
        }

        private void AddColorButton(TabPage page, string title, Color color, int x, int y)
        {
            var btn = new Button(title, x, y, 138, 30);
            btn.ClickAction = () =>
            {
                Init.SetDesktopBackground(color);
                if (_statusLabel != null)
                    _statusLabel.Text = "Aktif: " + title;
                Init.MarkSceneDirty();
                NotificationManager.Add("Ayarlar", title + " arka plan uygulandi.", NotificationType.Info, 3);
            };
            page.AddControl(btn);
        }

        private void SetStatusFileName(string path)
        {
            if (_statusLabel == null)
                return;

            string fileName = string.IsNullOrEmpty(path) ? "Yok" : Path.GetFileName(path);
            _statusLabel.Text = "Aktif: " + fileName;
        }
    }
}