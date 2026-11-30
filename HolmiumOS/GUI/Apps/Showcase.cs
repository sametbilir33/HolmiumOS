using System;
using System.Drawing;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Showcase : AppBase
    {
        private Label? _statusLabel;
        private TextBox? _nameInput;
        private RichTextBox? _notesInput;
        private CheckBox? _autoSaveCheck;
        private RadioButton? _modeFastRadio;
        private RadioButton? _modeBalancedRadio;
        private ComboBox? _themeCombo;
        private ListBox? _itemsList;
        private ProgressBar? _progressBar;
        private TabControl? _tabs;

        public Showcase() : base("Kontrol Vitrini")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Kontrol Vitrini";

            BuildMenu();

            // Başlık + durum
            var header = new Label("HolmiumOS Kontrol Vitrini", 16, 10);
            Window.AddControl(header);

            _statusLabel = new Label("Durum: Hazir", 260, 10);
            _statusLabel.ToolTipText = "Son işlemin sonucu burada görünür";
            Window.AddControl(_statusLabel);

            // Sekmeler
            _tabs = new TabControl(12, 38, 456, 310);
            _tabs.SelectedIndexChanged = _ => Init.MarkSceneDirty();

            BuildInputTab(_tabs.AddTab("Girdi", showCloseButton: false));
            BuildDataTab(_tabs.AddTab("Veri", showCloseButton: false));
            BuildVisualTab(_tabs.AddTab("Gorunum", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();
            _tabs.ToolTipText = "Sekmeler arasında geçiş yap";
            Window.AddControl(_tabs);

            // Sekmelerin altı: RadioButton'lar pencereye doğrudan eklenir
            int y = 358;

            _modeFastRadio = new RadioButton(Window, "Hizli", "RenderMode", 20, y);
            _modeFastRadio.Checked = true;
            _modeFastRadio.ToolTipText = "Hızlı çizim modu";
            Window.AddControl(_modeFastRadio);

            _modeBalancedRadio = new RadioButton(Window, "Dengeli", "RenderMode", 130, y);
            _modeBalancedRadio.Checked = false;
            _modeBalancedRadio.ToolTipText = "Hız ve kaliteyi dengeler";
            Window.AddControl(_modeBalancedRadio);

            Window.AddControl(new Separator(16, y + 36, 444));

            var bar = new StatusBar("Tum kontroller Showcase icinde etkin", 16, y + 48, 444);
            bar.ToolTipText = "Durum çubuğu";
            Window.AddControl(bar);

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildMenu()
        {
            if (Window == null) return;

            var menuBar = new MenuBar(0, 0, 480, 28);

            var fileMenu = new MenuItem("Dosya");
            fileMenu.Add(new MenuItem("Bildirim Gonder", () =>
            {
                SendNotification("Kontrol Vitrini", "Menuden gonderildi", NotificationType.Info, 4);
                UpdateStatus("Bildirim gonderildi");
            }));
            fileMenu.Add(MenuItem.Separator());
            fileMenu.Add(new MenuItem("Ilerlemeyi Sifirla", () =>
            {
                if (_progressBar != null) _progressBar.Value = 0;
                UpdateStatus("Ilerleme sifirlandi");
            }));

            var viewMenu = new MenuItem("Gorunum");
            viewMenu.Add(new MenuItem("Girdi Sekmesi", () => SelectTab(0)));
            viewMenu.Add(new MenuItem("Veri Sekmesi", () => SelectTab(1)));
            viewMenu.Add(new MenuItem("Gorunum Sekmesi", () => SelectTab(2)));

            menuBar.AddMenu(fileMenu);
            menuBar.AddMenu(viewMenu);
            Window.SetMenuBar(menuBar);
        }

        private void SelectTab(int index)
        {
            if (_tabs == null) return;
            _tabs.SelectedIndex = index;
            _tabs.SyncTabVisibility();
            Init.MarkSceneDirty();
        }

        // ---------------- Sekme 1: Girdi ----------------
        private void BuildInputTab(TabPage page)
        {
            // TextBox + Button
            _nameInput = new TextBox(12, 12, 300, 34);
            _nameInput.Text = "Holmium";
            _nameInput.ToolTipText = "Listeye eklenecek metni yaz";
            page.AddControl(_nameInput);

            var addBtn = new Button("Ekle", 322, 12, 110, 34);
            addBtn.ToolTipText = "Metni listeye ekle\n(Veri sekmesinde görünür)";
            addBtn.ClickAction = () =>
            {
                string val = (_nameInput?.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(val) && _itemsList != null)
                {
                    _itemsList.AddItem(val);
                    UpdateStatus($"Eklendi: {val}");
                    BumpProgress(10);
                }
            };
            page.AddControl(addBtn);

            // Label + ComboBox
            page.AddControl(new Label("Tema:", 12, 66));

            _themeCombo = new ComboBox(70, 58, 200);
            _themeCombo.Items.Add("Dark Slate");
            _themeCombo.Items.Add("Midnight Blue");
            _themeCombo.Items.Add("High Contrast");
            _themeCombo.SelectedIndex = 0;
            _themeCombo.ToolTipText = "Renk temasını seç";
            _themeCombo.OnSelectedIndexChanged = item => UpdateStatus($"Tema: {item}");
            page.AddControl(_themeCombo);

            // RichTextBox
            _notesInput = new RichTextBox(12, 100, 420, 120);
            _notesInput.Text = "Notlar...\nSatir 2";
            _notesInput.ToolTipText = "Çok satırlı not alanı";
            page.AddControl(_notesInput);

            // CheckBox
            _autoSaveCheck = new CheckBox("Otomatik kaydet", 12, 232);
            _autoSaveCheck.Checked = true;
            _autoSaveCheck.ToolTipText = "Notları değiştikçe otomatik kaydet";
            page.AddControl(_autoSaveCheck);
        }

        // ---------------- Sekme 2: Veri ----------------
        private void BuildDataTab(TabPage page)
        {
            // ListBox
            _itemsList = new ListBox(12, 12, 200, 110);
            _itemsList.AddItem("Cosmos Gen 3 Canvas");
            _itemsList.AddItem("AA Rounded Cache");
            _itemsList.AddItem("Window Manager");
            _itemsList.SelectIndex(0);
            _itemsList.ToolTipText = "Öğeler (Girdi sekmesinden eklenir)";
            _itemsList.OnSelectedIndexChanged += (idx, item) => UpdateStatus($"Secili: {item}");
            page.AddControl(_itemsList);

            // TreeView
            var tree = new TreeView(222, 12, 210, 110);
            tree.AddNode("Proje");
            tree.AddNode("GUI", 1);
            tree.AddNode("Controls", 1);
            tree.AddNode("Resources", 1);
            tree.ToolTipText = "Proje yapısı";
            tree.OnSelectedIndexChanged = (index, node) => UpdateStatus($"Agac: {node.Text}");
            page.AddControl(tree);

            // DataGrid
            var grid = new DataGrid(12, 134, 420, 110);
            grid.Columns.Add("Kontrol");
            grid.Columns.Add("Durum");
            grid.AddRow("Slider", "Hazir");
            grid.AddRow("DataGrid", "Hazir");
            grid.AddRow("DatePicker", "Hazir");
            grid.AddRow("TreeView", "Hazir");
            grid.ToolTipText = "Kontrollerin durum tablosu";
            grid.OnSelectedRowChanged = row => UpdateStatus($"Tablo satiri: {row + 1}");
            page.AddControl(grid);
        }

        // ---------------- Sekme 3: Görünüm ----------------
        private void BuildVisualTab(TabPage page)
        {
            // Slider
            page.AddControl(new Label("Deger:", 12, 14));
            var slider = new Slider(70, 12, 200);
            slider.Value = 65;
            slider.ToolTipText = "Sürükleyerek değeri ayarla";
            slider.OnValueChanged = value => UpdateStatus($"Slider: {value}");
            page.AddControl(slider);

            // DatePicker
            var datePicker = new DatePicker(290, 8, 140);
            datePicker.ToolTipText = "Tarih seç";
            datePicker.OnValueChanged = value => UpdateStatus($"Tarih: {value.Day:D2}.{value.Month:D2}");
            page.AddControl(datePicker);

            page.AddControl(new Separator(12, 56, 420));

            // ColorPicker
            page.AddControl(new Label("Renk:", 12, 78));
            var colorPicker = new ColorPicker(70, 70, 120);
            colorPicker.ToolTipText = "Tıklayarak renkleri değiştir";
            colorPicker.OnColorChanged = color => UpdateStatus("Renk secildi");
            page.AddControl(colorPicker);

            // ProgressBar
            _progressBar = new ProgressBar(12, 130, 300, 22);
            _progressBar.Value = 35;
            _progressBar.BarColor = Color.FromArgb(53, 132, 228);
            _progressBar.BackgroundColor = Color.FromArgb(48, 48, 52);
            _progressBar.ToolTipText = "Genel ilerleme";
            page.AddControl(_progressBar);

            var stepBtn = new Button("+15%", 322, 126, 110, 30);
            stepBtn.ToolTipText = "İlerlemeyi %15 artır";
            stepBtn.ClickAction = () =>
            {
                BumpProgress(15);
                UpdateStatus($"Ilerleme: {_progressBar?.Value ?? 0}%");
            };
            page.AddControl(stepBtn);

            // Bildirim butonu
            var notifyBtn = new Button("Bildirim", 12, 176, 140, 34);
            notifyBtn.ToolTipText = "Girdi sekmesindeki metinle\nbir bildirim gönder";
            notifyBtn.ClickAction = () =>
            {
                string infoText = _nameInput?.Text ?? "Test mesaji";
                SendNotification("Kontrol Vitrini", infoText, NotificationType.Info, 4);
                UpdateStatus("Bildirim gonderildi");
            };
            page.AddControl(notifyBtn);
        }

        private void BumpProgress(int delta)
        {
            if (_progressBar == null)
                return;

            int next = Math.Max(0, Math.Min(100, _progressBar.Value + delta));
            _progressBar.Value = next;
        }

        private void UpdateStatus(string text)
        {
            if (_statusLabel != null)
                _statusLabel.Text = $"Durum: {text}";
        }
    }
}