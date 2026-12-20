using HolmiumOS.Drivers.ELF.Core;
using HolmiumOS.Drivers.ELF.Validation;
using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Execution;
using HolmiumOS.Drivers.ELF.Integration;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static class ElfRuntime
{
    private static ElfMemory LoadMemory(string path, string workingDirectory)
    {
        byte[] data = ElfFileSystem.ReadAllBytes(path, workingDirectory);
        ElfImage image = ElfImage.Parse(data);
        ElfValidator.Validate(image);
        return ElfLoader.Load(image);
    }

    public static int Run(string path, string workingDirectory, Stream stdin, Stream stdout, Stream stderr)
    {
        ElfMemory memory = LoadMemory(path, workingDirectory);
        return ElfExecutor.Execute(memory, stdin, stdout, stderr, workingDirectory);
    }

    public static int StartResident(string path, string workingDirectory, Stream stdin, Stream stdout, Stream stderr)
    {
        ElfMemory memory = LoadMemory(path, workingDirectory);

        try
        {
            return ElfProcessManager.StartResident(memory, stdin, stdout, stderr, workingDirectory);
        }
        catch
        {
            memory.Dispose();
            throw;
        }
    }
}