namespace HolmiumOS.Drivers.ELF.Core;

public readonly struct ElfProgramHeader
{
    public uint Type { get; init; }
    public uint Flags { get; init; }
    public ulong Offset { get; init; }
    public ulong VirtualAddress { get; init; }
    public ulong FileSize { get; init; }
    public ulong MemorySize { get; init; }

    public const uint PT_LOAD = 1;
    public const uint PT_DYNAMIC = 2;
    public const uint PT_INTERP = 3;
    public const uint PF_X = 1;
    public const int Size = 56;
}