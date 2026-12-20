using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class ElfSyscalls
{
    private static Stream? _stdout;
    private static Exception? _error;

    public static Exception? LastError => _error;

    public static void Begin(Stream stdout)
    {
        if (_stdout != null)
            throw new InvalidOperationException("An ELF is already running.");

        _stdout = stdout;
        _error = null;
    }

    public static void End()
    {
        _stdout = null;
    }

    public static void** CreateApiTable()
    {
        void** table = (void**)NativeMemory.Alloc((nuint)sizeof(void*));

        if (table == null)
            throw new OutOfMemoryException();

        table[0] = (void*)(delegate* unmanaged[Cdecl]<byte*, nuint, void>)&Write;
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
}