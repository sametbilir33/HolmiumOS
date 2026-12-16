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
        private ListView? _itemsList;
        private ProgressBar? _progressBar;
        private NumericUpDown? _stepNumeric;
        private GroupBox? _panelGroup;
        private Panel? _samplePanel;
        private ToggleSwitch? _panelBorderSwitch;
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
            BuildContextMenu();

            // Başlık + durum
            var header = new Label("HolmiumOS Kontrol Vitrini", 16, 10);
            Window.AddControl(header);

            _statusLabel = new Label("Durum: Hazir", 255, 10)
            {
                ToolTipText = "Son işlemin sonucu burada görünür"
            };
            Window.AddControl(_statusLabel);

            // Sekmeler
            _tabs = new TabControl(12, 38, 464, 326)
            {
                SelectedIndexChanged = _ => Init.MarkSceneDirty()
            };

            BuildInputTab(_tabs.AddTab("Girdi", showCloseButton: false));
            BuildDataTab(_tabs.AddTab("Veri", showCloseButton: false));
            BuildVisualTab(_tabs.AddTab("Gorunum", showCloseButton: false));
            BuildContainersTab(_tabs.AddTab("Konteyner", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();
            _tabs.ToolTipText = "Sekmeler arasında geçiş yap";
            Window.AddControl(_tabs);

            // Sekmelerin altı: RadioButton'lar pencereye doğrudan eklenir
            int y = 374;

            _modeFastRadio = new RadioButton(Window, "Hizli", "RenderMode", 20, y)
            {
                Checked = true,
                ToolTipText = "Hızlı çizim modu"
            };
            Window.AddControl(_modeFastRadio);

            _modeBalancedRadio = new RadioButton(Window, "Dengeli", "RenderMode", 130, y)
            {
                Checked = false,
                ToolTipText = "Hız ve kaliteyi dengeler"
            };
            Window.AddControl(_modeBalancedRadio);

            var ctxHint = new Label("Sag tik: Baglam Menusu", 260, y + 6);
            Window.AddControl(ctxHint);

            Window.AddControl(new Separator(16, y + 36, 452));

            var bar = new StatusBar("Tum kontroller Showcase icinde etkin", 16, y + 48, 452)
            {
                ToolTipText = "Durum çubuğu"
            };
            Window.AddControl(bar);

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildMenu()
        {
            if (Window == null) return;

            var menuBar = new MenuBar(0, 0, 488, 28);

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
                Init.MarkSceneDirty();
            }));

            var viewMenu = new MenuItem("Gorunum");
            viewMenu.Add(new MenuItem("Girdi Sekmesi", () => SelectTab(0)));
            viewMenu.Add(new MenuItem("Veri Sekmesi", () => SelectTab(1)));
            viewMenu.Add(new MenuItem("Gorunum Sekmesi", () => SelectTab(2)));
            viewMenu.Add(new MenuItem("Konteyner Sekmesi", () => SelectTab(3)));

            menuBar.AddMenu(fileMenu);
            menuBar.AddMenu(viewMenu);
            Window.SetMenuBar(menuBar);
        }

        private void BuildContextMenu()
        {
            if (Window == null) return;

            var ctx = new ContextMenu();
            ctx.AddItem("Ilerlemeyi +10 Artir", () =>
            {
                int delta = _stepNumeric != null ? Math.Max(1, _stepNumeric.Value) : 10;
                BumpProgress(delta);
                UpdateStatus($"Sag tik: +{delta} -> {_progressBar?.Value ?? 0}%");
                Init.MarkSceneDirty();
            }, "Ctrl+Up");

            ctx.AddItem("Ilerlemeyi Sifirla", () =>
            {
                if (_progressBar != null) _progressBar.Value = 0;
                UpdateStatus("Sag tik: Ilerleme sifirlandi");
                Init.MarkSceneDirty();
            });

            ctx.AddSeparator();

            ctx.AddItem("Durumu Bildirim Yap", () =>
            {
                string msg = _nameInput?.Text ?? "Baglam menusu";
                SendNotification("ContextMenu", msg, NotificationType.Info, 4);
                UpdateStatus("Bildirim gonderildi");
            });

            ctx.AddItem("Konteyner Sekmesine Git", () => SelectTab(3));

            Window.SetContextMenu(ctx);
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
            _nameInput = new TextBox(12, 12, 304, 34)
            {
                Text = "Holmium",
                ToolTipText = "Listeye eklenecek metni yaz"
            };
            page.AddControl(_nameInput);

            var addBtn = new Button("Ekle", 326, 12, 114, 34)
            {
                ToolTipText = "Metni listeye ekle\n(Veri sekmesinde görünür)",
                ClickAction = () =>
                    {
                        string val = (_nameInput?.Text ?? "").Trim();
                        if (!string.IsNullOrEmpty(val) && _itemsList != null)
                        {
                            _itemsList.AddRow(val, "Yeni");
                            UpdateStatus($"Eklendi: {val}");
                            BumpProgress(_stepNumeric?.Value ?? 10);
                            Init.MarkSceneDirty();
                        }
                    }
            };
            page.AddControl(addBtn);

            page.AddControl(new Label("Tema:", 12, 66));

            _themeCombo = new ComboBox(70, 58, 200);
            _themeCombo.Items.Add("Dark Slate");
            _themeCombo.Items.Add("Midnight Blue");
            _themeCombo.Items.Add("High Contrast");
            _themeCombo.SelectedIndex = 0;
            _themeCombo.ToolTipText = "Renk temasını seç";
            _themeCombo.OnSelectedIndexChanged = item => UpdateStatus($"Tema: {item}");
            page.AddControl(_themeCombo);

            _notesInput = new RichTextBox(12, 100, 428, 124)
            {
                Text = "Notlar...\nSatir 2",
                ToolTipText = "Çok satırlı not alanı"
            };
            page.AddControl(_notesInput);

            _autoSaveCheck = new CheckBox("Otomatik kaydet", 12, 236)
            {
                Checked = true,
                ToolTipText = "Notları değiştikçe otomatik kaydet"
            };
            page.AddControl(_autoSaveCheck);
        }

        // ---------------- Sekme 2: Veri ----------------
        private void BuildDataTab(TabPage page)
        {
            _itemsList = new ListView(12, 12, 204, 114);
            _itemsList.Columns.Add("Kontrol");
            _itemsList.Columns.Add("Durum");
            _itemsList.AddRow("Cosmos Gen 3 Canvas", "Hazir");
            _itemsList.AddRow("AA Rounded Cache", "Hazir");
            _itemsList.AddRow("Window Manager", "Hazir");
            _itemsList.SelectIndex(0);
            _itemsList.ToolTipText = "Sutunlu oge listesi (Girdi sekmesinden eklenir)";
            _itemsList.OnSelectedIndexChanged += (idx, values) => UpdateStatus($"Secili: {values[0]}");
            page.AddControl(_itemsList);

            var tree = new TreeView(226, 12, 214, 114);
            tree.AddNode("Proje");
            tree.AddNode("GUI", 1);
            tree.AddNode("Controls", 1);
            tree.AddNode("Resources", 1);
            tree.ToolTipText = "Proje yapısı";
            tree.OnSelectedIndexChanged = (index, node) => UpdateStatus($"Agac: {node.Text}");
            page.AddControl(tree);

            var splitter = new Splitter(218, 12, 8, 114)
            {
                ToolTipText = "Panellerin genisligini surukleyerek ayarla"
            };
            splitter.OnMoved = delta =>
            {
                int appliedDelta = Math.Clamp(delta, 120 - _itemsList.Width, tree.Width - 120);
                int unappliedDelta = delta - appliedDelta;
                splitter.X -= unappliedDelta;
                splitter.BaseX -= unappliedDelta;
                _itemsList.Width += appliedDelta;
                _itemsList.BaseWidth += appliedDelta;
                tree.X += appliedDelta;
                tree.BaseX += appliedDelta;
                tree.Width -= appliedDelta;
                tree.BaseWidth -= appliedDelta;
                Init.MarkSceneDirty();
            };
            page.AddControl(splitter);

            var grid = new DataGrid(12, 138, 428, 118);
            grid.Columns.Add("Kontrol");
            grid.Columns.Add("Durum");
            grid.AddRow("NumericUpDown", "Hazir");
            grid.AddRow("GroupBox / Panel", "Hazir");
            grid.AddRow("ContextMenu", "Hazir");
            grid.AddRow("ToggleSwitch", "Hazir");
            grid.ToolTipText = "Kontrollerin durum tablosu";
            grid.OnSelectedRowChanged = row => UpdateStatus($"Tablo satiri: {row + 1}");
            page.AddControl(grid);

            var webLink = new LinkLabel("HolmiumOS web", 12, 260)
            {
                ToolTipText = "Web adresini acmak icin tarayici uygulamasi gerekir",
                ClickAction = () =>
                    {
                        UpdateStatus("Tarayici uygulamasi henuz hazir degil");
                        Init.MarkSceneDirty();
                    }
            };
            page.AddControl(webLink);
        }

        // ---------------- Sekme 3: Görünüm ----------------
        private void BuildVisualTab(TabPage page)
        {
            page.AddControl(new Label("Deger:", 12, 16));
            var slider = new Slider(70, 12, 190)
            {
                Value = 65,
                ToolTipText = "Sürükleyerek değeri ayarla",
                OnValueChanged = value =>
                    {
                        if (_progressBar != null) _progressBar.Value = value;
                        UpdateStatus($"Slider: {value}");
                    }
            };
            page.AddControl(slider);

            page.AddControl(new Label("Adim:", 272, 16));
            _stepNumeric = new NumericUpDown(322, 10, 118, 32, value: 15, minimum: 1, maximum: 50, step: 5)
            {
                ToolTipText = "Artış adımını ayarla",
                ValueChanged = val => UpdateStatus($"Adim: {val}")
            };
            page.AddControl(_stepNumeric);

            page.AddControl(new Separator(12, 56, 428));

            page.AddControl(new Label("Renk:", 12, 78));
            var colorPicker = new ColorPicker(70, 70, 130)
            {
                ToolTipText = "Tıklayarak renkleri değiştir",
                OnColorChanged = color =>
                    {
                        if (_progressBar != null) _progressBar.BarColor = color;
                        if (_samplePanel != null) _samplePanel.BackColor = color;
                        UpdateStatus("Renk secildi");
                        Init.MarkSceneDirty();
                    }
            };
            page.AddControl(colorPicker);

            var datePicker = new DatePicker(220, 70, 220)
            {
                ToolTipText = "Tarih seç",
                OnValueChanged = value => UpdateStatus($"Tarih: {value.Day:D2}.{value.Month:D2}")
            };
            page.AddControl(datePicker);

            _progressBar = new ProgressBar(12, 134, 304, 22)
            {
                Value = 35,
                BarColor = Color.FromArgb(53, 132, 228),
                BackgroundColor = Color.FromArgb(48, 48, 52),
                ToolTipText = "Genel ilerleme"
            };
            page.AddControl(_progressBar);

            var stepBtn = new Button("Adim Ekle", 326, 130, 114, 30)
            {
                ToolTipText = "İlerlemeyi adım kadar artır",
                ClickAction = () =>
                    {
                        int step = _stepNumeric?.Value ?? 15;
                        BumpProgress(step);
                        UpdateStatus($"Ilerleme: {_progressBar?.Value ?? 0}%");
                        Init.MarkSceneDirty();
                    }
            };
            page.AddControl(stepBtn);

            var notifyBtn = new Button("Bildirim", 12, 180, 140, 34)
            {
                ToolTipText = "Girdi sekmesindeki metinle\nbir bildirim gönder",
                ClickAction = () =>
                    {
                        string infoText = _nameInput?.Text ?? "Test mesaji";
                        SendNotification("Kontrol Vitrini", infoText, NotificationType.Info, 4);
                        UpdateStatus("Bildirim gonderildi");
                    }
            };
            page.AddControl(notifyBtn);
        }

        // ---------------- Sekme 4: Konteynerler (GroupBox & Panel) ----------------
        private void BuildContainersTab(TabPage page)
        {
            _panelGroup = new GroupBox("Panel ve Grup Testi", 12, 10, 428, 246);

            _samplePanel = new Panel(24, 34, 224, 124)
            {
                BackColor = Color.FromArgb(48, 65, 86),
                ShowBorder = true
            };

            var panelLabel = new Label("Ic Panel Alan", 14, 14);
            _samplePanel.AddControl(panelLabel);

            _panelGroup.AddControl(_samplePanel);

            var blueBtn = new Button("Mavi Zemin", 262, 34, 152, 32)
            {
                ClickAction = () =>
                {
                    if (_samplePanel != null)
                    {
                        _samplePanel.BackColor = Color.FromArgb(48, 65, 86);
                        _samplePanel.Invalidate();
                    }
                    UpdateStatus("Panel: Mavi");
                    Init.MarkSceneDirty();
                }
            };
            _panelGroup.AddControl(blueBtn);

            var greenBtn = new Button("Yesil Zemin", 262, 72, 152, 32)
            {
                ClickAction = () =>
                {
                    if (_samplePanel != null)
                    {
                        _samplePanel.BackColor = Color.FromArgb(42, 86, 62);
                        _samplePanel.Invalidate();
                    }
                    UpdateStatus("Panel: Yesil");
                    Init.MarkSceneDirty();
                }
            };
            _panelGroup.AddControl(greenBtn);

            _panelBorderSwitch = new ToggleSwitch("Kenarlik", 262, 114, 152, 32)
            {
                IsOn = true,
                OnToggled = isOn =>
                    {
                        if (_samplePanel != null)
                        {
                            _samplePanel.ShowBorder = isOn;
                            _samplePanel.Invalidate();
                            UpdateStatus($"Panel kenarlik: {(isOn ? "Acik" : "Kapali")}");
                        }
                        Init.MarkSceneDirty();
                    }
            };
            _panelGroup.AddControl(_panelBorderSwitch);

            var countNum = new NumericUpDown(24, 174, 152, 34, value: 25, minimum: 0, maximum: 100, step: 5)
            {
                ValueChanged = v =>
                {
                    if (_progressBar != null) _progressBar.Value = v;
                    UpdateStatus($"Sayac: {v}");
                }
            };
            _panelGroup.AddControl(countNum);

            var groupRenameBtn = new Button("Basligi Degistir", 190, 174, 224, 34)
            {
                ClickAction = () =>
                {
                    if (_panelGroup != null)
                    {
                        _panelGroup.Title = _panelGroup.Title == "Panel ve Grup Testi"
                            ? "Guncellenmis Grup"
                            : "Panel ve Grup Testi";
                        _panelGroup.Invalidate();
                        UpdateStatus($"Grup: {_panelGroup.Title}");
                    }
                    Init.MarkSceneDirty();
                }
            };
            _panelGroup.AddControl(groupRenameBtn);

            page.AddControl(_panelGroup);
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