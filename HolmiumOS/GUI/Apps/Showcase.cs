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

        public Showcase() : base("Kontrol Vitrini")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            int leftX = 16;
            int rightX = 250;
            int y = 12;

            // 1. Label
            var headerLabel = new Label("HolmiumOS Kontrol Vitrini", leftX, y);
            Window.AddControl(headerLabel);

            _statusLabel = new Label("Durum: Hazir", rightX, y);
            Window.AddControl(_statusLabel);

            y += 32;

            // 2. TextBox + Button
            _nameInput = new TextBox(leftX, y, 180, 34);
            _nameInput.Text = "Holmium";
            Window.AddControl(_nameInput);

            var addBtn = new Button("Ekle", leftX + 190, y, 80, 34);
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
            Window.AddControl(addBtn);

            // 3. ComboBox
            _themeCombo = new ComboBox(rightX + 35, y, 175);
            _themeCombo.Items.Add("Dark Slate");
            _themeCombo.Items.Add("Midnight Blue");
            _themeCombo.Items.Add("High Contrast");
            _themeCombo.SelectedIndex = 0;
            _themeCombo.OnSelectedIndexChanged = (item) =>
            {
                UpdateStatus($"Tema: {item}");
            };
            Window.AddControl(_themeCombo);

            y += 46;

            // 4. ListBox
            _itemsList = new ListBox(leftX, y, 220, 145);
            _itemsList.AddItem("Cosmos Gen 3 Canvas");
            _itemsList.AddItem("AA Rounded Cache");
            _itemsList.AddItem("Window Manager");
            _itemsList.SelectIndex(0);
            _itemsList.OnSelectedIndexChanged += (idx, item) =>
            {
                UpdateStatus($"Secili: {item}");
            };
            Window.AddControl(_itemsList);

            // 5. RichTextBox
            _notesInput = new RichTextBox(rightX, y, 210, 145);
            _notesInput.Text = "Notlar...\nSatir 2";
            Window.AddControl(_notesInput);

            y += 156;

            // 6. CheckBox & RadioButton
            _autoSaveCheck = new CheckBox("Otomatik kaydet", leftX, y);
            _autoSaveCheck.Checked = true;
            Window.AddControl(_autoSaveCheck);

            _modeFastRadio = new RadioButton(Window, "Hizli", "RenderMode", rightX, y);
            _modeFastRadio.Checked = true;
            Window.AddControl(_modeFastRadio);

            _modeBalancedRadio = new RadioButton(Window, "Dengeli", "RenderMode", rightX + 105, y);
            _modeBalancedRadio.Checked = false;
            Window.AddControl(_modeBalancedRadio);

            y += 38;

            // 7. ProgressBar + Aksiyon Butonlari
            _progressBar = new ProgressBar(leftX, y, 270, 22);
            _progressBar.Value = 35;
            _progressBar.BarColor = Color.FromArgb(53, 132, 228);
            _progressBar.BackgroundColor = Color.FromArgb(48, 48, 52);
            Window.AddControl(_progressBar);

            var stepBtn = new Button("+15%", rightX + 35, y - 4, 65, 30);
            stepBtn.ClickAction = () =>
            {
                BumpProgress(15);
                UpdateStatus($"Ilerleme: {_progressBar?.Value ?? 0}%");
            };
            Window.AddControl(stepBtn);

            var notifyBtn = new Button("Bildirim", rightX + 108, y - 4, 102, 30);
            notifyBtn.ClickAction = () =>
            {
                string infoText = _nameInput?.Text ?? "Test mesaji";
                SendNotification("Kontrol Vitrini", infoText, NotificationType.Info, 4);
                UpdateStatus("Bildirim gonderildi");
            };
            Window.AddControl(notifyBtn);

            // 8. Yeni görsel kontroller
            y += 44;
            Window.AddControl(new Separator(leftX, y, 444));
            y += 14;

            var slider = new Slider(leftX, y, 190);
            slider.Value = 65;
            slider.OnValueChanged = value => UpdateStatus($"Slider: {value}");
            Window.AddControl(slider);

            var datePicker = new DatePicker(rightX, y, 140);
            datePicker.OnValueChanged = value => UpdateStatus($"Tarih: {value.Day:D2}.{value.Month:D2}");
            Window.AddControl(datePicker);

            y += 42;
            var colorPicker = new ColorPicker(leftX, y, 120);
            colorPicker.OnColorChanged = color => UpdateStatus("Renk seçildi");
            Window.AddControl(colorPicker);
            Window.AddControl(new ToolTip("Tıklayarak renkleri değiştir", leftX + 132, y));

            y += 45;
            var tree = new TreeView(leftX, y, 190, 112);
            tree.AddNode("Proje");
            tree.AddNode("GUI", 1);
            tree.AddNode("Controls", 1);
            tree.AddNode("Resources", 1);
            tree.OnSelectedIndexChanged = (index, node) => UpdateStatus($"Ağaç: {node.Text}");
            Window.AddControl(tree);

            var grid = new DataGrid(rightX, y, 210, 112);
            grid.Columns.Add("Kontrol");
            grid.Columns.Add("Durum");
            grid.AddRow("Slider", "Hazır");
            grid.AddRow("DataGrid", "Hazır");
            grid.AddRow("DatePicker", "Hazır");
            grid.OnSelectedRowChanged = row => UpdateStatus($"Tablo satırı: {row + 1}");
            Window.AddControl(grid);

            y += 124;
            Window.AddControl(new StatusBar("8 yeni kontrol Showcase içinde etkin", leftX, y, 444));

            Window.UpdateSize();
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
