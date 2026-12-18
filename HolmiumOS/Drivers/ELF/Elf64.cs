using System.Runtime.InteropServices;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.Drivers.ELF
{
    public enum ElfInstructionSet
    {
        NoSpecific = 0x0,
        Sparc = 0x2,
        X86 = 0x3,
        Mips = 0x8,
        PowerPC = 0x14,
        Arm = 0x28,
        SuperH = 0x2A,
        IA64 = 0x32,
        X86_64 = 0x3E,
        AArch64 = 0xB7,
        RiscV = 0xF3
    }

    public enum ElfFlags
    {
        None = 0x0,
        Executable = 0x1,
        Writeable = 0x2,
        Readable = 0x4
    }

    public enum ElfSegmentType
    {
        Null = 0x0,
        Load = 0x1,
        Dynamic = 0x2,
        Interp = 0x3,
        Note = 0x4,
        Shlib = 0x5,
        Phdr = 0x6,
        Other = 0x7
    }

    internal enum ElfX86_64RelocType
    {
        R_X86_64_NONE = 0,
        R_X86_64_RELATIVE = 8,
        R_X86_64_IRELATIVE = 37
    }

    public static class ElfNameConv
    {
        public static string ElfIS(ElfInstructionSet iset)
        {
            switch (iset)
            {
                case ElfInstructionSet.NoSpecific: return "No Specific";
                case ElfInstructionSet.Sparc: return "SPARC";
                case ElfInstructionSet.X86: return "x86 (32 bit, not executable here)";
                case ElfInstructionSet.Mips: return "MIPS";
                case ElfInstructionSet.PowerPC: return "PowerPC";
                case ElfInstructionSet.Arm: return "ARM";
                case ElfInstructionSet.SuperH: return "SuperH";
                case ElfInstructionSet.IA64: return "IA-64";
                case ElfInstructionSet.X86_64: return "x86-64";
                case ElfInstructionSet.AArch64: return "AArch64";
                case ElfInstructionSet.RiscV: return "RISC-V";
                default: return "Unknown";
            }
        }

        public static string ElfF(ElfFlags flags)
        {
            string result = "";
            if (flags == ElfFlags.None) return "None";
            if ((flags & ElfFlags.Executable) != 0) result += "Executable ";
            if ((flags & ElfFlags.Writeable) != 0) result += "Writeable ";
            if ((flags & ElfFlags.Readable) != 0) result += "Readable ";
            return result.Trim();
        }

        public static string ElfST(ElfSegmentType type)
        {
            switch (type)
            {
                case ElfSegmentType.Null: return "Null";
                case ElfSegmentType.Load: return "Load";
                case ElfSegmentType.Dynamic: return "Dynamic";
                case ElfSegmentType.Interp: return "Interp";
                case ElfSegmentType.Note: return "Note";
                case ElfSegmentType.Shlib: return "Shlib";
                case ElfSegmentType.Phdr: return "Phdr";
                case ElfSegmentType.Other: return "Other";
                default: return "Unknown";
            }
        }
    }

    public unsafe class Elf64_Phdr
    {
        public uint Type;
        public uint Flags;
        public ulong Offset;
        public ulong VAddr;
        public ulong PAddr;
        public ulong FileSize;
        public ulong MemSize;
        public ulong Align;
        public ulong LoadOffset;

        public static Elf64_Phdr FromPointer(byte* ptr)
        {
            Elf64_Phdr phdr = new Elf64_Phdr();
            phdr.Type = *(uint*)ptr;
            phdr.Flags = *(uint*)(ptr + 4);
            phdr.Offset = *(ulong*)(ptr + 8);
            phdr.VAddr = *(ulong*)(ptr + 16);
            phdr.PAddr = *(ulong*)(ptr + 24);
            phdr.FileSize = *(ulong*)(ptr + 32);
            phdr.MemSize = *(ulong*)(ptr + 40);
            phdr.Align = *(ulong*)(ptr + 48);
            return phdr;
        }
    }

    public unsafe class Elf64_Ehdr
    {
        public byte[] Magic = new byte[4];
        public byte Class;
        public byte Data;
        public byte HeaderVersion;
        public byte OSABI;
        public byte[] Unused = new byte[8];
        public ushort Type;
        public ushort Machine;
        public uint ElfVersion;
        public ulong Entry;
        public ulong PhOff;
        public ulong ShOff;
        public uint Flags;
        public ushort EhSize;
        public ushort PhEntSize;
        public ushort PhNum;
        public ushort ShEntSize;
        public ushort ShNum;
        public ushort ShStrNdx;

        public static Elf64_Ehdr FromPointer(byte* ptr)
        {
            Elf64_Ehdr ehdr = new Elf64_Ehdr();

            for (int i = 0; i < 4; i++)
                ehdr.Magic[i] = ptr[i];

            ehdr.Class = ptr[4];
            ehdr.Data = ptr[5];
            ehdr.HeaderVersion = ptr[6];
            ehdr.OSABI = ptr[7];

            for (int i = 0; i < 8; i++)
                ehdr.Unused[i] = ptr[8 + i];

            ehdr.Type = *(ushort*)(ptr + 16);
            ehdr.Machine = *(ushort*)(ptr + 18);
            ehdr.ElfVersion = *(uint*)(ptr + 20);
            ehdr.Entry = *(ulong*)(ptr + 24);
            ehdr.PhOff = *(ulong*)(ptr + 32);
            ehdr.ShOff = *(ulong*)(ptr + 40);
            ehdr.Flags = *(uint*)(ptr + 48);
            ehdr.EhSize = *(ushort*)(ptr + 52);
            ehdr.PhEntSize = *(ushort*)(ptr + 54);
            ehdr.PhNum = *(ushort*)(ptr + 56);
            ehdr.ShEntSize = *(ushort*)(ptr + 58);
            ehdr.ShNum = *(ushort*)(ptr + 60);
            ehdr.ShStrNdx = *(ushort*)(ptr + 62);

            return ehdr;
        }
    }

    public unsafe class Elf64
    {
        public class ElfException : Exception
        {
            public ElfException(string message) : base(message) { }
        }

        public Elf64_Ehdr Header = null!;
        public byte[] Magic = null!;
        public List<Elf64_Phdr> ProgramHeaders = new List<Elf64_Phdr>();

        private string Path = "";
        private byte* FileStart;
        private byte[] FileBytes = null!;

        private IntPtr LoadBase = IntPtr.Zero;
        private uint TotalMemSize = 0;
        private uint EntryPointOffset = 0;
        private ulong MinVaddr = ulong.MaxValue;
        private ulong MaxVaddr = 0;

        private IntPtr StackBlock = IntPtr.Zero;

        private IntPtr NativeFileBlock = IntPtr.Zero;

        private bool EntryPointFound;

        public int ExitCode { get; private set; } = -1;

        private static int KernelThreadId = -1;

        private static Elf64? KeepAlive;

        private const int RunnerErrorExitCode = 125;

        private const ulong AT_NULL = 0;
        private const ulong AT_PHDR = 3;
        private const ulong AT_PHENT = 4;
        private const ulong AT_PHNUM = 5;
        private const ulong AT_PAGESZ = 6;
        private const ulong AT_BASE = 7;
        private const ulong AT_FLAGS = 8;
        private const ulong AT_ENTRY = 9;
        private const ulong AT_UID = 11;
        private const ulong AT_EUID = 12;
        private const ulong AT_GID = 13;
        private const ulong AT_EGID = 14;
        private const ulong AT_HWCAP = 16;
        private const ulong AT_CLKTCK = 17;
        private const ulong AT_SECURE = 23;
        private const ulong AT_RANDOM = 25;
        private const ulong AT_EXECFN = 31;
        private const ulong AT_PLATFORM = 15;

        private const int StartupStackSize = 64 * 1024;

        public string? LastError { get; private set; }

        public Elf64(byte[] bytes, string path)
        {
            Path = path;
            LoadElfFile(bytes);
        }

        public Elf64(byte[] bytes)
        {
            LoadElfFile(bytes);
        }

        private void LoadElfFile(byte[] bytes)
        {
            FileBytes = bytes;

            if (bytes.Length < 64)
                throw new ElfException("File is too small to hold an ELF64 header");

            fixed (byte* start = bytes)
            {
                Header = Elf64_Ehdr.FromPointer(start);

                Magic = new byte[4];
                for (int i = 0; i < 4; i++)
                    Magic[i] = Header.Magic[i];

                if (Magic[0] != 0x7F || Magic[1] != 'E' || Magic[2] != 'L' || Magic[3] != 'F')
                    throw new ElfException("Invalid ELF magic number");

                if (Header.Class != 2)
                    throw new ElfException("Not a 64-bit ELF. The kernel runs in long mode: rebuild the binary as x86-64 (gcc -m64 -static-pie).");

                if ((ElfInstructionSet)Header.Machine != ElfInstructionSet.X86_64)
                    throw new ElfException("ELF is not for x86-64.");

                if (Header.PhEntSize < 56)
                    throw new ElfException($"Program header entry size {Header.PhEntSize} is too small for an ELF64 table");

                if (Header.PhOff >= (ulong)bytes.Length ||
                    Header.PhOff + (ulong)Header.PhNum * Header.PhEntSize > (ulong)bytes.Length)
                    throw new ElfException("The program header table lies outside of the file");

                ProgramHeaders.Clear();
                for (int i = 0; i < Header.PhNum; i++)
                {
                    byte* phdrPtr = start + Header.PhOff + (i * Header.PhEntSize);
                    var phdr = Elf64_Phdr.FromPointer(phdrPtr);
                    ProgramHeaders.Add(phdr);
                }
            }
        }

        public void LoadAndExecuteElf()
        {
            LastError = null;

            try
            {
                if (LoadBase != IntPtr.Zero)
                    FreeElf();

                ValidateLoadable();

                CalculateMemoryRequirements();

                RefreshNativeFile();

                LoadBase = (IntPtr)NativeMemory.Alloc((nuint)TotalMemSize);
                if (LoadBase == IntPtr.Zero)
                    throw new ElfException("Failed to allocate memory for ELF");

                LoadSegments();

                ApplyRelocations();

                ExecuteEntryPoint();
            }
            catch (Exception ex)
            {
                LogManager.Error("ELF64", "cannot run this ELF, " + ex.Message);
                LastError = ex.Message;
                ExitCode = RunnerErrorExitCode;
                FreeElf();
            }
        }

        private void RefreshNativeFile()
        {
            if (NativeFileBlock != IntPtr.Zero)
                NativeMemory.Free((void*)NativeFileBlock);

            NativeFileBlock = (IntPtr)NativeMemory.Alloc((nuint)FileBytes.Length);
            if (NativeFileBlock == IntPtr.Zero)
                throw new ElfException("Failed to allocate the native copy of the ELF file");

            fixed (byte* src = FileBytes)
                Buffer.MemoryCopy(src, (void*)NativeFileBlock, FileBytes.Length, FileBytes.Length);

            FileStart = (byte*)NativeFileBlock;
        }

        private List<string> FindLoadBlockers()
        {
            const ulong MaxSegmentMemSize = 64UL * 1024 * 1024;
            List<string> blockers = new List<string>();

            if (Header.Type != 3)
                blockers.Add("Only static PIE (ET_DYN) is supported.");

            bool hasLoad = false;
            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type == (uint)ElfSegmentType.Load)
                {
                    hasLoad = true;
                    if (phdr.Offset > (ulong)FileBytes.Length ||
                        phdr.FileSize > (ulong)FileBytes.Length - phdr.Offset)
                    {
                        blockers.Add($"The PT_LOAD segment at file offset 0x{phdr.Offset:X} reads past the end of the file, the ELF is corrupt.");
                    }

                    if (phdr.FileSize > phdr.MemSize)
                    {
                        blockers.Add($"The PT_LOAD segment at vaddr 0x{phdr.VAddr:X} has FileSize (0x{phdr.FileSize:X}) greater than MemSize (0x{phdr.MemSize:X}).");
                    }
                    else if (phdr.MemSize > MaxSegmentMemSize)
                    {
                        blockers.Add($"The PT_LOAD segment at vaddr 0x{phdr.VAddr:X} exceeds the maximum allowed size ({MaxSegmentMemSize} bytes).");
                    }
                    else if (phdr.VAddr > ulong.MaxValue - phdr.MemSize)
                    {
                        blockers.Add($"The PT_LOAD segment at vaddr 0x{phdr.VAddr:X} overflows the address space.");
                    }
                }

                if (phdr.Type == (uint)ElfSegmentType.Interp)
                    blockers.Add("PT_INTERP present: the ELF is dynamically linked and wants the Linux loader ld.so. Rebuild with 'gcc -static-pie'.");
            }

            if (!hasLoad)
                blockers.Add("The ELF has no PT_LOAD segments, there is nothing to load.");

            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type != (uint)ElfSegmentType.Dynamic)
                    continue;

                if (phdr.Offset > (ulong)FileBytes.Length ||
                    phdr.FileSize > (ulong)FileBytes.Length - phdr.Offset)
                {
                    blockers.Add("The PT_DYNAMIC segment reads past the end of the file, the ELF is corrupt.");
                    continue;
                }

                fixed (byte* start = FileBytes)
                {
                    ulong dynCount = phdr.FileSize / 16;
                    for (ulong i = 0; i < dynCount; i++)
                    {
                        long tag = *(long*)(start + phdr.Offset + i * 16);
                        if (tag == 0) break;
                        if (tag == 1)
                        {
                            blockers.Add("DT_NEEDED present: the ELF links against shared libraries (libc.so.6 and friends). The kernel ships none of them. Rebuild with 'gcc -static-pie' or freestanding with '-nostdlib'.");
                            break;
                        }
                    }
                }
            }

            return blockers;
        }

        private void ValidateLoadable()
        {
            List<string> blockers = FindLoadBlockers();
            if (blockers.Count > 0)
                throw new ElfException(blockers[0]);
        }

        private bool ComputeMemorySpan()
        {
            MinVaddr = ulong.MaxValue;
            MaxVaddr = 0;

            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type != (uint)ElfSegmentType.Load)
                    continue;

                if (phdr.VAddr < MinVaddr)
                    MinVaddr = phdr.VAddr;

                ulong end = phdr.VAddr + phdr.MemSize;
                if (end > MaxVaddr)
                    MaxVaddr = end;
            }

            if (MinVaddr == ulong.MaxValue || MaxVaddr <= MinVaddr)
                return false;

            TotalMemSize = (uint)(MaxVaddr - MinVaddr);
            return true;
        }

        private void CalculateMemoryRequirements()
        {
            if (!ComputeMemorySpan())
                throw new ElfException("No loadable segments found in ELF");

            if (MaxVaddr - MinVaddr > uint.MaxValue)
                throw new ElfException("The ELF spans more than 4 GiB of address space, the loader cannot hold it in one block");
        }

        private void LoadSegments()
        {
            EntryPointFound = false;

            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type != (uint)ElfSegmentType.Load)
                    continue;

                phdr.LoadOffset = (uint)(phdr.VAddr - MinVaddr);
                byte* destAddr = (byte*)LoadBase + phdr.LoadOffset;

                byte* srcAddr = FileStart + phdr.Offset;
                for (ulong i = 0; i < phdr.FileSize; i++)
                    destAddr[i] = srcAddr[i];

                if (phdr.MemSize > phdr.FileSize)
                {
                    byte* bssStart = destAddr + phdr.FileSize;
                    ulong bssSize = phdr.MemSize - phdr.FileSize;

                    for (ulong i = 0; i < bssSize; i++)
                        bssStart[i] = 0;
                }

                if (Header.Entry >= phdr.VAddr && Header.Entry < phdr.VAddr + phdr.MemSize)
                {
                    EntryPointOffset = (uint)(phdr.LoadOffset + (Header.Entry - phdr.VAddr));
                    EntryPointFound = true;
                }
            }
        }

        private long VaddrToOffset(ulong vaddr)
        {
            if (vaddr >= MinVaddr && vaddr < MaxVaddr)
                return (long)(vaddr - MinVaddr);
            return -1;
        }

        private void ApplyRelocations()
        {
            Elf64_Phdr? dynamic = null;
            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type == (uint)ElfSegmentType.Dynamic)
                {
                    dynamic = phdr;
                    break;
                }
            }

            if (dynamic == null)
                return;

            byte* dynStart = FileStart + dynamic.Offset;
            ulong dynCount = dynamic.FileSize / 16;

            ulong relaAddr = ulong.MaxValue;
            ulong relaSize = 0;
            ulong relaEnt = 24;

            for (ulong i = 0; i < dynCount; i++)
            {
                long tag = *(long*)(dynStart + i * 16);
                ulong val = *(ulong*)(dynStart + i * 16 + 8);

                if (tag == 0) break;

                switch (tag)
                {
                    case 7: relaAddr = val; break;
                    case 8: relaSize = val; break;
                    case 9: relaEnt = val; break;
                }
            }

            if (relaAddr == ulong.MaxValue || relaSize == 0)
                return;

            if (relaEnt != 24)
                throw new ElfException($"Unsupported DT_RELAENT {relaEnt} (expected 24)");

            long relaOffset = VaddrToOffset(relaAddr);
            if (relaOffset < 0)
                throw new ElfException("DT_RELA points outside of the loaded segments");

            if (relaSize > TotalMemSize || (ulong)relaOffset > TotalMemSize - relaSize)
                throw new ElfException("DT_RELA table exceeds the loaded image");

            byte* relaStart = (byte*)LoadBase + relaOffset;
            ulong entryCount = relaSize / 24;

            for (ulong i = 0; i < entryCount; i++)
            {
                ulong rOffset = *(ulong*)(relaStart + i * 24);
                ulong rInfo = *(ulong*)(relaStart + i * 24 + 8);
                long rAddend = *(long*)(relaStart + i * 24 + 16);

                var type = (ElfX86_64RelocType)(rInfo & 0xFFFFFFFF);
                long targetOffset = VaddrToOffset(rOffset);
                if (targetOffset < 0 || (ulong)targetOffset > TotalMemSize || TotalMemSize - (ulong)targetOffset < 8)
                    continue;

                byte* target = (byte*)LoadBase + targetOffset;

                switch (type)
                {
                    case ElfX86_64RelocType.R_X86_64_RELATIVE:
                        *(ulong*)target = (ulong)((byte*)LoadBase + rAddend);
                        break;

                    case ElfX86_64RelocType.R_X86_64_IRELATIVE:
                        if (rAddend < 0 || (ulong)rAddend >= TotalMemSize)
                            throw new ElfException($"IRELATIVE resolver for +0x{rOffset:X} points outside of the loaded image");
                        delegate* unmanaged[Cdecl]<ulong> resolver = (delegate* unmanaged[Cdecl]<ulong>)((byte*)LoadBase + rAddend);
                        *(ulong*)target = resolver();
                        break;

                    case ElfX86_64RelocType.R_X86_64_NONE:
                        break;

                    default:
                        throw new ElfException($"Unsupported relocation type {(uint)type} at +0x{rOffset:X}. Link the ELF with 'gcc -static-pie' so it only needs RELATIVE relocations.");
                }
            }
        }

        private void ExecuteEntryPoint()
        {
            LastError = null;

            if (LoadBase == IntPtr.Zero)
                throw new ElfException("ELF not loaded");

            if (!EntryPointFound)
                throw new ElfException($"Entry point 0x{Header.Entry:X} does not lie inside any PT_LOAD segment");

            int threadId = Environment.CurrentManagedThreadId;
            if (KernelThreadId == -1)
            {
                KernelThreadId = threadId;
            }
            else if (threadId != KernelThreadId)
            {
                LogManager.Warning("ELF64", "refusing to run the ELF on thread " + threadId + ", it first ran on kernel thread " + KernelThreadId + ". Fault unwinding only works on that thread."); ExitCode = RunnerErrorExitCode;
                return;
            }

            byte* entryPoint = (byte*)LoadBase + EntryPointOffset;

            void*** calls = CosmosCallsImpl.BuildCalls();

            byte* stackTop = BuildStartupStack();

            KeepAlive = this;
            GC.Collect();

            try
            {
                FaultManager.BeginElf((ulong)LoadBase, (ulong)LoadBase + TotalMemSize);
                LogManager.Info("ELF64", $"LoadBase=0x{(ulong)LoadBase:X}, Entry=0x{(ulong)entryPoint:X}, Stack=0x{(ulong)stackTop:X}, Calls=0x{(ulong)calls:X}, StackAlign={(ulong)stackTop % 16}");
                ExitCode = FaultManager.Run(calls, entryPoint, stackTop);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                LogManager.Error("ELF64", $"Error executing ELF: {ex.Message}");
                ExitCode = RunnerErrorExitCode;
            }
            finally
            {
                FaultManager.EndElf();

                if (StackBlock != IntPtr.Zero)
                {
                    NativeMemory.Free((void*)StackBlock);
                    StackBlock = IntPtr.Zero;
                }

                KeepAlive = null;
            }
        }

        private byte* BuildStartupStack()
        {
            byte* stack = (byte*)NativeMemory.Alloc(StartupStackSize);
            StackBlock = (IntPtr)stack;

            string[] args = CosmosCallsImpl.ProgramArgs;
            if (args.Length == 0) args = new[] { Path };

            byte* cur = stack + StartupStackSize;

            cur -= 16;
            cur = AlignDown(cur, 16);
            byte* randomPtr = cur;
            byte[] randomBytes = new byte[16];
            Random.Shared.NextBytes(randomBytes);
            for (int i = 0; i < 16; i++) randomPtr[i] = randomBytes[i];

            byte* platformPtr = WriteAsciiDown(ref cur, "x86_64");
            byte* execFnPtr = WriteAsciiDown(ref cur, Path);

            byte** argPtrs = stackalloc byte*[args.Length];
            for (int i = 0; i < args.Length; i++) argPtrs[i] = WriteAsciiDown(ref cur, args[i]);

            ulong[] types =
            {
                AT_PHDR, AT_PHENT, AT_PHNUM, AT_PAGESZ, AT_BASE, AT_FLAGS, AT_ENTRY,
                AT_UID, AT_EUID, AT_GID, AT_EGID, AT_HWCAP, AT_CLKTCK, AT_SECURE,
                AT_PLATFORM, AT_RANDOM, AT_EXECFN, AT_NULL
            };

            ulong[] values =
            {
                ProgramHeaderAddress(), Header.PhEntSize, Header.PhNum, 4096, 0, 0, EntryAddress(),
                0, 0, 0, 0, 0, 100, 0,
                (ulong)platformPtr, (ulong)randomPtr, (ulong)execFnPtr, AT_NULL
            };

            ulong metaSize = 8 + 8 * ((ulong)args.Length + 1) + 8 + 16 * (ulong)types.Length;

            byte* blockEnd = AlignDown(cur, 8);
            byte* blockStart = blockEnd - (long)metaSize;
            blockEnd -= (long)((ulong)blockStart & 0xF);
            blockStart = blockEnd - (long)metaSize;

            byte* p = blockEnd;

            for (int i = types.Length - 1; i >= 0; i--)
            {
                p -= 16;
                *(ulong*)p = types[i];
                *(ulong*)(p + 8) = values[i];
            }

            p -= 8;
            *(ulong*)p = 0;

            p -= 8;
            *(ulong*)p = 0;

            for (int i = args.Length - 1; i >= 0; i--)
            {
                p -= 8;
                *(byte**)p = argPtrs[i];
            }

            p -= 8;
            *(ulong*)p = (ulong)args.Length;

            return p;
        }

        private byte* WriteAsciiDown(ref byte* cur, string s)
        {
            cur -= s.Length + 1;
            for (int i = 0; i < s.Length; i++)
                cur[i] = (byte)s[i];
            cur[s.Length] = 0;
            return cur;
        }

        private static byte* AlignDown(byte* p, ulong alignment)
            => (byte*)((ulong)p & ~(alignment - 1));

        private ulong ProgramHeaderAddress()
        {
            foreach (var phdr in ProgramHeaders)
            {
                if (phdr.Type != (uint)ElfSegmentType.Load)
                    continue;

                if (Header.PhOff >= phdr.Offset && Header.PhOff < phdr.Offset + phdr.FileSize)
                    return (ulong)LoadBase + phdr.LoadOffset + (Header.PhOff - phdr.Offset);
            }

            return (ulong)LoadBase + Header.PhOff;
        }

        private ulong EntryAddress()
        {
            if (Header.Entry >= MinVaddr && Header.Entry < MaxVaddr)
                return (ulong)LoadBase + (Header.Entry - MinVaddr);

            return (ulong)LoadBase + EntryPointOffset;
        }

        public void ReloadElf()
        {
            if (string.IsNullOrEmpty(Path))
                throw new ElfException("Path is not set. Cannot reload ELF.");

            if (!File.Exists(Path))
                throw new ElfException("File does not exist.");

            FreeElf();

            LoadElfFile(File.ReadAllBytes(Path));
            LoadAndExecuteElf();
        }

        public void FreeElf()
        {
            if (StackBlock != IntPtr.Zero)
            {
                NativeMemory.Free((void*)StackBlock);
                StackBlock = IntPtr.Zero;
            }

            if (LoadBase != IntPtr.Zero)
            {
                NativeMemory.Free((void*)LoadBase);
                LoadBase = IntPtr.Zero;
            }

            if (NativeFileBlock != IntPtr.Zero)
            {
                NativeMemory.Free((void*)NativeFileBlock);
                NativeFileBlock = IntPtr.Zero;
            }

            FileStart = null;
        }

        public void PrintElfInfo()
        {
            LogManager.Info("ELF64", "ELF64 Header:");
            LogManager.Info("ELF64", $"  Magic:                   {Magic[0]:X2} {Magic[1]:X2} {Magic[2]:X2} {Magic[3]:X2}");
            LogManager.Info("ELF64", $"  Class:                   {(Header.Class == 1 ? "32-bit" : "64-bit")}");
            LogManager.Info("ELF64", $"  Data:                    {(Header.Data == 1 ? "Little Endian" : "Big Endian")}");
            LogManager.Info("ELF64", $"  Machine:                 {ElfNameConv.ElfIS((ElfInstructionSet)Header.Machine)}");
            LogManager.Info("ELF64", $"  Entry Point:             0x{Header.Entry:X16}");
            LogManager.Info("ELF64", $"  Program Header Count:    {Header.PhNum}");

            LogManager.Info("ELF64", "Program Headers:");
            LogManager.Info("ELF64", "  Type      Offset    VAddr     PAddr     FileSize  MemSize   Flags     Align");
            LogManager.Info("ELF64", "  --------- --------- --------- --------- --------- --------- --------- ---------");

            foreach (var phdr in ProgramHeaders)
            {
                LogManager.Info("ELF64",
                    $"  {ElfNameConv.ElfST((ElfSegmentType)phdr.Type),-9} " +
                    $"0x{phdr.Offset:X8} " +
                    $"0x{phdr.VAddr:X8} " +
                    $"0x{phdr.PAddr:X8} " +
                    $"0x{phdr.FileSize:X8} " +
                    $"0x{phdr.MemSize:X8} " +
                    $"{ElfNameConv.ElfF((ElfFlags)phdr.Flags),-9} " +
                    $"0x{phdr.Align:X8}"
                );
            }

            if (Header.Machine != (int)ElfInstructionSet.X86_64)
            {
                LogManager.Warning("ELF64", "This ELF is not for x86-64. It will likely fail with Invalid Opcode.");
            }
            else
            {
                LogManager.Info("ELF64", "This ELF is for x86-64 and should be compatible.");
            }

            List<string> blockers = FindLoadBlockers();
            if (blockers.Count > 0)
            {
                foreach (string blocker in blockers)
                    LogManager.Warning("ELF64", blocker);
            }

            if (!ComputeMemorySpan())
                TotalMemSize = 0;

            LogManager.Info("ELF64", $"Total memory required for loading: {TotalMemSize} bytes");
        }
    }
}