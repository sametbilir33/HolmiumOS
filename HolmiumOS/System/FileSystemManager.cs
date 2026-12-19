namespace HolmiumOS.System
{
    public static class FileSystemManager
    {
        private static string currentDirectory = "/";

        private static readonly Random deviceRandom = new Random();

        private const string DevNull = "/dev/null";
        private const string DevZero = "/dev/zero";
        private const string DevRandom = "/dev/random";

        private static readonly List<Action> subscribers = new List<Action>();
        private static bool changePending = false;

        public static string CurrentDirectory
        {
            get => currentDirectory;
            set => currentDirectory = string.IsNullOrWhiteSpace(value) ? "/" : NormalizePath(value);
        }

        public static void Subscribe(Action callback)
        {
            if (callback is not null && !subscribers.Contains(callback))
                subscribers.Add(callback);
        }

        public static void Unsubscribe(Action callback)
        {
            subscribers.Remove(callback);
        }

        public static void NotifyChanged()
        {
            changePending = true;
            GUI.DesktopManager.RefreshIcons();
        }

        public static void Dispatch()
        {
            if (!changePending)
                return;

            changePending = false;

            Action[] snapshot = subscribers.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                try { snapshot[i](); }
                catch { }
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

        public static FileMetadata GetMetadata(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                throw new IOException("Sanal aygit dosyalarinin dosya metadata bilgisi yoktur.");

            if (!PermissionManager.CanRead(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (Directory.Exists(virtualPath))
            {
                DirectoryInfo info = new DirectoryInfo(virtualPath);
                return new FileMetadata(true, 0, info.CreationTimeUtc, info.LastWriteTimeUtc);
            }

            if (File.Exists(virtualPath))
            {
                FileInfo info = new FileInfo(virtualPath);
                return new FileMetadata(false, info.Length, info.CreationTimeUtc, info.LastWriteTimeUtc);
            }

            throw new FileNotFoundException("Dosya veya dizin bulunamadi.", virtualPath);
        }

        public static void SetLastWriteTimeUtc(string path, DateTime time)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                throw new IOException("Sanal aygit dosyalarinin metadata bilgisi degistirilemez.");

            if (!PermissionManager.CanWrite(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (Directory.Exists(virtualPath))
                Directory.SetLastWriteTimeUtc(virtualPath, time);
            else if (File.Exists(virtualPath))
                File.SetLastWriteTimeUtc(virtualPath, time);
            else
                throw new FileNotFoundException("Dosya veya dizin bulunamadi.", virtualPath);

            NotifyChanged();
        }

        public static string ResolvePath(string path) => ResolvePath(path, CurrentDirectory);

        public static string ResolvePath(string path, string currentDirectory)
        {
            if (string.IsNullOrWhiteSpace(path)) return NormalizePath(currentDirectory);
            path = path.Trim();
            if (path == "~") return NormalizePath(UserManager.HomeDirectory);
            if (path.StartsWith("~/", StringComparison.Ordinal)) return CombinePath(UserManager.HomeDirectory, path.Substring(2));
            if (path == ".") return NormalizePath(currentDirectory);
            if (path == "..") return GetParentDirectory(currentDirectory);
            if (path.StartsWith("../", StringComparison.Ordinal))
            {
                string resolved = NormalizePath(currentDirectory);
                while (path.StartsWith("../", StringComparison.Ordinal)) { resolved = GetParentDirectory(resolved); path = path.Substring(3); }
                if (path == "..") return GetParentDirectory(resolved);
                if (path.Length == 0) return resolved;
                return CombinePath(resolved, path);
            }
            if (path.StartsWith("/", StringComparison.Ordinal)) return NormalizePath(path);
            return CombinePath(currentDirectory, path);
        }

        private static string CombinePath(string basePath, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return NormalizePath(basePath);
            if (relativePath.StartsWith("/", StringComparison.Ordinal)) return NormalizePath(relativePath);
            if (string.IsNullOrEmpty(basePath) || basePath == "/") return NormalizePath("/" + relativePath);

            return NormalizePath(basePath.TrimEnd('/') + "/" + relativePath);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "/";

            string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "/";

            string[] normalized = new string[parts.Length];
            int count = 0;

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];

                if (part == ".") continue;

                if (part == "..")
                {
                    if (count > 0) count--;
                    continue;
                }

                normalized[count++] = part;
            }

            if (count == 0) return "/";

            string result = "/";

            for (int i = 0; i < count; i++)
            {
                if (i > 0) result += "/";
                result += normalized[i];
            }

            return result;
        }

        private static string GetParentDirectory(string path)
        {
            string normalized = NormalizePath(path);
            if (normalized == "/") return "/";

            int index = normalized.LastIndexOf('/');
            if (index <= 0) return "/";

            return normalized.Substring(0, index);
        }

        public static bool IsDeviceFile(string path)
        {
            return path.Equals(DevNull, StringComparison.OrdinalIgnoreCase) ||
                   path.Equals(DevZero, StringComparison.OrdinalIgnoreCase) ||
                   path.Equals(DevRandom, StringComparison.OrdinalIgnoreCase);
        }

        public static bool DirectoryExists(string path)
        {
            return Directory.Exists(ResolvePath(path));
        }

        public static bool FileExists(string path)
        {
            string virtualPath = ResolvePath(path);
            return IsDeviceFile(virtualPath) || File.Exists(virtualPath);
        }

        public static bool ChangeDirectory(string path)
        {
            string virtualPath = ResolvePath(path);

            if (!PermissionManager.CanEnter(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (!Directory.Exists(virtualPath)) return false;

            CurrentDirectory = virtualPath;
            return true;
        }

        public static void CreateDirectory(string path)
        {
            string virtualPath = ResolvePath(path);

            if (!PermissionManager.CanCreate(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (Directory.Exists(virtualPath) || File.Exists(virtualPath))
                throw new IOException("Ayni adda dosya veya klasor zaten var.");

            Directory.CreateDirectory(virtualPath);
            NotifyChanged();
        }

        public static void DeleteDirectory(string path, bool recursive = true)
        {
            string virtualPath = ResolvePath(path);

            if (!PermissionManager.CanDelete(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (!Directory.Exists(virtualPath))
                throw new DirectoryNotFoundException();

            Directory.Delete(virtualPath, recursive);
            NotifyChanged();
        }

        public static void CreateFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                throw new IOException("Bu bir aygit dosyasidir, olusturulamaz.");

            if (!PermissionManager.CanCreate(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (File.Exists(virtualPath))
                throw new IOException("Dosya zaten var.");

            File.Create(virtualPath).Dispose();
            NotifyChanged();
        }

        public static void DeleteFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                throw new IOException("Bu bir aygit dosyasidir, silinemez.");

            if (!PermissionManager.CanDelete(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (!File.Exists(virtualPath))
                throw new FileNotFoundException();

            File.Delete(virtualPath);
            NotifyChanged();
        }

        public static string ReadFile(string path)
        {
            string virtualPath = ResolvePath(path);

            if (virtualPath.Equals(DevNull, StringComparison.OrdinalIgnoreCase)) return string.Empty;
            if (virtualPath.Equals(DevZero, StringComparison.OrdinalIgnoreCase)) return new string('0', 64);

            if (virtualPath.Equals(DevRandom, StringComparison.OrdinalIgnoreCase))
            {
                char[] chars = new char[32];

                for (int i = 0; i < chars.Length; i++)
                    chars[i] = (char)('0' + deviceRandom.Next(0, 10));

                return new string(chars);
            }

            if (!PermissionManager.CanRead(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (!File.Exists(virtualPath))
                throw new FileNotFoundException();

            return File.ReadAllText(virtualPath);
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
                lock (deviceRandom)
                    deviceRandom.NextBytes(data);
                return data;
            }

            if (!PermissionManager.CanRead(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            if (!File.Exists(virtualPath))
                throw new FileNotFoundException();

            return File.ReadAllBytes(virtualPath);
        }

        public static Stream OpenStream(string path, FileMode mode, FileAccess access, string? currentDirectory = null)
        {
            string virtualPath = ResolvePath(path, currentDirectory ?? CurrentDirectory);
            if (IsDeviceFile(virtualPath)) return new DeviceFileStream(virtualPath, access);
            bool existed = File.Exists(virtualPath);
            if (access == FileAccess.Read)
            {
                if (!PermissionManager.CanRead(virtualPath)) throw new UnauthorizedAccessException("Erisim reddedildi.");
                if (!existed && mode != FileMode.OpenOrCreate) throw new FileNotFoundException();
                if (mode != FileMode.Open && mode != FileMode.OpenOrCreate) throw new ArgumentException("Okuma icin gecersiz FileMode.");
            }
            else if (existed ? !PermissionManager.CanWrite(virtualPath) : !PermissionManager.CanCreate(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");
            Stream stream = new FileStream(virtualPath, mode, access);
            if (access != FileAccess.Read) NotifyChanged();
            return stream;
        }

        public static void WriteFile(string path, string content)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath)) return;

            if (!PermissionManager.CanWrite(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            File.WriteAllText(virtualPath, content);

            NotifyChanged();
        }

        public static void WriteBytes(string path, byte[] data)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath))
                return;

            if (!PermissionManager.CanWrite(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            File.WriteAllBytes(virtualPath, data);

            NotifyChanged();
        }

        public static void AppendFile(string path, string content)
        {
            string virtualPath = ResolvePath(path);

            if (IsDeviceFile(virtualPath)) return;

            if (!PermissionManager.CanWrite(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            File.AppendAllText(virtualPath, content);

            NotifyChanged();
        }

        public static void CopyFile(string source, string destination, bool overwrite = true)
        {
            string sourceVirtual = ResolvePath(source);
            string destinationVirtual = ResolvePath(destination);

            if (IsDeviceFile(sourceVirtual) || IsDeviceFile(destinationVirtual))
                throw new IOException("Aygit dosyalari kopyalanamaz.");

            if (string.Equals(sourceVirtual, destinationVirtual, StringComparison.Ordinal))
                throw new IOException("Kaynak ve hedef ayni dosya.");

            if (!File.Exists(sourceVirtual))
                throw new FileNotFoundException("Kaynak dosya bulunamadi.", sourceVirtual);

            if (!PermissionManager.CanRead(sourceVirtual))
                throw new UnauthorizedAccessException("Kaynak dosya okunamiyor.");

            if (Directory.Exists(destinationVirtual))
                throw new IOException("Hedef bir klasor.");

            bool destinationExists = File.Exists(destinationVirtual);

            if (destinationExists && !overwrite)
                throw new IOException("Hedef dosya zaten mevcut.");

            if (destinationExists ? !PermissionManager.CanWrite(destinationVirtual) : !PermissionManager.CanCreate(destinationVirtual))
                throw new UnauthorizedAccessException("Hedef dosyaya yazma izni yok.");

            File.Copy(sourceVirtual, destinationVirtual, overwrite);
            NotifyChanged();
        }

        public static void MoveFile(string source, string destination, bool overwrite = true)
        {
            string sourceVirtual = ResolvePath(source);
            string destinationVirtual = ResolvePath(destination);

            if (IsDeviceFile(sourceVirtual) || IsDeviceFile(destinationVirtual))
                throw new IOException("Aygit dosyalari tasinamaz.");

            if (string.Equals(sourceVirtual, destinationVirtual, StringComparison.Ordinal))
                throw new IOException("Kaynak ve hedef ayni dosya.");

            if (!File.Exists(sourceVirtual))
                throw new FileNotFoundException("Kaynak dosya bulunamadi.", sourceVirtual);

            if (!PermissionManager.CanRead(sourceVirtual))
                throw new UnauthorizedAccessException("Kaynak dosya okunamiyor.");

            if (!PermissionManager.CanDelete(sourceVirtual))
                throw new UnauthorizedAccessException("Kaynak dosya silinemiyor.");

            if (Directory.Exists(destinationVirtual))
                throw new IOException("Hedef bir klasor.");

            bool destinationExists = File.Exists(destinationVirtual);

            if (destinationExists && !overwrite)
                throw new IOException("Hedef dosya zaten mevcut.");

            if (destinationExists ? !PermissionManager.CanWrite(destinationVirtual) : !PermissionManager.CanCreate(destinationVirtual))
                throw new UnauthorizedAccessException("Hedef dosyaya yazma izni yok.");

            File.Copy(sourceVirtual, destinationVirtual, overwrite);
            File.Delete(sourceVirtual);
            NotifyChanged();
        }

        public static string[] GetFiles(string? path = null)
        {
            string virtualPath = ResolvePath(path ?? "");

            if (!PermissionManager.CanRead(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            return Directory.GetFiles(virtualPath);
        }


        public static string[] GetDirectories(string? path = null)
        {
            string virtualPath = ResolvePath(path ?? "");

            if (!PermissionManager.CanRead(virtualPath))
                throw new UnauthorizedAccessException("Erisim reddedildi.");

            string[] existingDirectories = Directory.GetDirectories(virtualPath);
            List<string> directories = [.. existingDirectories];
            HashSet<string> knownDirectories = new HashSet<string>(existingDirectories, StringComparer.OrdinalIgnoreCase);

            foreach (var mount in Storage.StorageManager.MountedFileSystems)
            {
                string mountPath = NormalizePath(mount.MountPoint);
                if (mountPath == "/" || mountPath == virtualPath)
                    continue;

                int separator = mountPath.LastIndexOf('/');
                string parentPath = separator <= 0 ? "/" : mountPath.Substring(0, separator);

                if (string.Equals(parentPath, virtualPath, StringComparison.OrdinalIgnoreCase) && knownDirectories.Add(mountPath))
                    directories.Add(mountPath);
            }

            return directories.ToArray();
        }

    }
}