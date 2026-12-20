
using HolmiumOS.Drivers.ELF.Core;
using HolmiumOS.Drivers.ELF.Validation;
using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Execution;
using HolmiumOS.Drivers.ELF.Integration;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static class ElfRuntime
{
    public static int Run(string path, string workingDirectory, Stream stdin, Stream stdout, Stream stderr)
    {
        byte[] data = ElfFileSystem.ReadAllBytes(path, workingDirectory);
        ElfImage image = ElfImage.Parse(data);
        ElfValidator.Validate(image);
        using ElfMemory memory = ElfLoader.Load(image);
        return ElfExecutor.Execute(memory, stdin, stdout, stderr, workingDirectory);
    }
}