using System;
using System.IO;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class ImageViewer : AppBase
    {
        private readonly string? _initialPath;
        private string? _currentPath;
        private bool _promptedOnLoad;

        private PictureBox? _pictureBox;
        private Label? _fileLabel;
        private Label? _modeLabel;
        private Label? _statusLabel;

        private static readonly PictureBoxSizeMode[] _modes =
        {
            PictureBoxSizeMode.Zoom,
            PictureBoxSizeMode.Stretch,
            PictureBoxSizeMode.Center,
            PictureBoxSizeMode.Normal
        };

        private int _modeIndex;

        public ImageViewer() : base("Goruntu Goruntuleyici")
        {
        }

        public ImageViewer(string? imagePath) : base("Goruntu Goruntuleyici")
        {
            _initialPath = string.IsNullOrWhiteSpace(imagePath) ? null : imagePath.Trim();
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Goruntu Goruntuleyici";

            BuildContextMenu();

            // Ust toolbar
            var openBtn = new Button("Resim Ac", 12, 10, 100, 30);
            openBtn.ClickAction = PromptForPath;
            Window.AddControl(openBtn);

            var modeBtn = new Button("Mod Degistir", 120, 10, 118, 30);
            modeBtn.ClickAction = CycleSizeMode;
            Window.AddControl(modeBtn);

            var wallBtn = new Button("Duvar Kagidi Yap", 246, 10, 136, 30);
            wallBtn.ClickAction = ApplyCurrentAsWallpaper;
            Window.AddControl(wallBtn);

            // Dosya adi ve aktif mod bilgisi
            _fileLabel = new Label("Dosya: Secilmedi", 14, 48);
            Window.AddControl(_fileLabel);

            _modeLabel = new Label("Mod: Zoom", 346, 48);
            Window.AddControl(_modeLabel);

            // Ana gorsel alani
            _pictureBox = new PictureBox(12, 72, 468, 286);
            _pictureBox.SizeMode = _modes[_modeIndex];
            Window.AddControl(_pictureBox);

            // Alt durum satiri
            _statusLabel = new Label("Bir resim secin.", 14, 366);
            Window.AddControl(_statusLabel);

            if (!string.IsNullOrEmpty(_initialPath))
            {
                OpenPath(_initialPath);
            }
            else if (!_promptedOnLoad)
            {
                _promptedOnLoad = true;
                PromptForPath();
            }

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildContextMenu()
        {
            if (Window == null)
                return;

            var menu = new ContextMenu();
            menu.AddItem("Resim Sec...", PromptForPath);
            menu.AddItem("Olcekleme Modunu Degistir", CycleSizeMode);
            menu.AddSeparator();
            menu.AddItem("Duvar Kagidi Yap", ApplyCurrentAsWallpaper);

            Window.SetContextMenu(menu);
        }

        private void PromptForPath()
        {
            var box = new MessageBox(
                title: "Resim Sec",
                message: "Bir resim secin (PNG dosya yolunu girin):",
                showInput: true,
                defaultInput: _currentPath ?? "/cdrom/Resources/Wallpaper.png",
                onConfirm: input =>
                {
                    string path = (input ?? "").Trim();
                    if (string.IsNullOrEmpty(path))
                    {
                        if (_statusLabel != null)
                            _statusLabel.Text = "Bir resim secin.";
                        Init.MarkSceneDirty();
                        return;
                    }

                    OpenPath(path);
                },
                onCancel: () =>
                {
                    if (string.IsNullOrEmpty(_currentPath) && _statusLabel != null)
                        _statusLabel.Text = "Bir resim secin.";
                    Init.MarkSceneDirty();
                },
                confirmBtnText: "Ac",
                cancelBtnText: "Iptal"
            );

            AppManager.Run(box);
        }

        public void OpenPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || _pictureBox == null)
                return;

            string trimmed = path.Trim();
            _currentPath = trimmed;
            string fileName = Path.GetFileName(trimmed);

            if (_pictureBox.LoadFromFile(trimmed))
            {
                if (_fileLabel != null)
                    _fileLabel.Text = $"Dosya: {fileName}";
                if (_statusLabel != null)
                    _statusLabel.Text = $"Yuklendi: {fileName}";
            }
            else
            {
                _pictureBox.Image = null;
                _pictureBox.Invalidate();
                if (_fileLabel != null)
                    _fileLabel.Text = $"Dosya: {fileName}";
                if (_statusLabel != null)
                    _statusLabel.Text = $"Dosya bulunamadi: {fileName}";
            }

            Init.MarkSceneDirty();
        }

        private void CycleSizeMode()
        {
            if (_pictureBox == null)
                return;

            _modeIndex = (_modeIndex + 1) % _modes.Length;
            PictureBoxSizeMode mode = _modes[_modeIndex];
            _pictureBox.SizeMode = mode;
            _pictureBox.Invalidate();

            if (_modeLabel != null)
                _modeLabel.Text = $"Mod: {mode}";
            if (_statusLabel != null)
                _statusLabel.Text = $"Olcekleme: {mode}";

            Init.MarkSceneDirty();
        }

        private void ApplyCurrentAsWallpaper()
        {
            if (string.IsNullOrWhiteSpace(_currentPath))
            {
                if (_statusLabel != null)
                    _statusLabel.Text = "Bir resim secin.";
                Init.MarkSceneDirty();
                return;
            }

            string fileName = Path.GetFileName(_currentPath);

            if (Init.SetWallpaper(_currentPath))
            {
                if (_statusLabel != null)
                    _statusLabel.Text = $"Duvar kagidi yapildi: {fileName}";
                NotificationManager.Add("Goruntu Goruntuleyici", $"{fileName} duvar kagidi yapildi.", NotificationType.Success, 3);
            }
            else
            {
                if (_statusLabel != null)
                    _statusLabel.Text = $"Ayarlanamadi: {fileName}";
                NotificationManager.Add("Hata", $"{fileName} yuklenemedi.", NotificationType.Error, 4);
            }

            Init.MarkSceneDirty();
        }
    }
}