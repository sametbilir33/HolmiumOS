using System.Text;
using HolmiumOS.GUI;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class GuiCalls
{
    private sealed class ElfGuiApp : AppBase
    {
        public ElfGuiApp(string title) : base(title) { }
        public override void Load() { }
    }

    private static readonly Dictionary<int, ElfGuiApp> Apps = new();
    private static int _nextHandle = 1;

    public static void Begin()
    {
        Apps.Clear();
        _nextHandle = 1;
    }

    public static void End()
    {
        while (Apps.Count > 0)
        {
            int handle = 0;
            ElfGuiApp? app = null;

            foreach (var item in Apps)
            {
                handle = item.Key;
                app = item.Value;
                break;
            }

            Apps.Remove(handle);

            if (app != null && WindowManager.GetWindows().Contains(app.Window))
                WindowManager.Remove(app.Window);
        }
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

            int handle = _nextHandle++;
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
        return 0;
    }

    [global::System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = new[] { typeof(global::System.Runtime.CompilerServices.CallConvCdecl) })]
    public static int WindowHide(int handle)
    {
        ElfGuiApp? app = GetApp(handle);
        if (app == null) return -1;

        WindowManager.Minimize(app.Window);
        return 0;
    }
}