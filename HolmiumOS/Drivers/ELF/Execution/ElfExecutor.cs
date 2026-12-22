using HolmiumOS.Terminal;
using HolmiumOS.Drivers.ELF.Loading;

namespace HolmiumOS.Drivers.ELF.Execution;

public static class ElfExecutor
{
    public static int Execute(ElfMemory memory, Stream stdin, Stream stdout, Stream stderr, string workingDirectory, EnvironmentVariables environmentVariables)
    {
        using ElfProcess process = new(0, memory, stdin, stdout, stderr, workingDirectory, environmentVariables);
        return process.Start();
    }
}