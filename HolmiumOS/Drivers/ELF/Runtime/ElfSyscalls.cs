using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class ElfSyscalls
{
    private static Stream? _stdin;
    private static Stream? _stdout;
    private static Exception? _error;

    public static Exception? LastError => _error;
    private static bool _exitRequested;
    private static int _exitCode;
    public static bool ExitRequested => _exitRequested;
    public static int ExitCode => _exitCode;
    public static void Begin(Stream stdin, Stream stdout)
    {
        if (_stdout != null)
            throw new InvalidOperationException("An ELF is already running.");

        _stdin = stdin ?? throw new ArgumentNullException(nameof(stdin));
        _stdout = stdout ?? throw new ArgumentNullException(nameof(stdout));
        _error = null;
        _exitRequested = false;
        _exitCode = 0;
    }

    public static void End()
    {
        _stdin = null;
        _stdout = null;
    }

    public static void** CreateApiTable()
    {
        void** table = (void**)NativeMemory.Alloc((nuint)(3 * sizeof(void*)));

        if (table == null)
            throw new OutOfMemoryException();

        table[0] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, void>)&Write;
        table[1] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, nuint>)&Read;
        table[2] = (void*)(delegate* unmanaged[Cdecl]<int, void>)&Exit;

        return table;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void Write(byte* data, nuint length)
    {
        try
        {
            if (data == null || length > int.MaxValue)
                return;

            Stream? output = _stdout;

            if (output == null)
                return;

            output.Write(new ReadOnlySpan<byte>(data, (int)length));
            output.Flush();
        }
        catch (Exception ex)
        {
            _error = ex;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static nuint Read(byte* buffer, nuint capacity)
    {
        try
        {
            if (buffer == null || capacity == 0 || capacity > int.MaxValue)
                return 0;

            Stream? input = _stdin;

            if (input == null)
                return 0;

            return (nuint)input.Read(new Span<byte>(buffer, (int)capacity));
        }
        catch (Exception ex)
        {
            _error = ex;
            return 0;
        }
    }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void Exit(int code)
    {
        _exitCode = code;
        _exitRequested = true;
    }
}