using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF.Loading;

public sealed unsafe class ElfMemory : IDisposable
{
    private void* _memory;

    public int Size { get; }
    public ulong VirtualBase { get; }
    public ulong EntryOffset { get; }

    public nint EntryPoint => (nint)((byte*)_memory + EntryOffset);

    public Span<byte> Span => new(_memory, Size);

    public ElfMemory(int size, ulong virtualBase, ulong entryOffset)
    {
        Size = size;
        VirtualBase = virtualBase;
        EntryOffset = entryOffset;

        _memory = NativeMemory.Alloc((nuint)size);

        if (_memory == null)
            throw new OutOfMemoryException("Unable to allocate ELF memory.");

        Span.Clear();
    }

    public void Dispose()
    {
        if (_memory == null)
            return;

        NativeMemory.Free(_memory);
        _memory = null;
    }
}