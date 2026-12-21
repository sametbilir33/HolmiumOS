using System.Text;
using HolmiumOS.GUI;
using HolmiumOS.GUI.Controls;
using System.Collections.Concurrent;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class GuiCalls
{
    private sealed class ElfGuiApp : AppBase
    {
        public int Handle { get; set; }

        public ElfGuiApp(string title) : base(title) { }

        public override void Load() { }

        public override void Close()
        {
            OnAppClosed(this);
        }
    }

    private sealed class GuiControlEntry
    {
        public int WindowHandle;
        public Control Control = null!;
    }
    public struct GuiEvent
    {
        public int Type;
        public int WindowHandle;
        public int ControlHandle;
        public int Value;
    }

    private static readonly ConcurrentQueue<GuiEvent> Events = new();

    private static readonly Dictionary<int, ElfGuiApp> Apps = new();
    private static readonly Dictionary<int, GuiControlEntry> Controls = new();
    private static int _nextWindowHandle = 1;
    private static int _nextControlHandle = 1;

    public const int ControlLabel = 1;
    public const int ControlButton = 2;
    public const int ControlTextBox = 3;
    public const int ControlCheckBox = 4;
    public const int ControlRadioButton = 5;
    public const int ControlToggleSwitch = 6;
    public const int ControlProgressBar = 7;
    public const int ControlSeparator = 8;
    public const int ControlSlider = 9;
    public const int ControlComboBox = 10;
    public const int ControlListBox = 11;
    public const int ControlNumericUpDown = 12;
    public const int ControlStatusBar = 13;
    public const int ControlLinkLabel = 14;
    public const int ControlDataGrid = 15;
    public const int ControlListView = 16;
    public const int ControlScrollBar = 17;

    public static void Begin() { }

    public static void End() { }

    private static void OnAppClosed(ElfGuiApp app)
    {
        int handle = -1;

        foreach (var item in Apps)
        {
            if (ReferenceEquals(item.Value, app))
            {
                handle = item.Key;
                break;
            }
        }

        if (handle < 0)
            return;

        RemoveControlsForWindow(handle);
        Apps.Remove(handle);
    }

    private static string ReadString(byte* value)
    {
        if (value == null) return string.Empty;

        int length = 0;
        while (length < 4096 && value[length] != 0) length++;

        return Encoding.UTF8.GetString(new ReadOnlySpan<byte>(value, length));
    }

    private static ElfGuiApp? GetApp(int handle)
    {
        return Apps.TryGetValue(handle, out ElfGuiApp? app) ? app : null;
    }

    private static GuiControlEntry? GetControl(int handle)
    {
        return Controls.TryGetValue(handle, out GuiControlEntry? entry) ? entry : null;
    }

    private static void RemoveControlsForWindow(int windowHandle)
    {
        List<int> remove = new();

        foreach (var item in Controls)
            if (item.Value.WindowHandle == windowHandle)
                remove.Add(item.Key);

        foreach (int handle in remove)
            Controls.Remove(handle);
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowCreate(byte* title, int x, int y, int width, int height)
    {
        if (width < 160 || height < 120) return -1;

        try
        {
            string name = ReadString(title);
            if (string.IsNullOrWhiteSpace(name)) name = "ELF Application";

            ElfGuiApp app = new(name);
            AppManager.Run(app, x, y);
            app.Window.X = x;
            app.Window.Y = y;
            app.Window.SetSize(width, height);

            int handle = _nextWindowHandle++;
            app.Handle = handle;
            Apps.Add(handle, app);
            Init.MarkSceneDirty();
            return handle;
        }
        catch
        {
            return -1;
        }
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowDestroy(int handle)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null) return -1;

        RemoveControlsForWindow(handle);
        Apps.Remove(handle);

        if (WindowManager.GetWindows().Contains(app.Window))
            WindowManager.Remove(app.Window);

        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowSetTitle(int handle, byte* title)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null || title == null) return -1;

        app.Window.Title = ReadString(title);
        app.Window.UpdateSize();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowSetSize(int handle, int width, int height)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null || width < 160 || height < 120) return -1;

        app.Window.SetSize(width, height);
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowSetPosition(int handle, int x, int y)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null) return -1;

        app.Window.X = Math.Max(0, x);
        app.Window.Y = Math.Max(0, y);
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowShow(int handle)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null) return -1;

        WindowManager.Restore(app.Window);
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowHide(int handle)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null) return -1;

        WindowManager.Minimize(app.Window);
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetRange(int handle, int minimum, int maximum)
    {
        if (minimum > maximum) return -1;
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        switch (entry.Control)
        {
            case Slider slider:
                slider.Minimum = minimum;
                slider.Maximum = maximum;
                slider.Value = slider.Value;
                break;
            case NumericUpDown numeric:
                numeric.Minimum = minimum;
                numeric.Maximum = maximum;
                break;
            default:
                return -1;
        }
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetStep(int handle, int step)
    {
        if (step <= 0) return -1;
        GuiControlEntry? entry = GetControl(handle);
        if (entry?.Control is not NumericUpDown numeric) return -1;
        numeric.Step = step;
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlAddItem(int handle, byte* text)
    {
        if (text == null) return -1;
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        string value = ReadString(text);
        switch (entry.Control)
        {
            case ComboBox combo:
                combo.Items.Add(value);
                combo.Invalidate();
                break;
            case ListBox list:
                list.AddItem(value);
                list.Invalidate();
                break;
            case DataGrid grid: grid.AddRow(value); break;
            case ListView listView: listView.AddRow(value); break;
            default:
                return -1;
        }
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlClearItems(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        switch (entry.Control)
        {
            case ComboBox combo:
                combo.Items.Clear();
                combo.SelectedIndex = -1;
                combo.CloseDropdown();
                break;
            case ListBox list:
                list.Clear();
                break;
            case DataGrid grid: grid.Rows.Clear(); break;
            case ListView listView: listView.Clear(); break;
            default:
                return -1;
        }
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlRemoveItem(int handle, int index)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        switch (entry.Control)
        {
            case ComboBox combo:
                if (index < 0 || index >= combo.Items.Count) return -1;
                combo.Items.RemoveAt(index);
                if (combo.SelectedIndex >= combo.Items.Count) combo.SelectedIndex = combo.Items.Count - 1;
                break;
            case ListBox list:
                if (index < 0 || index >= list.Items.Count) return -1;
                list.RemoveAt(index);
                break;
            default:
                return -1;
        }
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetSelectedIndex(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        return entry?.Control switch
        {
            ComboBox combo => combo.SelectedIndex,
            ListBox list => list.SelectedIndex,
            DataGrid grid => grid.SelectedRow,
            ListView listView => listView.SelectedIndex,
            _ => -1
        };
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetSelectedIndex(int handle, int index)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        switch (entry.Control)
        {
            case ComboBox combo:
                if (index < 0 || index >= combo.Items.Count) return -1;
                combo.SelectedIndex = index;
                break;
            case ListBox list:
                if (index < 0 || index >= list.Items.Count) return -1;
                list.SelectIndex(index);
                break;
            case ListView listView:
                listView.SelectIndex(index);
                break;
            default:
                return -1;
        }
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlCreate(int windowHandle, int type, int x, int y, int width, int height, byte* text)
    {
        ElfGuiApp? app = GetApp(windowHandle);
        if (app == null || width <= 0 || height <= 0) return -1;

        try
        {
            string value = ReadString(text);
            Control? control = type switch
            {
                ControlLabel => new Label(value, x, y),
                ControlButton => new Button(value, x, y, width, height),
                ControlTextBox => new TextBox(x, y, width, height),
                ControlCheckBox => new CheckBox(value, x, y),
                ControlRadioButton => new RadioButton(app.Window, value, "DefaultGroup", x, y),
                ControlToggleSwitch => new ToggleSwitch(value, x, y, width, height),
                ControlProgressBar => new ProgressBar(x, y, width, height),
                ControlSeparator => new Separator(x, y, width),
                ControlSlider => new Slider(x, y, width),
                ControlComboBox => new ComboBox(x, y, width),
                ControlListBox => new ListBox(x, y, width, height),
                ControlNumericUpDown => new NumericUpDown(x, y, width, height),
                ControlStatusBar => new StatusBar(value, x, y, width),
                ControlLinkLabel => new LinkLabel(value, x, y),
                ControlDataGrid => new DataGrid(x, y, width, height),
                ControlListView => new ListView(x, y, width, height),
                ControlScrollBar => new ScrollBar(x, y, width, height),
                _ => null
            };

            if (control == null) return -1;

            control.X = x;
            control.Y = y;
            control.Width = width;
            control.Height = type == ControlSeparator ? 1 : height;

            app.Window.AddControl(control);

            int handle = _nextControlHandle++;
            Controls.Add(handle, new GuiControlEntry { WindowHandle = windowHandle, Control = control });
            if (control is Slider slider) slider.OnValueChanged = value => Events.Enqueue(new GuiEvent { Type = 2, WindowHandle = windowHandle, ControlHandle = handle, Value = value });
            if (control is NumericUpDown numeric) numeric.ValueChanged = value => Events.Enqueue(new GuiEvent { Type = 2, WindowHandle = windowHandle, ControlHandle = handle, Value = value });
            if (control is ComboBox combo) combo.OnSelectedIndexChanged = value => Events.Enqueue(new GuiEvent { Type = 2, WindowHandle = windowHandle, ControlHandle = handle, Value = combo.Items.IndexOf(value) });
            if (control is ListBox list) list.OnSelectedIndexChanged = (index, value) => Events.Enqueue(new GuiEvent { Type = 2, WindowHandle = windowHandle, ControlHandle = handle, Value = index });
            control.Clicked = () => Events.Enqueue(new GuiEvent { Type = 1, WindowHandle = windowHandle, ControlHandle = handle, Value = GetControlValue(control) });

            Init.MarkSceneDirty();
            return handle;
        }
        catch
        {
            return -1;
        }
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlDestroy(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        ElfGuiApp? app = GetApp(entry.WindowHandle);
        if (app == null) return -1;

        app.Window.Controls.Remove(entry.Control);
        Controls.Remove(handle);
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetText(int handle, byte* text)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null || text == null) return -1;

        string value = ReadString(text);

        switch (entry.Control)
        {
            case Label label: label.Text = value; break;
            case Button button: button.Text = value; break;
            case TextBox textBox: textBox.Text = value; break;
            case CheckBox checkBox: checkBox.Text = value; break;
            case RadioButton radioButton: radioButton.Text = value; break;
            case ToggleSwitch toggleSwitch: toggleSwitch.Text = value; break;
            case StatusBar statusBar: statusBar.Text = value; break;
            case LinkLabel linkLabel: linkLabel.Text = value; break;
            default: return -1;
        }

        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetText(int handle, byte* buffer, nuint capacity)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        string value = entry.Control switch
        {
            Label label => label.Text,
            Button button => button.Text,
            TextBox textBox => textBox.Text,
            CheckBox checkBox => checkBox.Text,
            RadioButton radioButton => radioButton.Text,
            ToggleSwitch toggleSwitch => toggleSwitch.Text,
            StatusBar statusBar => statusBar.Text,
            LinkLabel linkLabel => linkLabel.Text,
            _ => string.Empty
        };

        byte[] bytes = Encoding.UTF8.GetBytes(value);
        if (buffer != null && capacity > 0)
        {
            nuint maxCopy = capacity - 1;
            if (maxCopy > (nuint)bytes.Length) maxCopy = (nuint)bytes.Length;
            if (maxCopy > (nuint)int.MaxValue) maxCopy = (nuint)int.MaxValue;

            int count = (int)maxCopy;
            bytes.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
            buffer[count] = 0;
        }

        return bytes.Length;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetValue(int handle, int value)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        switch (entry.Control)
        {
            case TextBox textBox:
                textBox.Text = value.ToString();
                break;
            case CheckBox checkBox:
                checkBox.Checked = value != 0;
                break;
            case RadioButton radioButton:
                radioButton.Checked = value != 0;
                break;
            case ToggleSwitch toggleSwitch:
                toggleSwitch.IsOn = value != 0;
                break;
            case ProgressBar progressBar:
                progressBar.Value = value;
                break;
            case Slider slider: slider.Value = value; break;
            case NumericUpDown numeric: numeric.Value = value; break;
            case ComboBox combo when value >= 0 && value < combo.Items.Count: combo.SelectedIndex = value; break;
            case ListBox list when value >= 0 && value < list.Items.Count: list.SelectIndex(value); break;
            case ScrollBar scrollBar: scrollBar.Value = value; break;
            default:
                return -1;
        }

        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetValue(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        return GetControlValue(entry.Control);
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetEnabled(int handle, int enabled)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        entry.Control.Enabled = enabled != 0;
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetVisible(int handle, int visible)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        entry.Control.Visible = visible != 0;
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }


    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetBounds(int handle, int* bounds)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null || bounds == null) return -1;
        bounds[0] = entry.Control.X;
        bounds[1] = entry.Control.Y;
        bounds[2] = entry.Control.Width;
        bounds[3] = entry.Control.Height;
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetEnabled(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        return entry == null ? -1 : entry.Control.Enabled ? 1 : 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetVisible(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        return entry == null ? -1 : entry.Control.Visible ? 1 : 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetFocused(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        return entry == null ? -1 : entry.Control.Focused ? 1 : 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetToolTip(int handle, byte* text)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null || text == null) return -1;
        entry.Control.ToolTipText = ReadString(text);
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlGetToolTip(int handle, byte* buffer, nuint capacity)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;
        byte[] bytes = Encoding.UTF8.GetBytes(entry.Control.ToolTipText ?? string.Empty);
        if (buffer != null && capacity > 0)
        {
            int count = (int)Math.Min((nuint)bytes.Length, Math.Min(capacity - 1, (nuint)int.MaxValue));
            bytes.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
            buffer[count] = 0;
        }
        return bytes.Length;
    }


    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlSetBounds(int handle, int x, int y, int width, int height)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null || width <= 0 || height <= 0) return -1;

        entry.Control.X = x;
        entry.Control.Y = y;
        entry.Control.Width = width;
        entry.Control.Height = entry.Control is Separator ? 1 : height;
        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int ControlInvalidate(int handle)
    {
        GuiControlEntry? entry = GetControl(handle);
        if (entry == null) return -1;

        entry.Control.Invalidate();
        Init.MarkSceneDirty();
        return 0;
    }
    private static int GetControlValue(Control control)
    {
        return control switch
        {
            TextBox textBox when int.TryParse(textBox.Text, out int value) => value,
            CheckBox checkBox => checkBox.Checked ? 1 : 0,
            RadioButton radioButton => radioButton.Checked ? 1 : 0,
            ToggleSwitch toggleSwitch => toggleSwitch.IsOn ? 1 : 0,
            ProgressBar progressBar => progressBar.Value,
            Slider slider => slider.Value,
            NumericUpDown numeric => numeric.Value,
            ComboBox combo => combo.SelectedIndex,
            ListBox list => list.SelectedIndex,
            ScrollBar scrollBar => scrollBar.Value,
            _ => 0
        };
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int PollEvent(GuiEvent* guiEvent)
    {
        if (guiEvent == null) return -1;
        if (!Events.TryDequeue(out GuiEvent nextEvent)) return 0;
        *guiEvent = nextEvent;
        return 1;
    }
}