namespace HolmiumOS.Drivers.ELF.Core;

public readonly struct ElfHeader
{
    public ushort Type { get; init; }
    public ushort Machine { get; init; }
    public ulong Entry { get; init; }
    public ulong ProgramHeaderOffset { get; init; }
    public ushort ProgramHeaderEntrySize { get; init; }
    public ushort ProgramHeaderCount { get; init; }

    public const int Size = 64;
    public const ushort ET_DYN = 3;
    public const ushort EM_X86_64 = 62;
}