using HolmiumOS.Drivers.ELF.Core;

namespace HolmiumOS.Drivers.ELF.Loading;

public static class ElfLoader
{
    private const ulong MaxImageSize = 64 * 1024 * 1024;

    public static ElfMemory Load(ElfImage image)
    {
        ulong min = ulong.MaxValue;
        ulong max = 0;

        foreach (var ph in image.ProgramHeaders)
        {
            if (ph.Type != ElfProgramHeader.PT_LOAD)
                continue;

            min = Math.Min(min, ph.VirtualAddress);
            max = Math.Max(max, checked(ph.VirtualAddress + ph.MemorySize));
        }

        if (max <= min || max - min > MaxImageSize)
            throw new InvalidDataException("Invalid ELF memory range.");

        int size = checked((int)(max - min));
        ulong entryOffset = image.Header.Entry - min;

        var memory = new ElfMemory(size, min, entryOffset);

        try
        {
            foreach (var ph in image.ProgramHeaders)
            {
                if (ph.Type != ElfProgramHeader.PT_LOAD)
                    continue;

                int destination = checked((int)(ph.VirtualAddress - min));
                int source = checked((int)ph.Offset);
                int length = checked((int)ph.FileSize);

                image.Data.AsSpan(source, length).CopyTo(memory.Span.Slice(destination, length));
            }

            return memory;
        }
        catch
        {
            memory.Dispose();
            throw;
        }
    }
}