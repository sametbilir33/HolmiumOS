using System.Buffers.Binary;

namespace HolmiumOS.Drivers.ELF.Core;

public sealed class ElfImage
{
    public byte[] Data { get; }
    public ElfHeader Header { get; }
    public List<ElfProgramHeader> ProgramHeaders { get; } = new();

    private ElfImage(byte[] data, ElfHeader header)
    {
        Data = data;
        Header = header;
    }

    public static ElfImage Parse(byte[] data)
    {
        if (data == null || data.Length < ElfHeader.Size)
            throw new InvalidDataException("ELF header is missing.");

        if (data[0] != 0x7F || data[1] != 0x45 || data[2] != 0x4C || data[3] != 0x46)
            throw new InvalidDataException("Invalid ELF magic.");

        if (data[4] != 2 || data[5] != 1 || data[6] != 1)
            throw new InvalidDataException("Unsupported ELF format.");

        var header = new ElfHeader
        {
            Type = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(16, 2)),
            Machine = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(18, 2)),
            Entry = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(24, 8)),
            ProgramHeaderOffset = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(32, 8)),
            ProgramHeaderEntrySize = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(54, 2)),
            ProgramHeaderCount = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(56, 2))
        };

        if (header.ProgramHeaderEntrySize < ElfProgramHeader.Size)
            throw new InvalidDataException("Invalid program header size.");

        ulong tableSize = (ulong)header.ProgramHeaderEntrySize * header.ProgramHeaderCount;

        if (header.ProgramHeaderOffset > (ulong)data.Length || tableSize > (ulong)data.Length - header.ProgramHeaderOffset)
            throw new InvalidDataException("Program header table exceeds file bounds.");

        var image = new ElfImage(data, header);

        for (int i = 0; i < header.ProgramHeaderCount; i++)
        {
            int offset = checked((int)(header.ProgramHeaderOffset + (ulong)i * header.ProgramHeaderEntrySize));
            var span = data.AsSpan(offset);

            image.ProgramHeaders.Add(new ElfProgramHeader
            {
                Type = BinaryPrimitives.ReadUInt32LittleEndian(span),
                Flags = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4)),
                Offset = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(8)),
                VirtualAddress = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(16)),
                FileSize = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(32)),
                MemorySize = BinaryPrimitives.ReadUInt64LittleEndian(span.Slice(40))
            });
        }

        return image;
    }
}