using HolmiumOS.System;

namespace HolmiumOS.Drivers.ELF.Integration;

public static class ElfFileSystem
{
    public static byte[] ReadAllBytes(string path, string workingDirectory)
    {
        using Stream stream = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read, workingDirectory);
        using MemoryStream memory = new();

        stream.CopyTo(memory);

        return memory.ToArray();
    }
}