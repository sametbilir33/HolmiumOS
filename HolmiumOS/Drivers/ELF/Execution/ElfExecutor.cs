using System.Runtime.InteropServices;
using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Runtime;

namespace HolmiumOS.Drivers.ELF.Execution;

public static unsafe class ElfExecutor
{
    private static ElfMemory? _activeImage;

    public static int Execute(ElfMemory memory, Stream stdin, Stream stdout, string workingDirectory = "/")
    {
        if (_activeImage != null) throw new InvalidOperationException("Nested ELF execution is not supported.");

        void** api = ElfSyscalls.CreateApiTable();

        try
        {
            _activeImage = memory;
            ElfSyscalls.Begin(stdin, stdout, workingDirectory);
            var entry = (delegate* unmanaged[Cdecl]<void**, int>)memory.EntryPoint;
            int result = entry(api);
            return ElfSyscalls.ExitRequested ? ElfSyscalls.ExitCode : result;
        }
        finally
        {
            ElfSyscalls.End();
            _activeImage = null;
            NativeMemory.Free(api);
        }
    }
}