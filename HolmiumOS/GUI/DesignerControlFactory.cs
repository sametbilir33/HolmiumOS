using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Cosmos.Kernel.System.Graphics;
using Holmium;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI
{
    public static class DesignerControlFactory
    {
        public static readonly string[] ControlTypes =
        {
            "Button", "TextBox", "RichTextBox", "Label", "ListBox", "ListView",
            "TabControl", "CalendarControl", "ComboBox", "DatePicker", "LinkLabel",
            "DataGrid", "Panel", "Splitter", "MenuBar", "Separator", "ToggleSwitch",
            "ScrollBar", "ToolTip", "PictureBox", "TreeView", "StatusBar", "GroupBox",
            "ProgressBar", "CheckBox", "ColorPicker", "RadioButton", "NumericUpDown",
            "Slider", "ContextMenu"
        };

        private static readonly string[] CommonProperties =
            { "Name", "X", "Y", "Width", "Height", "Visible", "ToolTipText" };

        public static bool IsSupportedType(string type)
        {
            for (int i = 0; i < ControlTypes.Length; i++)
                if (ControlTypes[i] == type)
                    return true;
            return false;
        }

        public static bool HasTextProperty(string type)
        {
            return type == "Button" || type == "TextBox" || type == "RichTextBox" ||
                   type == "Label" || type == "LinkLabel" || type == "ToggleSwitch" ||
                   type == "ToolTip" || type == "StatusBar" || type == "GroupBox" ||
                   type == "CheckBox" || type == "RadioButton";
        }

        public static string[] GetEditableProperties(string type)
        {
            var properties = new List<string>(CommonProperties.Length + 8);
            properties.Add("Name");
            if (type == "GroupBox")
                properties.Add("Title");
            else if (HasTextProperty(type))
                properties.Add("Text");
            properties.Add("X");
            properties.Add("Y");
            properties.Add("Width");
            properties.Add("Height");
            properties.Add("Visible");
            properties.Add("ToolTipText");
            properties.AddRange(GetSpecificPropertyNames(type));
            return properties.ToArray();
        }

        public static bool IsSpecificProperty(string type, string propertyName)
        {
            string[] names = GetSpecificPropertyNames(type);
            for (int i = 0; i < names.Length; i++)
                if (names[i] == propertyName)
                    return true;
            return false;
        }

        public static void EnsureDefaults(DesignerControlDefinition definition)
        {
            string[][] defaults = GetSpecificPropertyDefaults(definition.Type);
            for (int i = 0; i < defaults.Length; i++)
                if (!definition.Properties.ContainsKey(defaults[i][0]))
                    definition.Properties.Add(defaults[i][0], defaults[i][1]);
        }

        public static void LoadResources(DesignerProject project)
        {
            for (int i = 0; i < project.Controls.Count; i++)
            {
                DesignerControlDefinition definition = project.Controls[i];
                if (definition.Type != "PictureBox")
                    continue;

                string path = Get(definition, "ImagePath");
                if (string.IsNullOrWhiteSpace(path))
                    continue;
                if (!TryLoadPicture(path, out Png? image, out string error))
                    throw new IOException(error);

                definition.CachedPicture = image;
            }
        }

        public static string GetPropertyValue(DesignerControlDefinition definition, string propertyName)
        {
            switch (propertyName)
            {
                case "Name": return definition.Name;
                case "Text":
                case "Title": return definition.Text;
                case "X": return definition.X.ToString(CultureInfo.InvariantCulture);
                case "Y": return definition.Y.ToString(CultureInfo.InvariantCulture);
                case "Width": return definition.Width.ToString(CultureInfo.InvariantCulture);
                case "Height": return definition.Height.ToString(CultureInfo.InvariantCulture);
                case "Visible": return definition.Visible ? "true" : "false";
                case "ToolTipText": return definition.ToolTipText;
                default:
                    EnsureDefaults(definition);
                    return definition.Properties.TryGetValue(propertyName, out string? value) ? value : "";
            }
        }

        public static bool TrySetProperty(
            DesignerProject project,
            DesignerControlDefinition definition,
            string propertyName,
            string value,
            out string error)
        {
            error = "";
            value ??= "";

            if (propertyName == "Name")
            {
                if (!DesignerProject.IsIdentifier(value))
                {
                    error = "Control names must be valid identifiers.";
                    return false;
                }

                for (int i = 0; i < project.Controls.Count; i++)
                {
                    DesignerControlDefinition other = project.Controls[i];
                    if (other != definition && other.Name == value)
                    {
                        error = "A control with that name already exists.";
                        return false;
                    }
                }
                definition.Name = value;
                return true;
            }

            if (propertyName == "Text" || propertyName == "Title")
            {
                definition.Text = value;
                return true;
            }

            if (propertyName == "ToolTipText")
            {
                definition.ToolTipText = value;
                return true;
            }

            if (propertyName == "Visible")
            {
                if (!bool.TryParse(value, out bool visible))
                {
                    error = "Visible must be true or false.";
                    return false;
                }
                definition.Visible = visible;
                return true;
            }

            if (propertyName == "X" || propertyName == "Y" ||
                propertyName == "Width" || propertyName == "Height")
            {
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                {
                    error = propertyName + " must be an integer.";
                    return false;
                }

                int x = propertyName == "X" ? number : definition.X;
                int y = propertyName == "Y" ? number : definition.Y;
                int width = propertyName == "Width" ? number : definition.Width;
                int height = propertyName == "Height" ? number : definition.Height;
                if (x < 0 || y < 0 || width <= 0 || height <= 0 ||
                    x + (long)width > project.Width || y + (long)height > project.Height)
                {
                    error = "The control must remain inside the form and have a positive size.";
                    return false;
                }

                definition.X = x;
                definition.Y = y;
                definition.Width = width;
                definition.Height = height;
                return true;
            }

            if (!IsSpecificProperty(definition.Type, propertyName))
            {
                error = "This property is not supported by " + definition.Type + ".";
                return false;
            }

            if (!IsValidPropertyValue(definition.Type, propertyName, value))
            {
                error = "Invalid value for " + propertyName + ".";
                return false;
            }

            EnsureDefaults(definition);
            string oldValue = definition.Properties[propertyName];
            string? selectionProperty = GetSelectionPropertyName(definition.Type);
            string oldSelectionValue = selectionProperty == null ? "" : definition.Properties[selectionProperty];
            int oldWidth = definition.Width;
            int oldHeight = definition.Height;
            definition.Properties[propertyName] = value;
            if (IsCollectionProperty(definition.Type, propertyName))
                NormalizeSelection(definition);

            if (propertyName == "Vertical" &&
                (definition.Type == "Separator" || definition.Type == "Splitter") &&
                bool.TryParse(oldValue, out bool oldOrientation) &&
                bool.TryParse(value, out bool newOrientation) &&
                oldOrientation != newOrientation)
            {
                definition.Width = oldHeight;
                definition.Height = oldWidth;
                if ((long)definition.X + definition.Width > project.Width ||
                    (long)definition.Y + definition.Height > project.Height)
                {
                    definition.Properties[propertyName] = oldValue;
                    definition.Width = oldWidth;
                    definition.Height = oldHeight;
                    error = "The rotated control would extend outside the form.";
                    return false;
                }
            }

            if (!AreRelatedPropertiesValid(definition))
            {
                definition.Properties[propertyName] = oldValue;
                if (selectionProperty != null)
                    definition.Properties[selectionProperty] = oldSelectionValue;
                definition.Width = oldWidth;
                definition.Height = oldHeight;
                error = "The selected value or range is inconsistent.";
                return false;
            }

            if (definition.Type == "PictureBox" && propertyName == "ImagePath")
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    definition.CachedPicture = null;
                }
                else if (!TryLoadPicture(value, out Png? image, out error))
                {
                    definition.Properties[propertyName] = oldValue;
                    return false;
                }
                else
                {
                    definition.CachedPicture = image;
                }
            }
            return true;
        }

        public static bool IsValidPropertyValue(string type, string propertyName, string value)
        {
            if (IsBooleanProperty(propertyName))
                return bool.TryParse(value, out _);

            if (IsIntegerProperty(type, propertyName))
            {
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer))
                    return false;
                if (propertyName == "SelectedIndex")
                    return integer >= -1;
                if (propertyName == "Step" || propertyName == "MaxLength")
                    return integer > 0;
                if (propertyName == "ViewportSize" || propertyName == "SmallChange")
                    return integer >= 0;
                if (type == "ProgressBar" && propertyName == "Value")
                    return integer >= 0 && integer <= 100;
                return true;
            }

            if (propertyName == "CornerRadius")
                return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float radius) &&
                       !float.IsNaN(radius) && !float.IsInfinity(radius) && radius >= 0;

            if (IsColorProperty(propertyName))
            {
                if (string.IsNullOrEmpty(value) && type == "GroupBox" && propertyName == "BackColor")
                    return true;
                if (!TryParseColor(value, out Color color))
                    return false;
                return type != "ColorPicker" || color.A == 255;
            }

            if (type == "PictureBox" && propertyName == "SizeMode")
                return value == "Normal" || value == "Stretch" || value == "Zoom" || value == "Center";

            if ((type == "CalendarControl" && propertyName == "SelectedDate") ||
                (type == "DatePicker" && propertyName == "Value"))
                return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _);

            return true;
        }

        public static bool AreRelatedPropertiesValid(DesignerControlDefinition definition)
        {
            EnsureDefaults(definition);
            if (definition.Type == "NumericUpDown" || definition.Type == "Slider")
            {
                int minimum = GetInt(definition, "Minimum");
                int maximum = GetInt(definition, "Maximum");
                int value = GetInt(definition, "Value");
                return minimum <= value && value <= maximum;
            }
            if (definition.Type == "ScrollBar")
                return GetInt(definition, "Maximum") >= GetInt(definition, "ViewportSize") &&
                       GetInt(definition, "Value") >= 0 &&
                       GetInt(definition, "Value") <= GetInt(definition, "Maximum") - GetInt(definition, "ViewportSize");
            string? selectionProperty = GetSelectionPropertyName(definition.Type);
            if (selectionProperty != null)
            {
                int selectedIndex = GetInt(definition, selectionProperty);
                return selectedIndex >= -1 && selectedIndex < GetSelectionCount(definition);
            }
            return true;
        }

        public static DesignerControlDefinition CreateDefinition(string type, int index, int x, int y)
        {
            int width = 150;
            int height = 36;
            string text = type;

            switch (type)
            {
                case "Button": width = 130; height = 42; text = "Button"; break;
                case "Label": width = 160; height = 30; text = "Label"; break;
                case "LinkLabel": width = 160; height = 26; text = "Link"; break;
                case "TextBox": width = 190; height = 38; break;
                case "RichTextBox": width = 220; height = 120; break;
                case "ListBox": width = 190; height = 120; break;
                case "ListView": width = 230; height = 140; break;
                case "DataGrid": width = 230; height = 140; break;
                case "TreeView": width = 210; height = 140; break;
                case "TabControl": width = 250; height = 160; break;
                case "CalendarControl": width = 280; height = 230; break;
                case "Panel": width = 220; height = 140; break;
                case "GroupBox": width = 220; height = 140; text = "Group"; break;
                case "PictureBox": width = 160; height = 120; break;
                case "Splitter": width = 8; height = 130; break;
                case "Separator": width = 170; height = 2; break;
                case "Slider": width = 180; height = 28; break;
                case "ScrollBar": width = 16; height = 130; break;
                case "ColorPicker": width = 160; height = 34; break;
                case "DatePicker": width = 180; height = 34; break;
                case "ComboBox": width = 180; height = 36; break;
                case "ToggleSwitch": width = 180; height = 34; text = "Toggle"; break;
                case "CheckBox": width = 150; height = 32; text = "Check"; break;
                case "RadioButton": width = 160; height = 32; text = "Option"; break;
                case "NumericUpDown": width = 150; height = 34; break;
                case "ProgressBar": width = 200; height = 28; break;
                case "StatusBar": width = 220; height = 26; text = "Ready"; break;
                case "ToolTip": width = 180; height = 30; text = "Tool tip"; break;
                case "MenuBar": width = 240; height = 28; break;
                case "ContextMenu": width = 170; height = 60; break;
            }

            var definition = new DesignerControlDefinition(
                type,
                type + index.ToString(CultureInfo.InvariantCulture),
                text,
                x,
                y,
                width,
                height);
            EnsureDefaults(definition);
            return definition;
        }

        public static Control CreateControl(DesignerControlDefinition definition, Window parentWindow)
        {
            EnsureDefaults(definition);
            int x = definition.X;
            int y = definition.Y;
            int width = definition.Width;
            int height = definition.Height;
            string text = definition.Text ?? "";
            Control control;

            switch (definition.Type)
            {
                case "Button": control = new Button(text, x, y, width, height); break;
                case "TextBox":
                    control = new TextBox(x, y, width, height)
                    {
                        Text = text,
                        MaxLength = GetInt(definition, "MaxLength"),
                        PasswordMode = GetBool(definition, "PasswordMode")
                    };
                    break;
                case "RichTextBox":
                    control = new RichTextBox(x, y, width, height)
                    {
                        Text = text,
                        MaxLength = GetInt(definition, "MaxLength")
                    };
                    break;
                case "Label": control = new Label(text, x, y); break;
                case "ListBox":
                    var listBox = new ListBox(x, y, width, height);
                    listBox.AddItems(SplitItems(Get(definition, "Items")));
                    int listSelection = GetInt(definition, "SelectedIndex");
                    if (listSelection >= 0) listBox.SelectIndex(listSelection);
                    control = listBox;
                    break;
                case "ListView":
                    var listView = new ListView(x, y, width, height);
                    AddItems(listView.Columns, Get(definition, "Columns"));
                    AddRows(listView, Get(definition, "Rows"));
                    int rowSelection = GetInt(definition, "SelectedIndex");
                    if (rowSelection >= 0) listView.SelectIndex(rowSelection);
                    control = listView;
                    break;
                case "TabControl":
                    var tabs = new TabControl(x, y, width, height);
                    AddItemsToTabs(tabs, Get(definition, "Tabs"));
                    tabs.SelectedIndex = Math.Clamp(GetInt(definition, "SelectedIndex"), 0, Math.Max(0, tabs.Tabs.Count - 1));
                    control = tabs;
                    break;
                case "CalendarControl":
                    var calendar = new CalendarControl(x, y, width, height);
                    calendar.SelectedDate = GetDate(definition, "SelectedDate");
                    control = calendar;
                    break;
                case "ComboBox":
                    var comboBox = new ComboBox(x, y, width);
                    comboBox.Items.AddRange(SplitItems(Get(definition, "Items")));
                    if (comboBox.Items.Count > 0)
                        comboBox.SelectedIndex = Math.Clamp(GetInt(definition, "SelectedIndex"), -1, comboBox.Items.Count - 1);
                    control = comboBox;
                    break;
                case "DatePicker":
                    var datePicker = new DatePicker(x, y, width);
                    datePicker.SetValue(GetDate(definition, "Value"));
                    control = datePicker;
                    break;
                case "LinkLabel": control = new LinkLabel(text, x, y); break;
                case "DataGrid":
                    var dataGrid = new DataGrid(x, y, width, height);
                    AddItems(dataGrid.Columns, Get(definition, "Columns"));
                    AddRows(dataGrid, Get(definition, "Rows"));
                    control = dataGrid;
                    break;
                case "Panel":
                    control = new Panel(x, y, width, height)
                    {
                        BackColor = GetColor(definition, "BackColor"),
                        BorderColor = GetColor(definition, "BorderColor"),
                        ShowBorder = GetBool(definition, "ShowBorder"),
                        CornerRadius = GetFloat(definition, "CornerRadius")
                    };
                    break;
                case "Splitter":
                    control = new Splitter(x, y, width, height, GetBool(definition, "Vertical"));
                    break;
                case "MenuBar":
                    var menuBar = new MenuBar(x, y, width, height);
                    foreach (string item in SplitItems(Get(definition, "Menus")))
                        menuBar.AddMenu(new MenuItem(item));
                    control = menuBar;
                    break;
                case "Separator":
                    var separator = new Separator(x, y, GetBool(definition, "Vertical") ? height : width,
                        GetBool(definition, "Vertical"))
                    {
                        Color = GetColor(definition, "Color")
                    };
                    control = separator;
                    break;
                case "ToggleSwitch":
                    control = new ToggleSwitch(text, x, y, width, height)
                    {
                        IsOn = GetBool(definition, "IsOn")
                    };
                    break;
                case "ScrollBar":
                    var scrollBar = new ScrollBar(x, y, width, height, GetBool(definition, "Vertical"))
                    {
                        Maximum = GetInt(definition, "Maximum"),
                        ViewportSize = GetInt(definition, "ViewportSize"),
                        SmallChange = GetInt(definition, "SmallChange")
                    };
                    scrollBar.Value = GetInt(definition, "Value");
                    control = scrollBar;
                    break;
                case "ToolTip": control = new ToolTip(text, x, y); break;
                case "PictureBox":
                    var pictureBox = new PictureBox(x, y, width, height, GetPicture(definition))
                    {
                        SizeMode = ParsePictureSizeMode(Get(definition, "SizeMode")),
                        BackColor = GetColor(definition, "BackColor"),
                        BorderColor = GetColor(definition, "BorderColor"),
                        ShowBorder = GetBool(definition, "ShowBorder"),
                        CornerRadius = GetFloat(definition, "CornerRadius")
                    };
                    control = pictureBox;
                    break;
                case "TreeView":
                    var tree = new TreeView(x, y, width, height);
                    AddTreeNodes(tree, Get(definition, "Nodes"));
                    control = tree;
                    break;
                case "StatusBar": control = new StatusBar(text, x, y, width); break;
                case "GroupBox":
                    var groupBox = new GroupBox(text, x, y, width, height)
                    {
                        BorderColor = GetColor(definition, "BorderColor"),
                        TitleColor = GetColor(definition, "TitleColor"),
                        BackColor = GetNullableColor(definition, "BackColor")
                    };
                    control = groupBox;
                    break;
                case "ProgressBar":
                    control = new ProgressBar(x, y, width, height)
                    {
                        Value = GetInt(definition, "Value"),
                        BarColor = GetColor(definition, "BarColor"),
                        BackgroundColor = GetColor(definition, "BackgroundColor")
                    };
                    break;
                case "CheckBox":
                    control = new CheckBox(text, x, y)
                    {
                        Checked = GetBool(definition, "Checked")
                    };
                    break;
                case "ColorPicker":
                    var colorPicker = new ColorPicker(x, y, width);
                    colorPicker.SetSelectedColor(GetColor(definition, "SelectedColor"));
                    control = colorPicker;
                    break;
                case "RadioButton":
                    control = new RadioButton(parentWindow, text, Get(definition, "GroupName"), x, y)
                    {
                        Checked = GetBool(definition, "Checked")
                    };
                    break;
                case "NumericUpDown":
                    var numeric = new NumericUpDown(x, y, width, height)
                    {
                        Minimum = GetInt(definition, "Minimum"),
                        Maximum = GetInt(definition, "Maximum"),
                        Step = GetInt(definition, "Step")
                    };
                    numeric.Value = GetInt(definition, "Value");
                    control = numeric;
                    break;
                case "Slider":
                    var slider = new Slider(x, y, width)
                    {
                        Minimum = GetInt(definition, "Minimum"),
                        Maximum = GetInt(definition, "Maximum")
                    };
                    slider.Value = GetInt(definition, "Value");
                    control = slider;
                    break;
                case "ContextMenu":
                    var contextMenu = new ContextMenu();
                    foreach (string item in SplitItems(Get(definition, "Items")))
                        contextMenu.AddItem(item);
                    control = contextMenu;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(definition), "Unsupported control type: " + definition.Type);
            }

            control.X = x;
            control.Y = y;
            control.Width = width;
            control.Height = height;
            control.Visible = definition.Visible;
            control.ToolTipText = definition.ToolTipText;

            if (control is Button button) button.Text = text;
            else if (control is TextBox textBox) textBox.Text = text;
            else if (control is RichTextBox richTextBox) richTextBox.Text = text;
            else if (control is Label label) label.Text = text;
            else if (control is LinkLabel linkLabel) linkLabel.Text = text;
            else if (control is ToggleSwitch toggleSwitch) toggleSwitch.Text = text;
            else if (control is ToolTip toolTip) toolTip.Text = text;
            else if (control is StatusBar statusBar) statusBar.Text = text;
            else if (control is GroupBox groupBox) groupBox.Title = text;
            else if (control is CheckBox checkBox) checkBox.Text = text;
            else if (control is RadioButton radioButton) radioButton.Text = text;

            return control;
        }

        private static string[] GetSpecificPropertyNames(string type)
        {
            switch (type)
            {
                case "TextBox": return new[] { "MaxLength", "PasswordMode" };
                case "RichTextBox": return new[] { "MaxLength" };
                case "ListBox": return new[] { "Items", "SelectedIndex" };
                case "ListView": return new[] { "Columns", "Rows", "SelectedIndex" };
                case "TabControl": return new[] { "Tabs", "SelectedIndex" };
                case "CalendarControl": return new[] { "SelectedDate" };
                case "ComboBox": return new[] { "Items", "SelectedIndex" };
                case "DatePicker": return new[] { "Value" };
                case "DataGrid": return new[] { "Columns", "Rows" };
                case "Panel": return new[] { "BackColor", "BorderColor", "ShowBorder", "CornerRadius" };
                case "Splitter": return new[] { "Vertical" };
                case "MenuBar": return new[] { "Menus" };
                case "Separator": return new[] { "Vertical", "Color" };
                case "ToggleSwitch": return new[] { "IsOn" };
                case "ScrollBar": return new[] { "Vertical", "Maximum", "ViewportSize", "SmallChange", "Value" };
                case "PictureBox":
                    return new[] { "ImagePath", "SizeMode", "BackColor", "BorderColor", "ShowBorder", "CornerRadius" };
                case "TreeView": return new[] { "Nodes" };
                case "GroupBox": return new[] { "BackColor", "BorderColor", "TitleColor" };
                case "ProgressBar": return new[] { "Value", "BarColor", "BackgroundColor" };
                case "CheckBox": return new[] { "Checked" };
                case "ColorPicker": return new[] { "SelectedColor" };
                case "RadioButton": return new[] { "GroupName", "Checked" };
                case "NumericUpDown": return new[] { "Minimum", "Maximum", "Step", "Value" };
                case "Slider": return new[] { "Minimum", "Maximum", "Value" };
                case "ContextMenu": return new[] { "Items" };
                default: return Array.Empty<string>();
            }
        }

        private static string[][] GetSpecificPropertyDefaults(string type)
        {
            switch (type)
            {
                case "TextBox": return new[] { new[] { "MaxLength", "30" }, new[] { "PasswordMode", "false" } };
                case "RichTextBox": return new[] { new[] { "MaxLength", "2000" } };
                case "ListBox": return new[] { new[] { "Items", "Item 1;Item 2;Item 3" }, new[] { "SelectedIndex", "-1" } };
                case "ListView":
                    return new[] { new[] { "Columns", "Name" }, new[] { "Rows", "Item 1;Item 2" },
                        new[] { "SelectedIndex", "-1" } };
                case "TabControl": return new[] { new[] { "Tabs", "Page 1;Page 2" }, new[] { "SelectedIndex", "0" } };
                case "CalendarControl": return new[] { new[] { "SelectedDate", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) } };
                case "ComboBox": return new[] { new[] { "Items", "Item 1;Item 2;Item 3" }, new[] { "SelectedIndex", "0" } };
                case "DatePicker": return new[] { new[] { "Value", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) } };
                case "DataGrid": return new[] { new[] { "Columns", "Name" }, new[] { "Rows", "Item 1" } };
                case "Panel":
                    return new[] { new[] { "BackColor", "#FF2A2A2F" }, new[] { "BorderColor", "#FF55555E" },
                        new[] { "ShowBorder", "true" }, new[] { "CornerRadius", "8" } };
                case "Splitter": return new[] { new[] { "Vertical", "true" } };
                case "MenuBar": return new[] { new[] { "Menus", "Menu" } };
                case "Separator": return new[] { new[] { "Vertical", "false" }, new[] { "Color", "#FF4E4E5A" } };
                case "ToggleSwitch": return new[] { new[] { "IsOn", "false" } };
                case "ScrollBar":
                    return new[] { new[] { "Vertical", "true" }, new[] { "Maximum", "100" },
                        new[] { "ViewportSize", "20" }, new[] { "SmallChange", "1" }, new[] { "Value", "0" } };
                case "PictureBox":
                    return new[] { new[] { "ImagePath", "" }, new[] { "SizeMode", "Zoom" },
                        new[] { "BackColor", "#FF2A2A2F" }, new[] { "BorderColor", "#FF55555E" },
                        new[] { "ShowBorder", "true" }, new[] { "CornerRadius", "8" } };
                case "TreeView": return new[] { new[] { "Nodes", "Root;1:Child" } };
                case "GroupBox":
                    return new[] { new[] { "BackColor", "" }, new[] { "BorderColor", "#FF55555E" },
                        new[] { "TitleColor", "#FFF6F5F4" } };
                case "ProgressBar":
                    return new[] { new[] { "Value", "65" }, new[] { "BarColor", "#FF3584E4" },
                        new[] { "BackgroundColor", "#FF303034" } };
                case "CheckBox": return new[] { new[] { "Checked", "false" } };
                case "ColorPicker": return new[] { new[] { "SelectedColor", "#FF4FA8F5" } };
                case "RadioButton": return new[] { new[] { "GroupName", "DesignerGroup" }, new[] { "Checked", "false" } };
                case "NumericUpDown":
                    return new[] { new[] { "Minimum", "0" }, new[] { "Maximum", "100" },
                        new[] { "Step", "1" }, new[] { "Value", "0" } };
                case "Slider":
                    return new[] { new[] { "Minimum", "0" }, new[] { "Maximum", "100" }, new[] { "Value", "50" } };
                case "ContextMenu": return new[] { new[] { "Items", "Item" } };
                default: return Array.Empty<string[]>();
            }
        }

        private static bool IsBooleanProperty(string name) =>
            name == "PasswordMode" || name == "ShowBorder" || name == "Vertical" ||
            name == "IsOn" || name == "Checked";

        private static bool IsCollectionProperty(string type, string propertyName) =>
            (type == "ListBox" || type == "ComboBox") && propertyName == "Items" ||
            type == "ListView" && propertyName == "Rows" ||
            type == "TabControl" && propertyName == "Tabs";

        private static string? GetSelectionPropertyName(string type) =>
            type == "ListBox" || type == "ComboBox" || type == "ListView" || type == "TabControl"
                ? "SelectedIndex"
                : null;

        private static int GetSelectionCount(DesignerControlDefinition definition)
        {
            string propertyName = definition.Type switch
            {
                "ListBox" or "ComboBox" => "Items",
                "ListView" => "Rows",
                "TabControl" => "Tabs",
                _ => ""
            };
            return SplitItems(Get(definition, propertyName)).Length;
        }

        private static void NormalizeSelection(DesignerControlDefinition definition)
        {
            string? selectionProperty = GetSelectionPropertyName(definition.Type);
            if (selectionProperty == null)
                return;

            int count = GetSelectionCount(definition);
            int selectedIndex = GetInt(definition, selectionProperty);
            if (selectedIndex >= count)
                definition.Properties[selectionProperty] = (count - 1).ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsIntegerProperty(string type, string name)
        {
            if (name == "SelectedIndex" || name == "Maximum" || name == "ViewportSize" ||
                name == "SmallChange" || name == "Minimum" || name == "Step" || name == "MaxLength")
                return true;
            return name == "Value" &&
                   (type == "ScrollBar" || type == "ProgressBar" || type == "NumericUpDown" || type == "Slider");
        }

        private static bool IsColorProperty(string name) =>
            name == "Color" || name == "SelectedColor" || name == "BarColor" ||
            name == "BackgroundColor" || name == "BorderColor" || name == "TitleColor" ||
            name == "BackColor";

        private static bool TryParseColor(string value, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrEmpty(value) || value[0] != '#')
                return false;

            string digits = value.Substring(1);
            if (digits.Length == 6 &&
                uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                color = Color.FromArgb(255, (int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF));
                return true;
            }
            if (digits.Length == 8 &&
                uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
            {
                color = Color.FromArgb((int)((argb >> 24) & 0xFF), (int)((argb >> 16) & 0xFF),
                    (int)((argb >> 8) & 0xFF), (int)(argb & 0xFF));
                return true;
            }
            return false;
        }

        private static string Get(DesignerControlDefinition definition, string key) =>
            definition.Properties.TryGetValue(key, out string? value) ? value : "";

        private static int GetInt(DesignerControlDefinition definition, string key) =>
            int.TryParse(Get(definition, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : 0;

        private static bool GetBool(DesignerControlDefinition definition, string key) =>
            bool.TryParse(Get(definition, key), out bool result) && result;

        private static float GetFloat(DesignerControlDefinition definition, string key) =>
            float.TryParse(Get(definition, key), NumberStyles.Float, CultureInfo.InvariantCulture, out float result) ? result : 0;

        private static Color GetColor(DesignerControlDefinition definition, string key) =>
            TryParseColor(Get(definition, key), out Color color) ? color : Color.Empty;

        private static Color? GetNullableColor(DesignerControlDefinition definition, string key) =>
            string.IsNullOrEmpty(Get(definition, key)) ? null : GetColor(definition, key);

        private static DateTime GetDate(DesignerControlDefinition definition, string key) =>
            DateTime.TryParseExact(Get(definition, key), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime value) ? value : DateTime.Today;

        private static PictureBoxSizeMode ParsePictureSizeMode(string value)
        {
            return value switch
            {
                "Normal" => PictureBoxSizeMode.Normal,
                "Stretch" => PictureBoxSizeMode.Stretch,
                "Center" => PictureBoxSizeMode.Center,
                _ => PictureBoxSizeMode.Zoom
            };
        }

        private static Png? GetPicture(DesignerControlDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(Get(definition, "ImagePath")))
                return null;
            if (definition.CachedPicture != null)
                return definition.CachedPicture;

            string path = Get(definition, "ImagePath");
            byte[] data = FileSystemManager.ReadBytes(path);
            using var stream = new MemoryStream(data);
            definition.CachedPicture = new Png(stream);
            return definition.CachedPicture;
        }

        private static bool TryLoadPicture(string path, out Png? image, out string error)
        {
            image = null;
            error = "";
            try
            {
                byte[] data = FileSystemManager.ReadBytes(path);
                using var stream = new MemoryStream(data);
                image = new Png(stream);
                return true;
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is FormatException ||
                exception is ArgumentException ||
                exception is NotSupportedException)
            {
                error = "Could not load picture: " + exception.Message;
                return false;
            }
        }

        private static string[] SplitItems(string value)
        {
            string[] raw = value.Split(';', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < raw.Length; i++)
                raw[i] = raw[i].Trim();
            return raw;
        }

        private static void AddItems(List<string> destination, string value)
        {
            destination.AddRange(SplitItems(value));
        }

        private static void AddRows(ListView destination, string value)
        {
            string[] rows = SplitItems(value);
            for (int i = 0; i < rows.Length; i++)
                destination.AddRow(rows[i].Split(','));
        }

        private static void AddRows(DataGrid destination, string value)
        {
            string[] rows = SplitItems(value);
            for (int i = 0; i < rows.Length; i++)
                destination.AddRow(rows[i].Split(','));
        }

        private static void AddItemsToTabs(TabControl destination, string value)
        {
            foreach (string title in SplitItems(value))
                destination.AddTab(title, false);
        }

        private static void AddTreeNodes(TreeView destination, string value)
        {
            string[] nodes = SplitItems(value);
            for (int i = 0; i < nodes.Length; i++)
            {
                string text = nodes[i];
                int colon = text.IndexOf(':');
                if (colon > 0 &&
                    int.TryParse(text.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out int depth))
                {
                    destination.AddNode(text.Substring(colon + 1), Math.Clamp(depth, 0, 16));
                }
                else
                {
                    destination.AddNode(text);
                }
            }
        }
    }
}
