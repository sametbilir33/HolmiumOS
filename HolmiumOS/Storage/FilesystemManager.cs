using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Ext2;
using Cosmos.Kernel.System.FileSystem.Fat;
using Cosmos.Kernel.System.FileSystem.Iso9660;
using HolmiumOS.Storage.Models;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.Storage
{
    public static class FilesystemManager
    {
        private const string FatDriverName = "holmium-fat";
        private const string Ext2DriverName = "holmium-ext2";
        private const string IsoDriverName = "holmium-iso9660";
        private static readonly FileSystemKind[] _supportedFileSystems =
        {
            FileSystemKind.Fat,
            FileSystemKind.Ext2,
            FileSystemKind.Iso9660
        };
        private static readonly List<MountedFileSystem> _mounts =
            new List<MountedFileSystem>();
        private static bool _initialized;
        private static int _injectedDriverNumber;

        public static IReadOnlyList<MountedFileSystem> Mounts => _mounts;

        public static bool Initialize()
        {
            if (_initialized)
                return true;

            try
            {
                if (!RegisterFileSystem(FatDriverName, new FatFileSystemType()) ||
                    !RegisterFileSystem(Ext2DriverName, new Ext2FileSystemType()) ||
                    !RegisterFileSystem(IsoDriverName, new Iso9660FileSystemType()))
                {
                    LogManager.Error("FilesystemManager", "Dosya sistemi suruculeri kaydedilemedi.");
                    return false;
                }

                _initialized = true;
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error("FilesystemManager", "Dosya sistemi baslatilamadi: " + ex.Message);
                return false;
            }
        }

        public static bool TryMountIsoDevice(
            DiskInfo disk,
            string mountPoint,
            out MountedFileSystem? mounted,
            out string error)
        {
            mounted = null;
            error = string.Empty;

            if (!EnsureInitialized(out error) ||
                !TryNormalizeMountPoint(mountPoint, out string normalizedMountPoint, out error))
            {
                return false;
            }

            if (!CanMount(disk.Device, null, normalizedMountPoint, out error))
                return false;

            string driverName = NextInjectedDriverName("iso");
            try
            {
                if (!RegisterFileSystem(driverName, new Iso9660FileSystemType(disk.Device)))
                {
                    error = "ISO9660 surucusu kaydedilemedi.";
                    return false;
                }

                if (!VfsManager.TryMount(
                        driverName,
                        "",
                        MountFlags.None,
                        normalizedMountPoint,
                        out VfsMount? vfsMount) ||
                    vfsMount == null)
                {
                    error = "Aygit ISO9660 olarak mount edilemedi.";
                    return false;
                }

                mounted = new MountedFileSystem(
                    FileSystemKind.Iso9660,
                    vfsMount.MountPoint,
                    disk.Device,
                    disk,
                    null,
                    vfsMount.IsReadOnly);
                _mounts.Add(mounted);
                return true;
            }
            catch (Exception ex)
            {
                error = "ISO9660 mount islemi basarisiz: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool TryMountPartition(
            PartitionInfo partition,
            string mountPoint,
            FileSystemKind fileSystem,
            out MountedFileSystem? mounted,
            out string error)
        {
            mounted = null;
            error = string.Empty;

            if (!EnsureInitialized(out error) ||
                !TryNormalizeMountPoint(mountPoint, out string normalizedMountPoint, out error))
            {
                return false;
            }

            if (!TryGetDriverName(fileSystem, out string driverName))
            {
                error = "Desteklenmeyen dosya sistemi turu.";
                return false;
            }

            if (!CanMount(partition.Partition, partition, normalizedMountPoint, out error))
                return false;

            try
            {
                if (!VfsManager.TryMount(
                        driverName,
                        partition.Partition,
                        MountFlags.None,
                        normalizedMountPoint,
                        out VfsMount? vfsMount) ||
                    vfsMount == null)
                {
                    error = fileSystem + " dosya sistemi mount edilemedi.";
                    return false;
                }

                mounted = new MountedFileSystem(
                    fileSystem,
                    vfsMount.MountPoint,
                    partition.Partition,
                    partition.Disk,
                    partition,
                    vfsMount.IsReadOnly);
                _mounts.Add(mounted);
                return true;
            }
            catch (Exception ex)
            {
                error = fileSystem + " mount islemi basarisiz: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool TryDetectAndMount(
            PartitionInfo partition,
            string mountPoint,
            out MountedFileSystem? mounted,
            out string error)
        {
            mounted = null;
            error = string.Empty;

            foreach (FileSystemKind fileSystem in _supportedFileSystems)
            {
                if (TryMountPartition(
                        partition,
                        mountPoint,
                        fileSystem,
                        out mounted,
                        out string mountError))
                {
                    return true;
                }

                error = mountError;
            }

            if (string.IsNullOrEmpty(error))
                error = "Desteklenen dosya sistemi bulunamadi.";

            return false;
        }

        public static bool FormatFat32(
            PartitionInfo partition,
            string volumeLabel,
            out string error)
        {
            error = string.Empty;
            if (!EnsureInitialized(out error))
                return false;

            if (IsPartitionMounted(partition))
            {
                error = "Mount edilmis bolum bicimlendirilemez.";
                return false;
            }

            try
            {
                if (VfsManager.TryFormat(
                        FatDriverName,
                        partition.Partition,
                        new FatFormatOptions
                        {
                            Type = FatType.Fat32,
                            VolumeLabel = volumeLabel
                        }))
                {
                    return true;
                }

                error = "Bolum FAT32 olarak bicimlendirilemedi.";
                return false;
            }
            catch (Exception ex)
            {
                error = "FAT32 bicimlendirme basarisiz: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool FormatExt2(
            PartitionInfo partition,
            string volumeLabel,
            out string error)
        {
            error = string.Empty;
            if (!EnsureInitialized(out error))
                return false;

            if (IsPartitionMounted(partition))
            {
                error = "Mount edilmis bolum bicimlendirilemez.";
                return false;
            }

            try
            {
                if (VfsManager.TryFormat(
                        Ext2DriverName,
                        partition.Partition,
                        new Ext2FormatOptions { VolumeLabel = volumeLabel }))
                {
                    return true;
                }

                error = "Bolum Ext2 olarak bicimlendirilemedi.";
                return false;
            }
            catch (Exception ex)
            {
                error = "Ext2 bicimlendirme basarisiz: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool FormatAndMountLiveFat16(
            IBlockDevice device,
            string mountPoint,
            string volumeLabel,
            out MountedFileSystem? mounted,
            out string error)
        {
            mounted = null;
            error = string.Empty;

            if (!EnsureInitialized(out error) ||
                !TryNormalizeMountPoint(mountPoint, out string normalizedMountPoint, out error))
            {
                return false;
            }

            if (!CanMount(device, null, normalizedMountPoint, out error))
                return false;

            string driverName = NextInjectedDriverName("live-fat");
            try
            {
                if (!RegisterFileSystem(driverName, new FatFileSystemType(device)))
                {
                    error = "Live Mode FAT surucusu kaydedilemedi.";
                    return false;
                }

                if (!VfsManager.TryFormat(
                        driverName,
                        "",
                        new FatFormatOptions
                        {
                            Type = FatType.Fat16,
                            VolumeLabel = volumeLabel
                        }))
                {
                    error = "Live Mode RAM dosya sistemi bicimlendirilemedi.";
                    return false;
                }

                if (!VfsManager.TryMount(
                        driverName,
                        "",
                        MountFlags.None,
                        normalizedMountPoint,
                        out VfsMount? vfsMount) ||
                    vfsMount == null)
                {
                    error = "Live Mode RAM dosya sistemi mount edilemedi.";
                    return false;
                }

                mounted = new MountedFileSystem(
                    FileSystemKind.Fat,
                    vfsMount.MountPoint,
                    device,
                    null,
                    null,
                    vfsMount.IsReadOnly);
                _mounts.Add(mounted);
                return true;
            }
            catch (Exception ex)
            {
                error = "Live Mode dosya sistemi baslatilamadi: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool Unmount(string mountPoint, out string error)
        {
            error = string.Empty;
            if (!TryNormalizeMountPoint(mountPoint, out string normalizedMountPoint, out error))
                return false;

            int mountIndex = FindMountIndex(normalizedMountPoint);
            if (mountIndex < 0)
            {
                error = "Mount noktasi yonetici tarafindan izlenmiyor.";
                return false;
            }

            try
            {
                if (!VfsManager.TryUnmount(normalizedMountPoint))
                {
                    error = "Filesystem mount noktasindan kaldirilamadi: " + normalizedMountPoint;
                    return false;
                }

                _mounts.RemoveAt(mountIndex);
                return true;
            }
            catch (Exception ex)
            {
                error = "Unmount islemi basarisiz: " + ex.Message;
                LogManager.Error("FilesystemManager", error);
                return false;
            }
        }

        public static bool UnmountDisk(DiskInfo disk, out string error)
        {
            error = string.Empty;
            bool succeeded = true;
            MountedFileSystem[] snapshot = _mounts.ToArray();

            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                MountedFileSystem mounted = snapshot[i];
                if (!ReferenceEquals(mounted.Disk?.Device, disk.Device))
                    continue;

                if (string.Equals(
                        mounted.MountPoint,
                        "/mnt",
                        StringComparison.OrdinalIgnoreCase))
                {
                    succeeded = false;
                    if (string.IsNullOrEmpty(error))
                        error = "Aktif sistem kok dizini kaldirilamaz.";
                    continue;
                }

                if (!Unmount(mounted.MountPoint, out string unmountError))
                {
                    succeeded = false;
                    if (string.IsNullOrEmpty(error))
                        error = unmountError;
                }
            }

            return succeeded;
        }

        private static bool EnsureInitialized(out string error)
        {
            if (Initialize())
            {
                error = string.Empty;
                return true;
            }

            error = "FilesystemManager baslatilamadi.";
            return false;
        }

        private static bool RegisterFileSystem(
            string name,
            IVfsFileSystemType fileSystemType)
        {
            return VfsManager.RegisterFileSystem(name, fileSystemType);
        }

        private static string NextInjectedDriverName(string type)
        {
            return "holmium-" + type + "-" + _injectedDriverNumber++;
        }

        private static bool TryGetDriverName(
            FileSystemKind fileSystem,
            out string driverName)
        {
            switch (fileSystem)
            {
                case FileSystemKind.Fat:
                    driverName = FatDriverName;
                    return true;
                case FileSystemKind.Ext2:
                    driverName = Ext2DriverName;
                    return true;
                case FileSystemKind.Iso9660:
                    driverName = IsoDriverName;
                    return true;
                default:
                    driverName = string.Empty;
                    return false;
            }
        }

        private static bool CanMount(
            IBlockDevice device,
            PartitionInfo? partition,
            string mountPoint,
            out string error)
        {
            foreach (MountedFileSystem existing in _mounts)
            {
                if (MountPointsConflict(existing.MountPoint, mountPoint))
                {
                    error = "Mount noktasi baska bir filesystem tarafindan kullaniliyor: " +
                            existing.MountPoint;
                    return false;
                }

                if (partition != null && SamePartition(existing.Partition, partition))
                {
                    error = "Bolum zaten mount edilmis: " + existing.MountPoint;
                    return false;
                }

                if (partition != null &&
                    existing.Partition == null &&
                    partition.IsWholeDevice &&
                    ReferenceEquals(existing.Device, partition.Disk.Device))
                {
                    error = "Aygit zaten mount edilmis: " + existing.MountPoint;
                    return false;
                }

                if (partition == null &&
                    existing.Partition == null &&
                    ReferenceEquals(existing.Device, device))
                {
                    error = "Aygit zaten mount edilmis: " + existing.MountPoint;
                    return false;
                }

                if (partition == null &&
                    existing.Partition != null &&
                    existing.Partition.IsWholeDevice &&
                    ReferenceEquals(existing.Partition.Disk.Device, device))
                {
                    error = "Aygitin tam bolumu zaten mount edilmis: " +
                            existing.MountPoint;
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static bool IsPartitionMounted(PartitionInfo partition)
        {
            foreach (MountedFileSystem mounted in _mounts)
            {
                if (SamePartition(mounted.Partition, partition))
                    return true;
            }

            return false;
        }

        private static bool SamePartition(
            PartitionInfo? left,
            PartitionInfo right)
        {
            if (left == null)
                return false;

            return ReferenceEquals(left.Partition, right.Partition) ||
                   (ReferenceEquals(left.Partition.Host, right.Partition.Host) &&
                    left.StartSector == right.StartSector &&
                    left.SectorCount == right.SectorCount);
        }

        private static int FindMountIndex(string mountPoint)
        {
            for (int i = 0; i < _mounts.Count; i++)
            {
                if (string.Equals(
                        _mounts[i].MountPoint,
                        mountPoint,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool TryNormalizeMountPoint(
            string? mountPoint,
            out string normalized,
            out string error)
        {
            normalized = (mountPoint ?? string.Empty).Trim().Replace('\\', '/');
            if (normalized.Length == 0)
            {
                error = "Mount noktasi bos olamaz.";
                return false;
            }

            if (!normalized.StartsWith("/", StringComparison.Ordinal))
                normalized = "/" + normalized;

            string[] segments =
                normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == "." || segments[i] == "..")
                {
                    error = "Mount noktasi gecerli bir mutlak yol olmalidir.";
                    return false;
                }
            }

            normalized = "/" + string.Join("/", segments);

            if (normalized == "/")
            {
                error = "Filesystem /mnt veya ayri bir mount noktasina mount edilmelidir.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool MountPointsConflict(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase) ||
                   left.StartsWith(right + "/", StringComparison.OrdinalIgnoreCase) ||
                   right.StartsWith(left + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
