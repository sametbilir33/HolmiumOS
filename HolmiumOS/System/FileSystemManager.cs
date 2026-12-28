using System.Security.Cryptography;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public static class FileSystemManager
    {
        private const string LogSource = "FileSystemManager";

        private static readonly object stateLock = new object();

        private static string currentDirectory = "/";

        private const string DevNull = "/dev/null";
        private const string DevZero = "/dev/zero";
        private const string DevRandom = "/dev/random";

        private static readonly List<Action> subscribers = new List<Action>();
        private static bool changePending = false;

        public static string CurrentDirectory
        {
            get
            {
                lock (stateLock)
                    return currentDirectory;
            }
            set
            {
                string normalized = string.IsNullOrWhiteSpace(value) ? "/" : NormalizePath(value);
                lock (stateLock)
                    currentDirectory = normalized;
            }
        }

        public static void Subscribe(Action callback)
        {
            if (callback is null)
                return;

            lock (stateLock)
            {
                if (!subscribers.Contains(callback))
                    subscribers.Add(callback);
            }
        }

        public static void Unsubscribe(Action callback)
        {
            if (callback is null)
                return;

            lock (stateLock)
                subscribers.Remove(callback);
        }

        public static void NotifyChanged()
        {
            lock (stateLock)
                changePending = true;

            GUI.DesktopManager.RefreshIcons();
        }

        public static void Dispatch()
        {
            Action[] snapshot;

            lock (stateLock)
            {
                if (!changePending)
                    return;

                changePending = false;
                snapshot = subscribers.ToArray();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                try
                {
                    snapshot[i]();
                }
                catch (Exception ex)
                {
                    LogManager.Error(LogSource, $"Subscriber hatasi: {ex.Message}");
                }
            }
        }

        public readonly struct FileMetadata
        {
            public bool IsDirectory { get; }
            public long Length { get; }
            public DateTime CreationTimeUtc { get; }
            public DateTime LastWriteTimeUtc { get; }

            public FileMetadata(bool isDirectory, long length, DateTime creationTimeUtc, DateTime lastWriteTimeUtc)
            {
                IsDirectory = isDirectory;
                Length = length;
                CreationTimeUtc = creationTimeUtc;
                LastWriteTimeUtc = lastWriteTimeUtc;
            }
        }

        public static bool TryGetMetadata(string path, out FileMetadata metadata)
        {
            metadata = default;
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Sanal aygit dosyasinin metadata bilgisi yok: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Metadata okuma izni reddedildi: {virtualPath}");
                return false;
            }

            try
            {
                if (Directory.Exists(virtualPath))
                {
                    DirectoryInfo info = new DirectoryInfo(virtualPath);
                    metadata = new FileMetadata(true, 0, info.CreationTimeUtc, info.LastWriteTimeUtc);
                    return true;
                }

                if (File.Exists(virtualPath))
                {
                    FileInfo info = new FileInfo(virtualPath);
                    metadata = new FileMetadata(false, info.Length, info.CreationTimeUtc, info.LastWriteTimeUtc);
                    return true;
                }

                LogManager.Warning(LogSource, $"Dosya veya dizin bulunamadi: {virtualPath}");
                return false;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"GetMetadata hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool TrySetLastWriteTimeUtc(string path, DateTime time)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Sanal aygit dosyasinin metadata bilgisi degistirilemez: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanWrite(virtualPath))
            {
                LogManager.Warning(LogSource, $"Metadata yazma izni reddedildi: {virtualPath}");
                return false;
            }

            try
            {
                if (Directory.Exists(virtualPath))
                    Directory.SetLastWriteTimeUtc(virtualPath, time);
                else if (File.Exists(virtualPath))
                    File.SetLastWriteTimeUtc(virtualPath, time);
                else
                {
                    LogManager.Warning(LogSource, $"Dosya veya dizin bulunamadi: {virtualPath}");
                    return false;
                }

                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"SetLastWriteTimeUtc hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static FileMetadata GetMetadata(string path)
        {
            if (TryGetMetadata(path, out FileMetadata metadata))
                return metadata;

            throw new IOException($"Metadata okunamadi: {path}");
        }

        public static void SetLastWriteTimeUtc(string path, DateTime time)
        {
            if (!TrySetLastWriteTimeUtc(path, time))
                throw new IOException($"Dosya zamani degistirilemedi: {path}");
        }

        public static string ResolvePath(string path) => ResolvePath(path, CurrentDirectory);

        public static string ResolvePath(string path, string currentDirectory)
        {
            if (string.IsNullOrWhiteSpace(path))
                return NormalizePath(currentDirectory);

            path = path.Trim();

            if (path == "~")
                return NormalizePath(UserManager.HomeDirectory);

            if (path.StartsWith("~/", StringComparison.Ordinal))
                return CombinePath(UserManager.HomeDirectory, path.Substring(2));

            if (path == ".")
                return NormalizePath(currentDirectory);

            if (path == "..")
                return GetParentDirectory(currentDirectory);

            if (path.StartsWith("../", StringComparison.Ordinal))
            {
                string resolved = NormalizePath(currentDirectory);
                while (path.StartsWith("../", StringComparison.Ordinal))
                {
                    resolved = GetParentDirectory(resolved);
                    path = path.Substring(3);
                }

                if (path == "..")
                    return GetParentDirectory(resolved);

                if (path.Length == 0)
                    return resolved;

                return CombinePath(resolved, path);
            }

            if (path.StartsWith("/", StringComparison.Ordinal))
                return NormalizePath(path);

            return CombinePath(currentDirectory, path);
        }

        private static string CombinePath(string basePath, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
                return NormalizePath(basePath);

            if (relativePath.StartsWith("/", StringComparison.Ordinal))
                return NormalizePath(relativePath);

            if (string.IsNullOrEmpty(basePath) || basePath == "/")
                return NormalizePath("/" + relativePath);

            return NormalizePath(basePath.TrimEnd('/') + "/" + relativePath);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "/";

            string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return "/";

            string[] normalized = new string[parts.Length];
            int count = 0;

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part == ".")
                    continue;

                if (part == "..")
                {
                    if (count > 0)
                        count--;
                    continue;
                }

                normalized[count++] = part;
            }

            if (count == 0)
                return "/";

            return "/" + string.Join("/", normalized, 0, count);
        }

        private static string GetParentDirectory(string path)
        {
            string normalized = NormalizePath(path);
            if (normalized == "/")
                return "/";

            int index = normalized.LastIndexOf('/');
            if (index <= 0)
                return "/";

            return normalized.Substring(0, index);
        }

        private static bool EnsureParentDirectory(string filePath)
        {
            string parent = GetParentDirectory(filePath);
            if (Directory.Exists(parent))
                return true;

            List<string> missingDirectories = new List<string>();
            string current = parent;

            while (current != "/" && !Directory.Exists(current))
            {
                if (!PermissionManager.CanCreate(current))
                {
                    LogManager.Warning(LogSource, $"Ust dizin olusturma izni reddedildi: {current}");
                    return false;
                }

                missingDirectories.Add(current);
                current = GetParentDirectory(current);
            }

            if (!Directory.Exists(current))
                return false;

            try
            {
                for (int i = missingDirectories.Count - 1; i >= 0; i--)
                    Directory.CreateDirectory(missingDirectories[i]);

                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"Ust dizin olusturma hatasi ({parent}): {ex.Message}");
                return false;
            }
        }

        public static bool IsDeviceFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            string normalized = NormalizePath(path);
            return normalized.Equals(DevNull, StringComparison.OrdinalIgnoreCase) ||
                   normalized.Equals(DevZero, StringComparison.OrdinalIgnoreCase) ||
                   normalized.Equals(DevRandom, StringComparison.OrdinalIgnoreCase);
        }

        public static bool DirectoryExists(string path)
        {
            string virtualPath = ResolvePath(path);
            return !IsDeviceFile(virtualPath) && Directory.Exists(virtualPath);
        }

        public static bool FileExists(string path)
        {
            string virtualPath = ResolvePath(path);
            return IsDeviceFile(virtualPath) || File.Exists(virtualPath);
        }

        public static bool ChangeDirectory(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Sanal aygit dosyasina gecis yapilamaz: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanEnter(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin giris izni reddedildi: {virtualPath}");
                return false;
            }

            if (!Directory.Exists(virtualPath))
                return false;

            CurrentDirectory = virtualPath;
            return true;
        }

        public static bool CreateDirectory(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Sanal aygit dizini olusturulamaz: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanCreate(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin olusturma izni reddedildi: {virtualPath}");
                return false;
            }

            if (Directory.Exists(virtualPath) || File.Exists(virtualPath))
            {
                LogManager.Warning(LogSource, $"Ayni adda dosya veya klasor zaten var: {virtualPath}");
                return false;
            }

            try
            {
                Directory.CreateDirectory(virtualPath);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"CreateDirectory hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool DeleteDirectory(string path, bool recursive = true)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Sanal aygit dizini silinemez: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanDelete(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin silme izni reddedildi: {virtualPath}");
                return false;
            }

            if (!Directory.Exists(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin bulunamadi: {virtualPath}");
                return false;
            }

            try
            {
                Directory.Delete(virtualPath, recursive);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"DeleteDirectory hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool CreateFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                return false;

            if (!PermissionManager.CanCreate(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya olusturma izni reddedildi: {virtualPath}");
                return false;
            }

            if (File.Exists(virtualPath) || Directory.Exists(virtualPath))
                return false;

            if (!EnsureParentDirectory(virtualPath))
                return false;

            try
            {
                using (File.Create(virtualPath)) { }
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"CreateFile hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool DeleteFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
            {
                LogManager.Warning(LogSource, $"Aygit dosyasi silinemez: {virtualPath}");
                return false;
            }

            if (!PermissionManager.CanDelete(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya silme izni reddedildi: {virtualPath}");
                return false;
            }

            if (!File.Exists(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya bulunamadi: {virtualPath}");
                return false;
            }

            try
            {
                File.Delete(virtualPath);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"DeleteFile hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static string ReadFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (virtualPath.Equals(DevNull, StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            if (virtualPath.Equals(DevZero, StringComparison.OrdinalIgnoreCase))
                return new string('0', 64);

            if (virtualPath.Equals(DevRandom, StringComparison.OrdinalIgnoreCase))
            {
                byte[] raw = new byte[32];
                RandomNumberGenerator.Fill(raw);
                char[] chars = new char[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                    chars[i] = (char)('0' + (raw[i] % 10));
                return new string(chars);
            }

            if (!PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya okuma izni reddedildi: {virtualPath}");
                return string.Empty;
            }

            if (!File.Exists(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya bulunamadi: {virtualPath}");
                return string.Empty;
            }

            try
            {
                return File.ReadAllText(virtualPath);
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"ReadFile hatasi ({virtualPath}): {ex.Message}");
                return string.Empty;
            }
        }

        public static byte[] ReadBytes(string path)
        {
            string virtualPath = ResolvePath(path);

            if (virtualPath.Equals(DevNull, StringComparison.OrdinalIgnoreCase))
                return Array.Empty<byte>();

            if (virtualPath.Equals(DevZero, StringComparison.OrdinalIgnoreCase))
                return new byte[64];

            if (virtualPath.Equals(DevRandom, StringComparison.OrdinalIgnoreCase))
            {
                byte[] data = new byte[32];
                RandomNumberGenerator.Fill(data);
                return data;
            }

            if (!PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Bayt okuma izni reddedildi: {virtualPath}");
                return Array.Empty<byte>();
            }

            if (!File.Exists(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya bulunamadi: {virtualPath}");
                return Array.Empty<byte>();
            }

            try
            {
                return File.ReadAllBytes(virtualPath);
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"ReadBytes hatasi ({virtualPath}): {ex.Message}");
                return Array.Empty<byte>();
            }
        }

        public static Stream? OpenStream(string path, FileMode mode, FileAccess access, string? currentDirectory = null)
        {
            string virtualPath = ResolvePath(path, currentDirectory ?? CurrentDirectory);

            if (IsDeviceFile(virtualPath))
                return new DeviceFileStream(virtualPath, access);

            bool existed = File.Exists(virtualPath);
            bool wantsRead = access != FileAccess.Write;
            bool wantsWrite = access != FileAccess.Read;

            if (Directory.Exists(virtualPath))
                return null;

            if (!existed && (mode == FileMode.Open || mode == FileMode.Truncate))
            {
                LogManager.Warning(LogSource, $"Stream acilamadi, dosya bulunamadi: {virtualPath}");
                return null;
            }

            if (existed && mode == FileMode.CreateNew)
            {
                LogManager.Warning(LogSource, $"Dosya zaten mevcut: {virtualPath}");
                return null;
            }

            if (wantsRead && existed && !PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Stream okuma izni reddedildi: {virtualPath}");
                return null;
            }

            if (wantsWrite)
            {
                if (existed)
                {
                    if (!PermissionManager.CanWrite(virtualPath))
                    {
                        LogManager.Warning(LogSource, $"Stream yazma izni reddedildi: {virtualPath}");
                        return null;
                    }
                }
                else
                {
                    if (!PermissionManager.CanCreate(virtualPath))
                    {
                        LogManager.Warning(LogSource, $"Stream olusturma izni reddedildi: {virtualPath}");
                        return null;
                    }
                }
            }
            else if (!existed)
            {
                if (mode != FileMode.OpenOrCreate || !PermissionManager.CanCreate(virtualPath))
                    return null;
            }

            if (!existed && !EnsureParentDirectory(virtualPath))
                return null;

            try
            {
                FileStream stream = new FileStream(virtualPath, mode, access, FileShare.Read);

                if (wantsWrite)
                    NotifyChanged();

                return stream;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"OpenStream hatasi ({virtualPath}): {ex.Message}");
                return null;
            }
        }

        public static bool WriteFile(string path, string content)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                return true;

            bool exists = File.Exists(virtualPath);
            if (Directory.Exists(virtualPath))
                return false;

            if (exists ? !PermissionManager.CanWrite(virtualPath) : !PermissionManager.CanCreate(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dosya yazma izni reddedildi: {virtualPath}");
                return false;
            }

            if (!EnsureParentDirectory(virtualPath))
                return false;

            try
            {
                File.WriteAllText(virtualPath, content);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"WriteFile hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool WriteBytes(string path, byte[] data)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                return true;

            bool exists = File.Exists(virtualPath);
            if (Directory.Exists(virtualPath))
                return false;

            if (exists ? !PermissionManager.CanWrite(virtualPath) : !PermissionManager.CanCreate(virtualPath))
                return false;

            if (!EnsureParentDirectory(virtualPath))
                return false;

            try
            {
                File.WriteAllBytes(virtualPath, data);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"WriteBytes hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool AppendFile(string path, string content)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                return true;

            bool exists = File.Exists(virtualPath);
            if (Directory.Exists(virtualPath))
                return false;

            if (exists ? !PermissionManager.CanWrite(virtualPath) : !PermissionManager.CanCreate(virtualPath))
                return false;

            if (!EnsureParentDirectory(virtualPath))
                return false;

            try
            {
                File.AppendAllText(virtualPath, content);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"AppendFile hatasi ({virtualPath}): {ex.Message}");
                return false;
            }
        }

        public static bool CopyFile(string source, string destination, bool overwrite = true)
        {
            string sourceVirtual = ResolvePath(source);
            string destinationVirtual = ResolvePath(destination);

            if (IsDeviceFile(sourceVirtual) || IsDeviceFile(destinationVirtual))
            {
                LogManager.Warning(LogSource, $"Aygit dosyalari kopyalanamaz: {sourceVirtual} -> {destinationVirtual}");
                return false;
            }

            if (string.Equals(sourceVirtual, destinationVirtual, StringComparison.OrdinalIgnoreCase))
            {
                LogManager.Warning(LogSource, $"Kaynak ve hedef ayni dosya: {sourceVirtual}");
                return false;
            }

            if (!File.Exists(sourceVirtual))
            {
                LogManager.Warning(LogSource, $"Kaynak dosya bulunamadi: {sourceVirtual}");
                return false;
            }

            if (!PermissionManager.CanRead(sourceVirtual))
            {
                LogManager.Warning(LogSource, $"Kaynak dosya okunamiyor: {sourceVirtual}");
                return false;
            }

            if (Directory.Exists(destinationVirtual))
            {
                LogManager.Warning(LogSource, $"Hedef bir klasor: {destinationVirtual}");
                return false;
            }

            bool destinationExists = File.Exists(destinationVirtual);
            if (destinationExists && !overwrite)
            {
                LogManager.Warning(LogSource, $"Hedef dosya zaten mevcut: {destinationVirtual}");
                return false;
            }

            bool canAccessDest = destinationExists
                ? PermissionManager.CanWrite(destinationVirtual)
                : PermissionManager.CanCreate(destinationVirtual);

            if (!canAccessDest)
            {
                LogManager.Warning(LogSource, $"Hedef dosyaya yazma izni yok: {destinationVirtual}");
                return false;
            }

            try
            {
                File.Copy(sourceVirtual, destinationVirtual, overwrite);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"CopyFile hatasi ({sourceVirtual} -> {destinationVirtual}): {ex.Message}");
                return false;
            }
        }

        public static bool MoveFile(string source, string destination, bool overwrite = true)
        {
            string sourceVirtual = ResolvePath(source);
            string destinationVirtual = ResolvePath(destination);

            if (IsDeviceFile(sourceVirtual) || IsDeviceFile(destinationVirtual))
            {
                LogManager.Warning(LogSource, $"Aygit dosyalari tasinamaz: {sourceVirtual} -> {destinationVirtual}");
                return false;
            }

            if (string.Equals(sourceVirtual, destinationVirtual, StringComparison.OrdinalIgnoreCase))
            {
                LogManager.Warning(LogSource, $"Kaynak ve hedef ayni dosya: {sourceVirtual}");
                return false;
            }

            if (!File.Exists(sourceVirtual))
            {
                LogManager.Warning(LogSource, $"Kaynak dosya bulunamadi: {sourceVirtual}");
                return false;
            }

            if (!PermissionManager.CanRead(sourceVirtual) || !PermissionManager.CanDelete(sourceVirtual))
            {
                LogManager.Warning(LogSource, $"Kaynak dosya tasinamiyor (izin): {sourceVirtual}");
                return false;
            }

            if (Directory.Exists(destinationVirtual))
            {
                LogManager.Warning(LogSource, $"Hedef bir klasor: {destinationVirtual}");
                return false;
            }

            bool destinationExists = File.Exists(destinationVirtual);
            if (destinationExists && !overwrite)
            {
                LogManager.Warning(LogSource, $"Hedef dosya zaten mevcut: {destinationVirtual}");
                return false;
            }

            bool canAccessDest = destinationExists
                ? PermissionManager.CanWrite(destinationVirtual)
                : PermissionManager.CanCreate(destinationVirtual);

            if (!canAccessDest)
            {
                LogManager.Warning(LogSource, $"Hedef dosyaya yazma izni yok: {destinationVirtual}");
                return false;
            }

            try
            {
                File.Move(sourceVirtual, destinationVirtual, overwrite);
                NotifyChanged();
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"MoveFile hatasi ({sourceVirtual} -> {destinationVirtual}): {ex.Message}");
                return false;
            }
        }

        public static string[] GetFiles(string? path = null)
        {
            string virtualPath = ResolvePath(path ?? "");

            if (IsDeviceFile(virtualPath))
                return Array.Empty<string>();

            if (!PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin okuma izni reddedildi: {virtualPath}");
                return Array.Empty<string>();
            }

            if (!Directory.Exists(virtualPath))
                return Array.Empty<string>();

            try
            {
                return Directory.GetFiles(virtualPath);
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"GetFiles hatasi ({virtualPath}): {ex.Message}");
                return Array.Empty<string>();
            }
        }

        public static string[] GetDirectories(string? path = null)
        {
            string virtualPath = ResolvePath(path ?? "");

            if (IsDeviceFile(virtualPath))
                return Array.Empty<string>();

            if (!PermissionManager.CanRead(virtualPath))
            {
                LogManager.Warning(LogSource, $"Dizin okuma izni reddedildi: {virtualPath}");
                return Array.Empty<string>();
            }

            if (!Directory.Exists(virtualPath))
                return Array.Empty<string>();

            try
            {
                string[] existingDirectories = Directory.GetDirectories(virtualPath);
                List<string> directories = new List<string>(existingDirectories);
                HashSet<string> knownDirectories = new HashSet<string>(existingDirectories, StringComparer.OrdinalIgnoreCase);

                foreach (var mount in Storage.StorageManager.MountedFileSystems)
                {
                    string mountPath = NormalizePath(mount.MountPoint);
                    if (mountPath == "/" || string.Equals(mountPath, virtualPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string parentPath = GetParentDirectory(mountPath);
                    if (string.Equals(parentPath, virtualPath, StringComparison.OrdinalIgnoreCase) && knownDirectories.Add(mountPath))
                        directories.Add(mountPath);
                }

                return directories.ToArray();
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"GetDirectories hatasi ({virtualPath}): {ex.Message}");
                return Array.Empty<string>();
            }
        }
    }
}