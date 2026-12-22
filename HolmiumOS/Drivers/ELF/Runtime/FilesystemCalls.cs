using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using HolmiumOS.System;
using HolmiumOS.Terminal;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class FilesystemCalls
{
    public const int ReadFlag = 1;
    public const int WriteFlag = 2;
    public const int CreateFlag = 4;
    public const int TruncateFlag = 8;
    public const int AppendFlag = 16;
    public const int ExclusiveFlag = 32;

    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly Dictionary<int, Stream> Descriptors = new();
    private static Stream? _stdin;
    private static Stream? _stdout;
    private static string _currentDirectory = "/";
    private static int _nextDescriptor = 3;
    private static int _errno;
    private static int _exitCode;
    private static bool _exitRequested;
    private static EnvironmentVariables? _environmentVariables;
    public static bool ExitRequested => _exitRequested;
    public static int ExitCode => _exitCode;
    private static readonly Stack<int> FreeDescriptors = new();
    private static Stream? _stderr;

    public static void Begin(Stream stdin, Stream stdout, Stream stderr, string workingDirectory, EnvironmentVariables environmentVariables)
    {
        if (_stdout != null) throw new InvalidOperationException("An ELF is already running.");
        _stdin = stdin ?? throw new ArgumentNullException(nameof(stdin));
        _stdout = stdout ?? throw new ArgumentNullException(nameof(stdout));
        _stderr = stderr ?? throw new ArgumentNullException(nameof(stderr));
        _currentDirectory = FileSystemManager.ResolvePath(workingDirectory);
        _nextDescriptor = 3;
        _errno = 0;
        _exitCode = 0;
        _exitRequested = false;
        Descriptors.Clear();
        FreeDescriptors.Clear();
        _environmentVariables = environmentVariables ?? throw new ArgumentNullException(nameof(environmentVariables));
    }

    public static void End()
    {
        foreach (Stream stream in Descriptors.Values) { try { stream.Dispose(); } catch { } }
        Descriptors.Clear();
        FreeDescriptors.Clear();
        _stdin = null;
        _stdout = null;
        _stderr = null;
        _currentDirectory = "/";
        _nextDescriptor = 3;
        _environmentVariables = null;
    }

    public static bool TryGetEnvironment(string name, out string value)
    {
        if (_environmentVariables == null) throw new InvalidOperationException("Environment is unavailable.");
        return _environmentVariables.TryGet(name, out value);
    }

    public static void SetEnvironment(string name, string value)
    {
        if (_environmentVariables == null) throw new InvalidOperationException("Environment is unavailable.");
        _environmentVariables.Set(name, value);
    }

    public static void ClearError() => _errno = 0;

    public static void SetError(Exception exception) => Fail(exception);

    public static void RequestExit(int code)
    {
        _exitCode = code;
        _exitRequested = true;
    }

    private static string ReadString(byte* pointer)
    {
        if (pointer == null) throw new ArgumentNullException(nameof(pointer));
        int length = 0;
        while (length < 4096 && pointer[length] != 0) length++;
        if (length == 4096) throw new ArgumentException("String is too long.");
        return Utf8.GetString(new ReadOnlySpan<byte>(pointer, length));
    }

    private static string Resolve(string path) => FileSystemManager.ResolvePath(path, _currentDirectory);

    private static int Fail(Exception exception)
    {
        _errno = exception switch
        {
            UnauthorizedAccessException => 13,
            FileNotFoundException => 2,
            DirectoryNotFoundException => 2,
            ArgumentException => 22,
            NotSupportedException => 22,
            OutOfMemoryException => 12,
            _ => 5
        };
        return -1;
    }

    private static nint FailLong(Exception exception)
    {
        Fail(exception);
        return -1;
    }

    private static int CopyToBuffer(byte[] data, byte* buffer, nuint capacity)
    {
        if (buffer == null && capacity != 0) throw new ArgumentNullException(nameof(buffer));
        int count = (int)Math.Min((nuint)data.Length, capacity);
        if (count > 0) data.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
        return data.Length;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Open(byte* pathPointer, int flags)
    {
        try
        {
            string path = Resolve(ReadString(pathPointer));
            bool read = (flags & ReadFlag) != 0;
            bool write = (flags & WriteFlag) != 0;
            bool create = (flags & CreateFlag) != 0;
            bool truncate = (flags & TruncateFlag) != 0;
            bool append = (flags & AppendFlag) != 0;
            bool exclusive = (flags & ExclusiveFlag) != 0;

            if ((!read && !write) || (truncate && !write) || (append && (!write || read)) || (flags & ~63) != 0)
                throw new ArgumentException("Invalid open flags.");

            bool exists = FileSystemManager.FileExists(path);
            if (exclusive && create && exists) throw new IOException("File already exists.");

            if (!FileSystemManager.IsDeviceFile(path))
            {
                if (read && !PermissionManager.CanRead(path)) throw new UnauthorizedAccessException();
                if (write && (exists ? !PermissionManager.CanWrite(path) : !create || !PermissionManager.CanCreate(path))) throw new UnauthorizedAccessException();
                if (create && !exists && !PermissionManager.CanCreate(path)) throw new UnauthorizedAccessException();
            }

            FileMode mode = append ? FileMode.Append : truncate ? FileMode.Create : create ? FileMode.OpenOrCreate : FileMode.Open;
            FileAccess access = read && write ? FileAccess.ReadWrite : write ? FileAccess.Write : FileAccess.Read;
            Stream stream = FileSystemManager.OpenStream(path, mode, access, _currentDirectory);
            int descriptor = FreeDescriptors.Count > 0 ? FreeDescriptors.Pop() : _nextDescriptor++;
            Descriptors.Add(descriptor, stream);
            _errno = 0;
            return descriptor;
        }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Close(int descriptor)
    {
        try
        {
            if (!Descriptors.Remove(descriptor, out Stream? stream)) throw new IOException("Invalid descriptor.");
            try { stream.Dispose(); }
            finally { FreeDescriptors.Push(descriptor); }
            _errno = 0;
            return 0;
        }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint Read(int descriptor, byte* buffer, nuint count) => ReadManaged(descriptor, buffer, count);

    public static nint ReadManaged(int descriptor, byte* buffer, nuint count)
    {
        try
        {
            if (buffer == null || count > int.MaxValue) throw new ArgumentException("Invalid buffer.");
            Stream stream = descriptor switch { 0 => _stdin!, _ when Descriptors.TryGetValue(descriptor, out Stream? value) => value, _ => throw new IOException("Invalid descriptor.") };
            if (!stream.CanRead) throw new IOException("Descriptor is not readable.");
            int result = stream.Read(new Span<byte>(buffer, (int)count));
            _errno = 0;
            return result;
        }
        catch (Exception ex) { return FailLong(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint Write(int descriptor, byte* buffer, nuint count) => WriteManaged(descriptor, buffer, count);

    public static nint WriteManaged(int descriptor, byte* buffer, nuint count)
    {
        try
        {
            if (buffer == null || count > int.MaxValue) throw new ArgumentException("Invalid buffer.");
            Stream stream = descriptor switch { 1 => _stdout!, 2 => _stderr!, _ when Descriptors.TryGetValue(descriptor, out Stream? value) => value, _ => throw new IOException("Invalid descriptor.") }; if (!stream.CanWrite) throw new IOException("Descriptor is not writable.");
            stream.Write(new ReadOnlySpan<byte>(buffer, (int)count));
            stream.Flush();
            _errno = 0;
            return (nint)count;
        }
        catch (Exception ex) { return FailLong(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static long Seek(int descriptor, long offset, int origin)
    {
        try
        {
            if (!Descriptors.TryGetValue(descriptor, out Stream? stream) || !stream.CanSeek) throw new IOException("Descriptor cannot seek.");
            if (origin < 0 || origin > 2) throw new ArgumentException("Invalid seek origin.");
            long result = stream.Seek(offset, (SeekOrigin)origin);
            _errno = 0;
            return result;
        }
        catch (Exception ex) { Fail(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static long Tell(int descriptor)
    {
        try
        {
            if (!Descriptors.TryGetValue(descriptor, out Stream? stream) || !stream.CanSeek) throw new IOException("Descriptor cannot seek.");
            _errno = 0;
            return stream.Position;
        }
        catch (Exception ex) { Fail(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static long GetSize(int descriptor)
    {
        try
        {
            if (!Descriptors.TryGetValue(descriptor, out Stream? stream) || !stream.CanSeek) throw new IOException("Descriptor has no size.");
            _errno = 0;
            return stream.Length;
        }
        catch (Exception ex) { Fail(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Exists(byte* pathPointer)
    {
        try { string path = Resolve(ReadString(pathPointer)); _errno = 0; return FileSystemManager.FileExists(path) || FileSystemManager.DirectoryExists(path) ? 1 : 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int IsDirectory(byte* pathPointer)
    {
        try { string path = Resolve(ReadString(pathPointer)); _errno = 0; return FileSystemManager.DirectoryExists(path) ? 1 : 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int ChangeDirectory(byte* pathPointer)
    {
        try
        {
            string path = Resolve(ReadString(pathPointer));
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException();
            if (!PermissionManager.CanEnter(path)) throw new UnauthorizedAccessException();
            _currentDirectory = path;
            _errno = 0;
            return 0;
        }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nuint GetCurrentDirectory(byte* buffer, nuint capacity)
    {
        try
        {
            byte[] data = Utf8.GetBytes(_currentDirectory + "\0");
            if (buffer == null && capacity != 0) throw new ArgumentNullException(nameof(buffer));
            int count = (int)Math.Min((nuint)data.Length, capacity);
            if (count > 0) data.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
            _errno = 0;
            return (nuint)data.Length;
        }
        catch (Exception ex) { Fail(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int CreateDirectory(byte* pathPointer)
    {
        try { FileSystemManager.CreateDirectory(Resolve(ReadString(pathPointer))); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int DeleteDirectory(byte* pathPointer, int recursive)
    {
        try { FileSystemManager.DeleteDirectory(Resolve(ReadString(pathPointer)), recursive != 0); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int CreateFile(byte* pathPointer)
    {
        try { FileSystemManager.CreateFile(Resolve(ReadString(pathPointer))); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int DeleteFile(byte* pathPointer)
    {
        try { FileSystemManager.DeleteFile(Resolve(ReadString(pathPointer))); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint ReadFile(byte* pathPointer, byte* buffer, nuint capacity)
    {
        try { byte[] data = FileSystemManager.ReadBytes(Resolve(ReadString(pathPointer))); int required = CopyToBuffer(data, buffer, capacity); _errno = 0; return required; }
        catch (Exception ex) { return FailLong(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int WriteFile(byte* pathPointer, byte* dataPointer, nuint length)
    {
        try
        {
            if (dataPointer == null || length > int.MaxValue) throw new ArgumentException("Invalid buffer.");
            FileSystemManager.WriteBytes(Resolve(ReadString(pathPointer)), new ReadOnlySpan<byte>(dataPointer, (int)length).ToArray());
            _errno = 0;
            return 0;
        }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int AppendFile(byte* pathPointer, byte* dataPointer, nuint length)
    {
        try
        {
            if (dataPointer == null || length > int.MaxValue) throw new ArgumentException("Invalid buffer.");
            string path = Resolve(ReadString(pathPointer));
            using Stream stream = FileSystemManager.OpenStream(path, FileMode.Append, FileAccess.Write, _currentDirectory);
            stream.Write(new ReadOnlySpan<byte>(dataPointer, (int)length));
            _errno = 0;
            return 0;
        }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int CopyFile(byte* sourcePointer, byte* destinationPointer, int overwrite)
    {
        try { FileSystemManager.CopyFile(Resolve(ReadString(sourcePointer)), Resolve(ReadString(destinationPointer)), overwrite != 0); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int MoveFile(byte* sourcePointer, byte* destinationPointer, int overwrite)
    {
        try { FileSystemManager.MoveFile(Resolve(ReadString(sourcePointer)), Resolve(ReadString(destinationPointer)), overwrite != 0); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static unsafe int GetMetadata(byte* pathPointer, ElfSyscalls.ElfFileMetadata* metadata)
    {
        try
        {
            if (pathPointer == null) throw new ArgumentNullException(nameof(pathPointer));
            if (metadata == null) throw new ArgumentNullException(nameof(metadata));

            string resolvedPath = Resolve(ReadString(pathPointer));
            FileSystemManager.FileMetadata value = FileSystemManager.GetMetadata(resolvedPath);

            metadata->IsDirectory = value.IsDirectory ? 1 : 0;
            metadata->Length = value.Length;
            metadata->CreationTimeUnixSeconds = new DateTimeOffset(value.CreationTimeUtc).ToUnixTimeSeconds();
            metadata->LastWriteTimeUnixSeconds = new DateTimeOffset(value.LastWriteTimeUtc).ToUnixTimeSeconds();

            _errno = 0;
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int SetLastWriteTime(byte* pathPointer, long unixSeconds)
    {
        try { FileSystemManager.SetLastWriteTimeUtc(Resolve(ReadString(pathPointer)), DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime); _errno = 0; return 0; }
        catch (Exception ex) { return Fail(ex); }
    }

    private static nint ListDirectory(byte* pathPointer, byte* buffer, nuint capacity, bool directories)
    {
        try
        {
            string path = Resolve(ReadString(pathPointer));
            string[] entries = directories ? FileSystemManager.GetDirectories(path) : FileSystemManager.GetFiles(path);
            using MemoryStream memory = new();
            foreach (string entry in entries) { byte[] bytes = Utf8.GetBytes(entry); memory.Write(bytes); memory.WriteByte(0); }
            byte[] data = memory.ToArray();
            if (buffer == null && capacity != 0) throw new ArgumentNullException(nameof(buffer));
            int count = (int)Math.Min((nuint)data.Length, capacity);
            if (count > 0) data.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
            _errno = 0;
            return data.Length;
        }
        catch (Exception ex) { return FailLong(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint GetFiles(byte* pathPointer, byte* buffer, nuint capacity) => ListDirectory(pathPointer, buffer, capacity, false);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint GetDirectories(byte* pathPointer, byte* buffer, nuint capacity) => ListDirectory(pathPointer, buffer, capacity, true);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int GetErrno() => _errno;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Flush(int descriptor)
    {
        try
        {
            Stream stream = descriptor switch
            {
                1 => _stdout!,
                2 => _stderr!,
                _ when Descriptors.TryGetValue(descriptor, out Stream? value) => value,
                _ => throw new IOException("Invalid descriptor.")
            };

            stream.Flush();
            _errno = 0;
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex);
        }
    }
}