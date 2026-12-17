using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HolmiumOS.Drivers.ELF
{
    public static unsafe class ELFTable
    {
        public static char** Args = null;
        public static int ArgCount = 0;
        public static string[] ProgramArgs = Array.Empty<string>();

        public static readonly global::System.Text.StringBuilder Output = new();

        private const int MaxFileSize = 16 * 1024 * 1024;

        private sealed class OpenFile
        {
            public string Path = "";
            public byte[] Data = Array.Empty<byte>();
            public int Position;
            public bool CanRead;
            public bool CanWrite;
            public bool Append;
            public bool Dirty;
        }

        private static readonly List<OpenFile?> OpenHandles = new();
        private static readonly List<nint> Allocations = new();
        private static void*** Table = null;

        [StructLayout(LayoutKind.Sequential)]
        public struct C_FILE
        {
            public char* _ptr;
            public int _cnt;
            public char* _base;
            public int _flag;
            public int _file;
            public int _charbuf;
            public int _bufsiz;
            public char* _tmpfname;
        }

        private static void* Track(nuint size)
        {
            void* p = NativeMemory.Alloc(size);
            if (p != null) Allocations.Add((nint)p);
            return p;
        }

        private static void Release(void* p)
        {
            if (Allocations.Remove((nint)p)) NativeMemory.Free(p);
        }

        private static OpenFile? Get(C_FILE* f) =>
            f != null && f->_file >= 0 && f->_file < OpenHandles.Count ? OpenHandles[f->_file] : null;

        public static void Cleanup(bool flush)
        {
            if (flush)
            {
                foreach (var h in OpenHandles)
                {
                    if (h == null || !h.Dirty) continue;
                    try { System.FileSystemManager.WriteBytes(h.Path, h.Data); }
                    catch { Output.Append("Dosya yazilamadi: " + h.Path + "\n"); }
                }
            }

            OpenHandles.Clear();
            foreach (nint p in Allocations) NativeMemory.Free((void*)p);
            Allocations.Clear();

            if (Table != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (Table[i] != null) NativeMemory.Free(Table[i]);
                }
                NativeMemory.Free(Table);
                Table = null;
            }
        }

        public static void*** BuildCalls()
        {
            if (Table != null) return Table;

            void*** table = (void***)NativeMemory.Alloc((nuint)(3 * sizeof(void**)));
            table[0] = BuildHeapTable();
            table[1] = BuildFileTable();
            table[2] = BuildMiscTable();

            Table = table;
            return Table;
        }

        private static void** ToNative(void*[] calls)
        {
            void** table = (void**)NativeMemory.Alloc((nuint)(calls.Length * sizeof(void*)));
            for (int i = 0; i < calls.Length; i++)
                table[i] = calls[i];
            return table;
        }

        private static void** BuildHeapTable()
        {
            delegate* unmanaged[Cdecl]<uint, void*> allocFunc = &Heap.Alloc;
            delegate* unmanaged[Cdecl]<void*, void> freeFunc = &Heap.Free;
            return ToNative(new void*[] { allocFunc, freeFunc });
        }

        private static void** BuildFileTable()
        {
            delegate* unmanaged[Cdecl]<byte*, byte*, C_FILE*> openFunc = &File.FileOpen;
            delegate* unmanaged[Cdecl]<C_FILE*, int> closeFunc = &File.FileClose;
            delegate* unmanaged[Cdecl]<void*, uint, uint, C_FILE*, int> readFunc = &File.FileRead;
            delegate* unmanaged[Cdecl]<void*, uint, uint, C_FILE*, int> writeFunc = &File.FileWrite;
            delegate* unmanaged[Cdecl]<C_FILE*, int, int, int> seekFunc = &File.FileSeek;
            delegate* unmanaged[Cdecl]<C_FILE*, int> tellFunc = &File.FileTell;
            delegate* unmanaged[Cdecl]<C_FILE*, int> flushFunc = &File.FileFlush;

            return ToNative(new void*[] { openFunc, closeFunc, readFunc, writeFunc, seekFunc, tellFunc, flushFunc });
        }

        private static void** BuildMiscTable()
        {
            delegate* unmanaged[Cdecl]<int*, char***, void> getArgsFunc = &Misc.GetArgs;
            delegate* unmanaged[Cdecl]<int, void> exitFunc = &Misc.Exit;
            return ToNative(new void*[] { getArgsFunc, exitFunc });
        }

        public static class Heap
        {
            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static void* Alloc(uint aSize) => Track(aSize);

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static void Free(void* aPtr) => Release(aPtr);
        }

        private static string ReadCString(byte* ptr) { if (ptr == null) return ""; int len = 0; while (len < 4096 && ptr[len] != 0) len++; return global::System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>(ptr, len)); }

        public static class File
        {
            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static C_FILE* FileOpen(byte* path, byte* mode)
            {
                if (path == null || mode == null) return null;

                try
                {
                    string fileMode = ReadCString(mode);
                    if (fileMode.Length == 0) return null;

                    char kind = fileMode[0];
                    if (kind != 'r' && kind != 'w' && kind != 'a') return null;

                    bool plus = fileMode.Contains('+');
                    string filePath = System.FileSystemManager.ResolvePath(ReadCString(path));
                    bool exists = System.FileSystemManager.FileExists(filePath);

                    if (kind == 'r' && !exists) return null;

                    if (!exists)
                        System.FileSystemManager.CreateFile(filePath);
                    else if (kind == 'w')
                        System.FileSystemManager.WriteBytes(filePath, Array.Empty<byte>());

                    byte[] data = exists && kind != 'w'
                        ? System.FileSystemManager.ReadBytes(filePath)
                        : Array.Empty<byte>();

                    bool canRead = kind == 'r' || plus;
                    bool canWrite = kind == 'w' || kind == 'a' || plus;
                    int modeCode = (canRead && canWrite) ? 3 : (canWrite ? 1 : 0);

                    OpenFile handle = new OpenFile
                    {
                        Path = filePath,
                        Data = data,
                        Position = kind == 'a' ? data.Length : 0,
                        CanRead = canRead,
                        CanWrite = canWrite,
                        Append = kind == 'a'
                    };

                    C_FILE* result = (C_FILE*)Track((nuint)sizeof(C_FILE));
                    if (result == null) return null;

                    *result = default;
                    result->_file = OpenHandles.Count;
                    result->_flag = modeCode;
                    OpenHandles.Add(handle);
                    return result;
                }
                catch
                {
                    return null;
                }
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileClose(C_FILE* file)
            {
                OpenFile? handle = Get(file);
                if (handle == null) return -1;

                try
                {
                    if (handle.Dirty)
                        System.FileSystemManager.WriteBytes(handle.Path, handle.Data);

                    OpenHandles[file->_file] = null;
                    Release(file);
                    return 0;
                }
                catch
                {
                    return -1;
                }
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileRead(void* buffer, uint size, uint nmemb, C_FILE* stream)
            {
                OpenFile? handle = Get(stream);
                if (handle == null || buffer == null || size == 0 || nmemb == 0) return 0;
                if (!handle.CanRead || handle.Position >= handle.Data.Length) return 0;

                ulong availableBytes = (ulong)(handle.Data.Length - handle.Position);
                ulong requestedBytes = (ulong)size * nmemb;
                ulong readableBytes = Math.Min(requestedBytes, availableBytes);
                int completeItems = (int)(readableBytes / size);
                int copyBytes = completeItems * (int)size;

                for (int i = 0; i < copyBytes; i++)
                    ((byte*)buffer)[i] = handle.Data[handle.Position + i];

                handle.Position += copyBytes;
                return completeItems;
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileWrite(void* buffer, uint size, uint nmemb, C_FILE* stream)
            {
                OpenFile? handle = Get(stream);
                if (handle == null || buffer == null || size == 0 || nmemb == 0 || !handle.CanWrite) return -1;
                if (handle.Append) handle.Position = handle.Data.Length;

                ulong requested = (ulong)size * nmemb;
                if (requested > MaxFileSize || (ulong)handle.Position + requested > MaxFileSize) return -1;

                int count = (int)requested;
                int required = handle.Position + count;
                if (required > handle.Data.Length) Array.Resize(ref handle.Data, required);

                for (int i = 0; i < count; i++)
                    handle.Data[handle.Position + i] = ((byte*)buffer)[i];

                handle.Position += count;
                handle.Dirty = true;
                return (int)nmemb;
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileSeek(C_FILE* stream, int offset, int whence)
            {
                OpenFile? handle = Get(stream);
                if (handle == null) return -1;

                long position = whence switch
                {
                    0 => offset,
                    1 => (long)handle.Position + offset,
                    2 => (long)handle.Data.Length + offset,
                    _ => -1
                };
                if (position < 0 || position > MaxFileSize) return -1;

                handle.Position = (int)position;
                return 0;
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileTell(C_FILE* stream)
            {
                OpenFile? handle = Get(stream);
                return handle == null ? -1 : handle.Position;
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static int FileFlush(C_FILE* stream)
            {
                OpenFile? handle = Get(stream);
                if (handle == null) return -1;

                try
                {
                    if (handle.Dirty)
                    {
                        System.FileSystemManager.WriteBytes(handle.Path, handle.Data);
                        handle.Dirty = false;
                    }
                    return 0;
                }
                catch
                {
                    return -1;
                }
            }
        }

        public static class Misc
        {
            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static void GetArgs(int* argc, char*** argv)
            {
                if (argc != null) *argc = ArgCount;
                if (argv != null) *argv = Args;
            }

            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
            public static void Exit(int code)
            {
                FaultManager.RequestExit(code);
            }
        }

        public static class APIDefaults
        {
            public static void Exit(int code) { }
        }
    }

    public static class ElfArgs
    {
        public static unsafe void SetArgs(string[] args)
        {
            FreeArgs();
            if (args == null) return;

            ELFTable.ProgramArgs = args;

            byte** argPtrs = (byte**)NativeMemory.Alloc((nuint)((args.Length + 1) * sizeof(byte*)));

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                byte* argPtr = (byte*)NativeMemory.Alloc((nuint)(arg.Length + 1));

                for (int j = 0; j < arg.Length; j++)
                    argPtr[j] = (byte)(arg[j] & 0xFF);

                argPtr[arg.Length] = 0;
                argPtrs[i] = argPtr;
            }

            argPtrs[args.Length] = null;
            ELFTable.Args = (char**)argPtrs;
            ELFTable.ArgCount = args.Length;
        }

        private static unsafe void FreeArgs()
        {
            byte** argPtrs = (byte**)ELFTable.Args;
            if (argPtrs != null)
            {
                for (int i = 0; i < ELFTable.ArgCount; i++)
                    NativeMemory.Free(argPtrs[i]);
                NativeMemory.Free(argPtrs);
            }

            ELFTable.Args = null;
            ELFTable.ArgCount = 0;
            ELFTable.ProgramArgs = Array.Empty<string>();
        }
    }
}