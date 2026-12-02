using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Holmium;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI.Apps
{
    public class HolmiumIDE : AppBase
    {
        private const string DefaultSource =
            "using Holmium;\n\n" +
            "void Button1_Click()\n" +
            "{\n" +
            "    MessageBox(\"Hello from H#\");\n" +
            "    Label1.Text = \"Button clicked!\";\n" +
            "}\n";

        private DesignerProject _project = DesignerProject.CreateDefault("HelloHolmium");
        private string _projectDirectory = "";
        private DesignerSurface? _surface;
        private HmfDocumentationView? _documentation;
        private TabControl? _documentTabs;
        private ListBox? _toolbox;
        private Label? _toolboxHeader;
        private Button? _toolboxAddButton;
        private ListBox? _propertyList;
        private Label? _propertiesHeader;
        private TextBox? _propertyValue;
        private Label? _propertyValueLabel;
        private RichTextBox? _sourceEditor;
        private Label? _status;
        private Button? _newButton;
        private Button? _openButton;
        private Button? _saveButton;
        private Button? _runButton;
        private Button? _deleteButton;
        private string _selectedToolType = "Button";
        private string _selectedPropertyName = "";
        private DesignerControlDefinition? _propertiesFor;

        public HolmiumIDE() : base("Holmium IDE")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Holmium IDE";
            Window.SetMenuBar(CreateMenuBar());

            _newButton = AddButton("Yeni", 10, 8, 76, NewProject);
            _openButton = AddButton("Aç", 92, 8, 64, OpenProject);
            _saveButton = AddButton("Kaydet", 162, 8, 82, SaveProject);
            _runButton = AddButton("Çalıştır", 250, 8, 82, RunProject);
            _deleteButton = AddButton("Sil", 338, 8, 66, DeleteSelectedControl);

            _toolboxHeader = new Label("Toolbox", 10, 53);
            Window.AddControl(_toolboxHeader);
            _toolbox = new ListBox(10, 78, 160, 440);
            _toolbox.AddItems(DesignerControlFactory.ControlTypes);
            _toolbox.OnSelectedIndexChanged = (_, type) =>
            {
                _selectedToolType = type;
                SetStatus("Toolbox: " + type);
            };
            _toolbox.OnItemDrag = (_, type) => _surface?.BeginToolboxDrag(type);
            Window.AddControl(_toolbox);
            _toolboxAddButton = AddButton("Ekle", 10, 526, 160, AddSelectedControl);

            _documentTabs = new TabControl(185, 53, 500, 510);
            TabPage designerPage = _documentTabs.AddTab("Designer", false);
            TabPage sourcePage = _documentTabs.AddTab("Main.hmf", false);
            TabPage guidePage = _documentTabs.AddTab("H# Rehber", false);
            _surface = new DesignerSurface(
                Window,
                _project,
                0,
                0,
                480,
                464,
                OnSelectionChanged,
                AddControlDefinitionAt);
            designerPage.AddControl(_surface);
            _sourceEditor = new RichTextBox(10, 8, 480, 455)
            {
                Text = DefaultSource
            };
            sourcePage.AddControl(_sourceEditor);
            _documentation = new HmfDocumentationView(0, 0, 480, 464);
            guidePage.AddControl(_documentation);
            Window.AddControl(_documentTabs);

            _propertiesHeader = new Label("Properties", 705, 53);
            Window.AddControl(_propertiesHeader);
            _propertyList = new ListBox(705, 78, 250, 420);
            _propertyList.OnSelectedIndexChanged = (_, propertyName) =>
            {
                _selectedPropertyName = propertyName;
                if (_propertyValueLabel != null)
                    _propertyValueLabel.Text = propertyName + " (live)";
                if (_propertyValue != null && _propertiesFor != null)
                    _propertyValue.Text = DesignerControlFactory.GetPropertyValue(_propertiesFor, propertyName);
            };
            Window.AddControl(_propertyList);
            _propertyValueLabel = new Label("Value (live)", 705, 508);
            Window.AddControl(_propertyValueLabel);
            _propertyValue = new TextBox(705, 530, 250, 36)
            {
                MaxLength = 2048,
                ClearOnNextInput = true
            };
            _propertyValue.TextChanged = OnPropertyValueChanged;
            Window.AddControl(_propertyValue);

            _status = new Label("Toolbox'tan kontrol seçin; ekleyip tasarım alanında sürükleyin.", 185, 580)
            {
                Width = 700
            };
            Window.AddControl(_status);

            Window.UpdateSize();
            Window.MinimumWidth = 500;
            Window.MinimumHeight = 480;
            Window.SizeChanged = OnWindowSizeChanged;
            LayoutWorkspace();
            OnSelectionChanged(_surface.SelectedControl);
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            bool ctrlDown = KeyboardManager.ControlPressed ||
                (keyEvent.Modifiers & ConsoleModifiers.Control) != 0;
            char lowerChar = char.ToLowerInvariant(keyEvent.KeyChar);

            if (ctrlDown)
            {
                if (keyEvent.Key == Key.N || lowerChar == 'n' || keyEvent.KeyChar == '\x0E')
                {
                    NewProject();
                    return true;
                }

                if (keyEvent.Key == Key.O || lowerChar == 'o' || keyEvent.KeyChar == '\x0F')
                {
                    OpenProject();
                    return true;
                }

                if (keyEvent.Key == Key.S || lowerChar == 's' || keyEvent.KeyChar == '\x13')
                {
                    SaveProject();
                    return true;
                }
            }

            if (keyEvent.Key == Key.F5)
            {
                RunProject();
                return true;
            }

            if (_documentTabs?.SelectedIndex == 0 && _propertyValue?.Focused != true)
            {
                if (keyEvent.Key == Key.Delete)
                {
                    DeleteSelectedControl();
                    return true;
                }

                if (keyEvent.Key == Key.Insert)
                {
                    AddSelectedControl();
                    return true;
                }
            }

            return false;
        }

        private MenuBar CreateMenuBar()
        {
            var menuBar = new MenuBar(0, 0, 100, 28);
            var fileMenu = new MenuItem("File");
            fileMenu.Children.Add(new MenuItem("New Project", NewProject, "Ctrl+N"));
            fileMenu.Children.Add(new MenuItem("Open Project", OpenProject, "Ctrl+O"));
            fileMenu.Children.Add(new MenuItem("Save Project", SaveProject, "Ctrl+S"));
            fileMenu.Children.Add(MenuItem.Separator());
            fileMenu.Children.Add(new MenuItem("Close", () => AppManager.Close(this)));
            menuBar.AddMenu(fileMenu);

            var editMenu = new MenuItem("Edit");
            editMenu.Children.Add(new MenuItem("Add Selected Control", AddSelectedControl, "Ins"));
            editMenu.Children.Add(new MenuItem("Delete Selected Control", DeleteSelectedControl, "Del"));
            menuBar.AddMenu(editMenu);

            var runMenu = new MenuItem("Run");
            runMenu.Children.Add(new MenuItem("Start Preview", RunProject, "F5"));
            menuBar.AddMenu(runMenu);
            return menuBar;
        }

        private Button AddButton(string text, int x, int y, int width, Action action)
        {
            Button button = new Button(text, x, y, width, 38)
            {
                ClickAction = action
            };
            Window.AddControl(button);
            return button;
        }

        private void OnWindowSizeChanged(int width, int height)
        {
            LayoutWorkspace();
        }

        private void LayoutWorkspace()
        {
            if (Window == null || _toolbox == null || _toolboxHeader == null ||
                _toolboxAddButton == null || _documentTabs == null || _surface == null ||
                _sourceEditor == null || _documentation == null || _propertyList == null || _propertiesHeader == null ||
                _propertyValueLabel == null || _propertyValue == null || _status == null)
                return;

            int clientWidth = Window.ClientWidth;
            int clientHeight = Window.ClientHeight;
            int leftWidth = Math.Clamp(clientWidth * 18 / 100, 120, 210);
            int propertiesWidth = Math.Clamp(clientWidth * 24 / 100, 150, 280);
            int rightX = clientWidth - 10 - propertiesWidth;
            int centerX = 10 + leftWidth + 12;
            int centerWidth = Math.Max(150, rightX - 12 - centerX);

            int statusY = Math.Max(260, clientHeight - 30);
            int addButtonY = statusY - 54;
            int toolboxHeight = Math.Max(100, addButtonY - 86);
            int tabHeight = Math.Max(200, statusY - 69);
            int propertyValueY = statusY - 50;
            int propertyLabelY = propertyValueY - 22;
            int propertyListHeight = Math.Max(100, propertyLabelY - 88);

            SetBaseBounds(_newButton, 10, 8, 76, 38);
            SetBaseBounds(_openButton, 92, 8, 64, 38);
            SetBaseBounds(_saveButton, 162, 8, 82, 38);
            SetBaseBounds(_runButton, 250, 8, 82, 38);
            SetBaseBounds(_deleteButton, 338, 8, 66, 38);

            SetBaseBounds(_toolboxHeader, 10, 53, leftWidth, 20);
            SetBaseBounds(_toolbox, 10, 78, leftWidth, toolboxHeight);
            SetBaseBounds(_toolboxAddButton, 10, addButtonY, leftWidth, 38);

            SetBaseBounds(_documentTabs, centerX, 53, centerWidth, tabHeight);
            int tabBodyHeight = Math.Max(100, tabHeight - TabControl.TabHeaderHeight);
            SetBaseBounds(_surface, 0, 0, centerWidth, tabBodyHeight);
            SetBaseBounds(_sourceEditor, 8, 8, Math.Max(160, centerWidth - 16), Math.Max(80, tabBodyHeight - 16));
            SetBaseBounds(_documentation, 0, 0, centerWidth, tabBodyHeight);

            SetBaseBounds(_propertiesHeader, rightX, 53, propertiesWidth, 20);
            SetBaseBounds(_propertyList, rightX, 78, propertiesWidth, propertyListHeight);
            SetBaseBounds(_propertyValueLabel, rightX, propertyLabelY, propertiesWidth, 20);
            SetBaseBounds(_propertyValue, rightX, propertyValueY, propertiesWidth, 36);
            SetBaseBounds(_status, 10, statusY, Math.Max(100, clientWidth - 20), 26);
        }

        private static void SetBaseBounds(Control? control, int x, int y, int width, int height)
        {
            if (control == null)
                return;

            control.X = x;
            control.Y = y;
            control.Width = width;
            control.Height = height;
            control.BaseX = x;
            control.BaseY = y;
            control.BaseWidth = width;
            control.BaseHeight = height;
            control.Invalidate();
        }

        private void AddSelectedControl()
        {
            AddControlDefinition(_selectedToolType);
        }

        private void AddControlDefinition(string type)
        {
            AddControlDefinitionAt(
                type,
                16 + (_project.Controls.Count * 22) % 200,
                18 + (_project.Controls.Count * 18) % 100);
        }

        private void AddControlDefinitionAt(string type, int x, int y)
        {
            if (_project.Controls.Count >= 128)
            {
                SetStatus("Bir form en fazla 128 kontrol içerebilir.");
                return;
            }

            int index = 1;
            while (FindControl(type + index.ToString(CultureInfo.InvariantCulture)) != null)
                index++;

            var control = DesignerControlFactory.CreateDefinition(
                type,
                index,
                Math.Clamp(x, 0, Math.Max(0, _project.Width - 1)),
                Math.Clamp(y, 0, Math.Max(0, _project.Height - 1)));
            control.X = Math.Min(control.X, Math.Max(0, _project.Width - control.Width));
            control.Y = Math.Min(control.Y, Math.Max(0, _project.Height - control.Height));
            _project.Controls.Add(control);
            _surface?.SetProject(_project, control);
            UpdateProperties(control);
            SetStatus(type + " forma eklendi.");
        }

        private void DeleteSelectedControl()
        {
            DesignerControlDefinition? selected = _surface?.SelectedControl;
            if (selected == null)
                return;

            if (selected.Type == "Button" && _sourceEditor != null)
                _sourceEditor.Text = HmfRuntime.RemoveButtonHandler(_sourceEditor.Text ?? "", selected.Name);

            _project.Controls.Remove(selected);
            DesignerControlDefinition? next = _project.Controls.Count > 0 ? _project.Controls[0] : null;
            _surface?.SetProject(_project, next);
            SetStatus(selected.Name + " silindi.");
        }

        private DesignerControlDefinition? FindControl(string name)
        {
            for (int i = 0; i < _project.Controls.Count; i++)
                if (_project.Controls[i].Name == name)
                    return _project.Controls[i];
            return null;
        }

        private void OnSelectionChanged(DesignerControlDefinition? selected)
        {
            if (_propertyList == null)
                return;

            bool visible = selected != null;
            _propertyList.Visible = visible;
            if (_propertyValue != null) _propertyValue.Visible = visible;
            if (_propertyValueLabel != null) _propertyValueLabel.Visible = visible;

            if (_propertiesFor != selected)
            {
                _propertiesFor = selected;
                _selectedPropertyName = "";
                _propertyList.Clear();
                if (selected != null)
                {
                    _propertyList.AddItems(DesignerControlFactory.GetEditableProperties(selected.Type));
                    if (_propertyList.Items.Count > 0)
                        _propertyList.SelectIndex(0);
                }
            }
            else if (selected != null && _propertyValue != null && !_propertyValue.Focused &&
                     !string.IsNullOrEmpty(_selectedPropertyName))
            {
                _propertyValue.Text = DesignerControlFactory.GetPropertyValue(selected, _selectedPropertyName);
            }

            Init.MarkSceneDirty();
        }

        private void UpdateProperties(DesignerControlDefinition? selected)
        {
            OnSelectionChanged(selected);
        }

        private void OnPropertyValueChanged(string value)
        {
            DesignerControlDefinition? selected = _surface?.SelectedControl;
            if (selected == null || string.IsNullOrEmpty(_selectedPropertyName))
                return;

            string previousName = selected.Name;
            if (!DesignerControlFactory.TrySetProperty(
                    _project,
                    selected,
                    _selectedPropertyName,
                    value,
                    out string error))
            {
                SetStatus(error);
                return;
            }

            if (selected.Type == "Button" && previousName != selected.Name && _sourceEditor != null)
            {
                _sourceEditor.Text = (_sourceEditor.Text ?? "").Replace(
                    "void " + previousName + "_Click()",
                    "void " + selected.Name + "_Click()",
                    StringComparison.Ordinal);
            }

            _surface?.RefreshPreview();
            SetStatus(selected.Name + "." + _selectedPropertyName + " updated.");
        }

        private void NewProject()
        {
            string defaultPath = UserManager.HomeDirectory.TrimEnd('/') + "/HelloHolmium";
            AppManager.Run(new MessageBox(
                "Yeni Holmium projesi",
                "Proje klasörünün yolunu girin:",
                true,
                defaultPath,
                path =>
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(path))
                            throw new ArgumentException("Proje klasörü boş olamaz.");

                        string directory = FileSystemManager.ResolvePath(path);
                        if (FileSystemManager.DirectoryExists(directory) &&
                            (FileSystemManager.FileExists(CombinePath(directory, "Main.hdf")) ||
                             FileSystemManager.FileExists(CombinePath(directory, "Main.hmf")) ||
                             FileSystemManager.FileExists(CombinePath(directory, "Manifest.ini"))))
                            throw new IOException("Bu klasörde zaten bir proje var. Projeyi açın veya başka klasör seçin.");
                        if (!FileSystemManager.DirectoryExists(directory))
                            FileSystemManager.CreateDirectory(directory);

                        _project = DesignerProject.CreateDefault(GetDirectoryName(directory));
                        _projectDirectory = directory;
                        if (_surface != null) _surface.SetProject(_project, _project.Controls[1]);
                        if (_sourceEditor != null) _sourceEditor.Text = DefaultSource;
                        OnSelectionChanged(_surface?.SelectedControl);
                        SaveToDirectory(directory);
                        SetStatus("Yeni proje oluşturuldu: " + directory);
                    }
                    catch (Exception exception)
                    {
                        ShowError("Proje oluşturulamadı", exception.Message);
                    }
                }));
        }

        private void OpenProject()
        {
            string defaultPath = string.IsNullOrEmpty(_projectDirectory)
                ? UserManager.HomeDirectory
                : _projectDirectory;

            AppManager.Run(new MessageBox(
                "Holmium projesi aç",
                "Proje klasörünün yolunu girin:",
                true,
                defaultPath,
                LoadProject));
        }

        private void LoadProject(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                    throw new ArgumentException("Proje klasörü boş olamaz.");

                string directory = FileSystemManager.ResolvePath(path);
                if (!FileSystemManager.DirectoryExists(directory))
                    throw new DirectoryNotFoundException("Proje klasörü bulunamadı: " + directory);

                string hdfPath = CombinePath(directory, "Main.hdf");
                string hmfPath = CombinePath(directory, "Main.hmf");
                string manifestPath = CombinePath(directory, "Manifest.ini");
                if (!FileSystemManager.FileExists(hdfPath) ||
                    !FileSystemManager.FileExists(hmfPath) ||
                    !FileSystemManager.FileExists(manifestPath))
                    throw new FileNotFoundException("Proje Main.hdf, Main.hmf ve Manifest.ini dosyalarını içermelidir.");

                DesignerProject loaded = DesignerProject.ParseDesignerFile(FileSystemManager.ReadFile(hdfPath));
                DesignerControlFactory.LoadResources(loaded);
                string script = FileSystemManager.ReadFile(hmfPath);
                string manifest = FileSystemManager.ReadFile(manifestPath);
                loaded.Name = DesignerProject.ParseManifestName(manifest, loaded.Name);

                _project = loaded;
                _projectDirectory = directory;
                if (_sourceEditor != null) _sourceEditor.Text = script;
                _surface?.SetProject(_project, _project.Controls.Count > 0 ? _project.Controls[0] : null);
                OnSelectionChanged(_surface?.SelectedControl);
                SetStatus("Proje açıldı: " + directory);
            }
            catch (Exception exception)
            {
                ShowError("Proje açılamadı", exception.Message);
            }
        }

        private void SaveProject()
        {
            if (_sourceEditor == null)
                return;

            if (string.IsNullOrEmpty(_projectDirectory))
            {
                string defaultPath = UserManager.HomeDirectory.TrimEnd('/') + "/" + GetDirectoryName(_project.Name);
                AppManager.Run(new MessageBox(
                    "Holmium projesini kaydet",
                    "Proje klasörünün yolunu girin:",
                    true,
                    defaultPath,
                    SaveProjectToPath));
                return;
            }

            try
            {
                SaveToDirectory(_projectDirectory);
                SetStatus("Proje kaydedildi: " + _projectDirectory);
            }
            catch (Exception exception)
            {
                ShowError("Proje kaydedilemedi", exception.Message);
            }
        }

        private void SaveProjectToPath(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                    throw new ArgumentException("Proje klasörü boş olamaz.");

                string directory = FileSystemManager.ResolvePath(path);
                SaveToDirectory(directory);
                SetStatus("Proje kaydedildi: " + directory);
            }
            catch (Exception exception)
            {
                ShowError("Proje kaydedilemedi", exception.Message);
            }
        }

        private void SaveToDirectory(string directory)
        {
            if (_sourceEditor == null)
                throw new InvalidOperationException("The H# editor is not ready.");
            if (!FileSystemManager.DirectoryExists(directory))
                FileSystemManager.CreateDirectory(directory);

            _project.Validate();
            FileSystemManager.WriteFile(CombinePath(directory, "Main.hdf"), _project.SerializeDesignerFile());
            FileSystemManager.WriteFile(CombinePath(directory, "Main.hmf"), _sourceEditor.Text ?? "");
            FileSystemManager.WriteFile(CombinePath(directory, "Manifest.ini"), _project.SerializeManifest());
            _projectDirectory = directory;
        }

        private void RunProject()
        {
            if (_sourceEditor == null)
                return;

            try
            {
                _project.Validate();
                DesignerProject runnableProject = DesignerProject.ParseDesignerFile(_project.SerializeDesignerFile());
                DesignerControlFactory.LoadResources(runnableProject);
                string source = _sourceEditor.Text ?? "";
                if (!HmfRuntime.TryCompile(source, runnableProject.Controls, out HmfRuntime.HmfProgram program, out string error))
                {
                    ShowError("H# sözdizimi hatası", error);
                    return;
                }

                AppManager.Run(new HolmiumProjectApp(runnableProject, program));
                SetStatus("Uygulama önizlemesi çalışıyor.");
            }
            catch (Exception exception)
            {
                ShowError("Uygulama başlatılamadı", exception.Message);
            }
        }

        private void ShowError(string title, string message)
        {
            SetStatus(title + ": " + message);
            AppManager.Run(new MessageBox(title, message));
        }

        private void SetStatus(string text)
        {
            if (_status != null)
                _status.Text = text ?? "";
            Init.MarkSceneDirty();
        }

        private static string CombinePath(string directory, string fileName) =>
            directory.TrimEnd('/') + "/" + fileName;

        private static string GetDirectoryName(string path)
        {
            string normalized = path.TrimEnd('/');
            int separator = normalized.LastIndexOf('/');
            string name = separator >= 0 ? normalized.Substring(separator + 1) : normalized;
            return string.IsNullOrWhiteSpace(name) ? "Holmium App" : name;
        }

        private sealed class DesignerSurface : Control
        {
            private readonly Window _parentWindow;
            private readonly Action<DesignerControlDefinition?> _selectionChanged;
            private readonly Action<string, int, int> _addControlAt;
            private DesignerProject _project;
            private DesignerControlDefinition? _selected;
            private DesignerControlDefinition? _dragged;
            private string? _toolboxDragType;
            private int _dragOffsetX;
            private int _dragOffsetY;
            private bool _wasLeftDown;

            public DesignerControlDefinition? SelectedControl => _selected;

            public DesignerSurface(
                Window parentWindow,
                DesignerProject project,
                int x,
                int y,
                int width,
                int height,
                Action<DesignerControlDefinition?> selectionChanged,
                Action<string, int, int> addControlAt)
                : base(x, y, width, height)
            {
                _parentWindow = parentWindow;
                _project = project;
                _selectionChanged = selectionChanged;
                _addControlAt = addControlAt;
                for (int i = 0; i < project.Controls.Count; i++)
                    if (project.Controls[i].Type == "Button")
                    {
                        _selected = project.Controls[i];
                        break;
                    }
            }

            public void SetProject(DesignerProject project, DesignerControlDefinition? selected)
            {
                _project = project;
                _selected = selected;
                _dragged = null;
                _toolboxDragType = null;
                RefreshPreview();
                _selectionChanged(_selected);
            }

            public void BeginToolboxDrag(string type)
            {
                _toolboxDragType = type;
            }

            public void RefreshPreview()
            {
                for (int i = 0; i < _project.Controls.Count; i++)
                    _project.Controls[i].PreviewControl = null;
                Invalidate();
            }

            public override void Draw(Canvas canvas)
            {
                if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                    return;

                ControlVisuals.FillRoundedRectAA(canvas, Color.FromArgb(29, 29, 33), X, Y, Width, Height, 8f);
                ControlVisuals.DrawRoundedOutlineAA(canvas, Color.FromArgb(85, 85, 94), X, Y, Width, Height, 8f);
                ControlVisuals.TextAt(canvas, "Form: " + _project.Name, ControlVisuals.Muted, X + 10, Y + 7);

                int formX = X + 8;
                int formY = Y + 30;
                int formWidth = Math.Max(1, Math.Min(_project.Width, Width - 16));
                int formHeight = Math.Max(1, Math.Min(_project.Height, Height - 38));
                float scaleX = (float)formWidth / _project.Width;
                float scaleY = (float)formHeight / _project.Height;
                ControlVisuals.FillRoundedRectAA(canvas, Color.FromArgb(38, 38, 43), formX, formY, formWidth, formHeight, 4f);
                ControlVisuals.DrawRoundedOutlineAA(canvas, Color.FromArgb(70, 70, 77), formX, formY, formWidth, formHeight, 4f);

                for (int i = 0; i < _project.Controls.Count; i++)
                {
                    DesignerControlDefinition definition = _project.Controls[i];
                    Control preview = GetPreview(definition);
                    preview.X = formX + (int)Math.Round(definition.X * scaleX);
                    preview.Y = formY + (int)Math.Round(definition.Y * scaleY);
                    preview.Width = Math.Max(1, (int)Math.Round(definition.Width * scaleX));
                    preview.Height = Math.Max(1, (int)Math.Round(definition.Height * scaleY));
                    preview.Visible = true;

                    preview.Draw(canvas);
                    if (definition == _selected)
                        ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Accent, preview.X - 2, preview.Y - 2,
                            preview.Width + 4, preview.Height + 4, 4f);
                    else if (!definition.Visible)
                        ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Muted, preview.X - 2, preview.Y - 2,
                            preview.Width + 4, preview.Height + 4, 4f);
                }
            }

            public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
            {
                base.UpdateInput(mouseX, mouseY, leftDown);
                bool justPressed = leftDown && !_wasLeftDown;

                if (_toolboxDragType != null && !leftDown)
                {
                    if (IsInsideForm(mouseX, mouseY))
                    {
                        float scaleX = GetScaleX();
                        float scaleY = GetScaleY();
                        int x = (int)Math.Round((mouseX - X - 8) / scaleX);
                        int y = (int)Math.Round((mouseY - Y - 30) / scaleY);
                        _addControlAt(_toolboxDragType, x, y);
                    }
                    _toolboxDragType = null;
                    _dragged = null;
                    _wasLeftDown = false;
                    return;
                }

                if (leftDown && _toolboxDragType != null)
                {
                    _wasLeftDown = true;
                    return;
                }

                if (justPressed && Contains(mouseX, mouseY))
                    SelectAt(mouseX, mouseY, true, X, Y);

                if (leftDown && _dragged != null)
                {
                    float scaleX = GetScaleX();
                    float scaleY = GetScaleY();
                    int nextX = (int)Math.Round((mouseX - X - 8) / scaleX - _dragOffsetX);
                    int nextY = (int)Math.Round((mouseY - Y - 30) / scaleY - _dragOffsetY);
                    _dragged.X = Math.Clamp(nextX, 0, Math.Max(0, _project.Width - _dragged.Width));
                    _dragged.Y = Math.Clamp(nextY, 0, Math.Max(0, _project.Height - _dragged.Height));
                    Invalidate();
                    _selectionChanged(_selected);
                }
                else if (!leftDown)
                {
                    _dragged = null;
                }

                _wasLeftDown = leftDown;
            }

            public override void Click()
            {
            }

            public override void ClickAt(int mouseX, int mouseY)
            {
                SelectAt(mouseX, mouseY, true, X, Y);
            }

            private void SelectAt(int mouseX, int mouseY, bool beginDrag, int originX, int originY)
            {
                int localX = (int)Math.Round((mouseX - originX - 8) / GetScaleX());
                int localY = (int)Math.Round((mouseY - originY - 30) / GetScaleY());
                _selected = null;

                for (int i = _project.Controls.Count - 1; i >= 0; i--)
                {
                    DesignerControlDefinition candidate = _project.Controls[i];
                    if (localX < candidate.X || localX > candidate.X + candidate.Width ||
                        localY < candidate.Y || localY > candidate.Y + candidate.Height)
                        continue;

                    _selected = candidate;
                    break;
                }

                _dragged = beginDrag ? _selected : null;
                if (_dragged != null)
                {
                    _dragOffsetX = localX - _dragged.X;
                    _dragOffsetY = localY - _dragged.Y;
                }

                _selectionChanged(_selected);
                Invalidate();
            }

            private float GetScaleX() =>
                (float)Math.Max(1, Math.Min(_project.Width, Width - 16)) / _project.Width;

            private float GetScaleY() =>
                (float)Math.Max(1, Math.Min(_project.Height, Height - 38)) / _project.Height;

            private bool IsInsideForm(int mouseX, int mouseY)
            {
                int formWidth = Math.Max(1, Math.Min(_project.Width, Width - 16));
                int formHeight = Math.Max(1, Math.Min(_project.Height, Height - 38));
                return mouseX >= X + 8 && mouseX < X + 8 + formWidth &&
                       mouseY >= Y + 30 && mouseY < Y + 30 + formHeight;
            }

            private Control GetPreview(DesignerControlDefinition definition)
            {
                if (definition.PreviewControl != null)
                    return definition.PreviewControl;

                definition.PreviewControl = DesignerControlFactory.CreateControl(definition, _parentWindow);
                return definition.PreviewControl;
            }
        }
    }

    public class HolmiumProjectApp : AppBase
    {
        private readonly DesignerProject _project;
        private readonly HmfRuntime.HmfProgram _program;
        private readonly Dictionary<string, Control> _controls = new Dictionary<string, Control>(StringComparer.Ordinal);

        public HolmiumProjectApp(DesignerProject project, HmfRuntime.HmfProgram program)
            : base(project.Name)
        {
            _project = project;
            _program = program;
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = _project.Name;
            for (int i = 0; i < _project.Controls.Count; i++)
            {
                DesignerControlDefinition definition = _project.Controls[i];
                Control control = DesignerControlFactory.CreateControl(definition, Window);
                _controls.Add(definition.Name, control);
                if (control is MenuBar menuBar)
                {
                    Window.SetMenuBar(menuBar);
                    continue;
                }

                if (control is ContextMenu contextMenu)
                {
                    Window.SetContextMenu(contextMenu);
                    continue;
                }

                if (control is Button button)
                {
                    string controlName = definition.Name;
                    button.ClickAction = () => _program.InvokeClick(controlName, _controls);
                }

                Window.AddControl(control);
            }
        }
    }
}
