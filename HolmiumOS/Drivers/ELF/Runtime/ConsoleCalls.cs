using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class ConsoleCalls
{
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static void Write(byte* data, nuint length)
    {
        if (data == null || length > int.MaxValue) return;
        FilesystemCalls.WriteManaged(1, data, length);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nuint Read(byte* buffer, nuint capacity)
    {
        if (buffer == null || capacity > int.MaxValue) return 0;
        nint result = FilesystemCalls.ReadManaged(0, buffer, capacity);
        return result < 0 ? 0 : (nuint)result;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static void Exit(int code)
    {
        FilesystemCalls.RequestExit(code);
    }
    
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static void Error(byte* data, nuint length)
    {
        if (data == null || length > int.MaxValue) return;
        FilesystemCalls.WriteManaged(2, data, length);
    }
}