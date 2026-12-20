using HolmiumOS.Drivers.ELF.Loading;

namespace HolmiumOS.Drivers.ELF.Execution;

public static class ElfExecutor
{
    public static int Execute(ElfMemory memory, Stream stdin, Stream stdout, Stream stderr, string workingDirectory)
    {
        using ElfProcess process = new(0, memory, stdin, stdout, stderr, workingDirectory);
        return process.Start(false);
    }
}