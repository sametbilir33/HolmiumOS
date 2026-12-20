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