using System.Buffers.Binary;
using HolmiumOS.Drivers.ELF.Core;

namespace HolmiumOS.Drivers.ELF.Validation;

public static class ElfValidator
{
    public static void Validate(ElfImage image)
    {
        if (image.Header.Type != ElfHeader.ET_DYN)
            throw new InvalidDataException("Only ET_DYN ELF files are supported.");

        if (image.Header.Machine != ElfHeader.EM_X86_64)
            throw new InvalidDataException("Only x86-64 ELF files are supported.");

        bool hasLoad = false;
        bool entryExecutable = false;

        foreach (var ph in image.ProgramHeaders)
        {
            if (ph.Type == ElfProgramHeader.PT_INTERP)
                throw new InvalidDataException("Dynamic interpreters are not supported.");

            if (ph.Type == ElfProgramHeader.PT_LOAD)
            {
                hasLoad = true;

                if (ph.FileSize > ph.MemorySize)
                    throw new InvalidDataException("Invalid segment size.");

                if (ph.Offset > (ulong)image.Data.Length || ph.FileSize > (ulong)image.Data.Length - ph.Offset)
                    throw new InvalidDataException("Segment exceeds file bounds.");

                if (ph.VirtualAddress > ulong.MaxValue - ph.MemorySize)
                    throw new InvalidDataException("Invalid segment address.");

                if ((ph.Flags & ElfProgramHeader.PF_X) != 0 && image.Header.Entry >= ph.VirtualAddress && image.Header.Entry < ph.VirtualAddress + ph.MemorySize)
                    entryExecutable = true;
            }

            if (ph.Type == ElfProgramHeader.PT_DYNAMIC)
                ValidateDynamic(image, ph);
        }

        if (!hasLoad)
            throw new InvalidDataException("No PT_LOAD segments found.");

        if (!entryExecutable)
            throw new InvalidDataException("Entry point is not in an executable segment.");
    }

    private static void ValidateDynamic(ElfImage image, ElfProgramHeader ph)
    {
        if (ph.Offset > (ulong)image.Data.Length || ph.FileSize > (ulong)image.Data.Length - ph.Offset)
            throw new InvalidDataException("Invalid dynamic segment.");

        if (ph.FileSize % 16 != 0)
            throw new InvalidDataException("Invalid dynamic table.");

        for (ulong offset = 0; offset < ph.FileSize; offset += 16)
        {
            int position = checked((int)(ph.Offset + offset));
            long tag = BinaryPrimitives.ReadInt64LittleEndian(image.Data.AsSpan(position, 8));
            ulong value = BinaryPrimitives.ReadUInt64LittleEndian(image.Data.AsSpan(position + 8, 8));

            if (tag == 0)
                break;

            if (tag == 1)
                throw new InvalidDataException("Shared libraries are not supported.");

            if ((tag == 8 || tag == 18 || tag == 2) && value != 0)
                throw new InvalidDataException("ELF relocations are not supported yet.");
        }
    }
}