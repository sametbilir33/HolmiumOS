using HolmiumOS.Storage.Models;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.Storage
{
    public static class StorageManager
    {
        private const string InstallMarker = "HolmiumOS";
        private static MemoryBlockDevice? _liveDisk;
        private static bool _initialized;

        public static bool IsLiveMode { get; private set; }
        public static MountedFileSystem? BootMedia { get; private set; }
        public static IReadOnlyList<DiskInfo> Disks =>
            DiskManager.Disks;
        public static IReadOnlyList<PartitionInfo> Partitions =>
            PartitionManager.Partitions;
        public static IReadOnlyList<MountedFileSystem> MountedFileSystems =>
            FilesystemManager.Mounts;

        public static bool Initialize()
        {
            if (_initialized) return true;
            if (!FilesystemManager.Initialize())
            {
                LogManager.Error("StorageManager", "FilesystemManager baslatilamadi.");
                return false;
            }
            if (!DiskManager.Refresh()) return false;
            if (!PartitionManager.Refresh()) return false;

            BootMedia = FindBootMedia();
            if (BootMedia != null)
            {
                LogManager.Info("StorageManager", "Boot medyasi bulundu: " + BootMedia.Device.Name + " (" + BootMedia.MountPoint + ")");
                if (!InitializeLiveStorage()) return false;
                MountDataPartitions();
                _initialized = true;
                return true;
            }

            if (!TryMountInstalledSystem())
            {
                if (!InitializeLiveStorage()) return false;
            }

            MountDataPartitions();
            _initialized = true;
            return true;
        }

        private static MountedFileSystem? FindBootMedia()
        {
            foreach (DiskInfo disk in DiskManager.Disks)
            {
                if (FilesystemManager.TryMountIsoDevice(
                        disk,
                        "/bootmedia",
                        out MountedFileSystem? mounted,
                        out _))
                {
                    if (mounted != null)
                    {
                        if (IsInstalledSystem(mounted))
                        {
                            if (!FilesystemManager.Unmount(
                                    mounted.MountPoint,
                                    out string unmountError))
                            {
                                LogManager.Error("StorageManager", "Kurulu disk boot medyasi olarak kaldirilamadi: " + unmountError);
                                return null;
                            }

                            continue;
                        }

                        return mounted;
                    }
                }
            }

            foreach (PartitionInfo partition in PartitionManager.Partitions)
            {
                if (FilesystemManager.TryMountPartition(
                        partition,
                        "/bootmedia",
                        FileSystemKind.Iso9660,
                        out MountedFileSystem? mounted,
                        out _))
                {
                    if (mounted != null)
                    {
                        if (IsInstalledSystem(mounted))
                        {
                            if (!FilesystemManager.Unmount(
                                    mounted.MountPoint,
                                    out string unmountError))
                            {
                                LogManager.Error("StorageManager", "Kurulu bolum boot medyasi olarak kaldirilamadi: " + unmountError);
                                return null;
                            }

                            continue;
                        }

                        return mounted;
                    }
                }
            }

            LogManager.Info("StorageManager", "ISO9660 boot medyasi bulunamadi.");
            return null;
        }

        private static bool IsInstalledSystem(MountedFileSystem mounted)
        {
            return File.Exists(mounted.MountPoint + "/etc/holmiumos-installed");
        }

        private static void MountDataPartitions()
        {
            if (!EnsureMediaDirectory())
            {
                LogManager.Warning("StorageManager", "Ek diskler mount edilmeden devam ediliyor.");
                return;
            }

            foreach (PartitionInfo partition in PartitionManager.Partitions)
            {
                if (IsBootMediaPartition(partition) || IsSystemPartition(partition)) continue;

                string mountPoint = "/mnt/media/" + GetLinuxDiskName(partition.Disk) + GetPartitionSuffix(partition);
                if (!FilesystemManager.TryDetectAndMount(partition, mountPoint, out _, out string error))
                    LogManager.Warning("StorageManager", "Bolum kullanilamiyor (" + mountPoint + "): " + error);
                else
                    LogManager.Info("StorageManager", "Bolum mount edildi: " + partition.Name + " -> " + mountPoint);
            }
        }

        private static bool IsBootMediaPartition(PartitionInfo partition)
        {
            MountedFileSystem? bootMedia = BootMedia;
            if (bootMedia == null ||
                !ReferenceEquals(bootMedia.Disk?.Device, partition.Disk.Device))
                return false;

            if (bootMedia.Partition != null)
                return ReferenceEquals(bootMedia.Partition.Partition, partition.Partition);

            return partition.IsWholeDevice;
        }

        private static bool TryMountInstalledSystem()
        {
            foreach (PartitionInfo partition in PartitionManager.Partitions)
            {
                string probeMountPoint = "/probe/" + GetLinuxDiskName(partition.Disk) + GetPartitionSuffix(partition);
                if (!FilesystemManager.TryDetectAndMount(partition, probeMountPoint, out MountedFileSystem? candidate, out string error) || candidate == null)
                {
                    LogManager.Debug("StorageManager", "Kurulum adayi degil (" + probeMountPoint + "): " + error);
                    continue;
                }

                bool isInstalled;
                try
                {
                    isInstalled = IsInstalledSystem(candidate) && string.Equals(File.ReadAllText(candidate.MountPoint + "/etc/holmiumos-installed").Trim(), InstallMarker, StringComparison.Ordinal);
                }
                catch (Exception ex)
                {
                    LogManager.Warning("StorageManager", "Kurulum isareti okunamadi (" + candidate.MountPoint + "): " + ex.Message);
                    isInstalled = false;
                }

                if (!isInstalled)
                {
                    if (!FilesystemManager.Unmount(candidate.MountPoint, out string unmountError))
                        LogManager.Warning("StorageManager", "Gecici mount kaldirilamadi: " + unmountError);
                    continue;
                }

                if (!FilesystemManager.Unmount(candidate.MountPoint, out string probeUnmountError))
                {
                    LogManager.Error("StorageManager", "Kurulum adayi gecici mount noktasindan kaldirilamadi: " + probeUnmountError);
                    return false;
                }

                if (!FilesystemManager.TryMountPartition(partition, "/mnt", candidate.FileSystem, out _, out string mountError))
                {
                    LogManager.Error("StorageManager", "Kurulu sistem /mnt konumuna mount edilemedi: " + mountError);
                    return false;
                }

                IsLiveMode = false;
                LogManager.Info("StorageManager", "Kurulu HolmiumOS bulundu: " + partition.Name + " -> /mnt");
                return true;
            }

            return false;
        }

        private static bool InitializeLiveStorage()
        {
            try
            {
                _liveDisk = new MemoryBlockDevice("HOLMIUM_RAM", 512, 65536);
                if (!FilesystemManager.FormatAndMountLiveFat16(
                        _liveDisk,
                        "/mnt",
                        "HOLMIUM",
                        out _,
                        out string error))
                {
                    LogManager.Error("StorageManager", "Live Mode baslatilamadi: " + error);
                    return false;
                }

                IsLiveMode = true;
                LogManager.Info("StorageManager", "Live Mode basariyla baslatildi.");
                LogManager.Info("StorageManager", "RAM disk: 32 MiB");
                LogManager.Info("StorageManager", "Mount: /mnt");
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error("StorageManager", "Live Mode hatasi: " + ex.Message);
                return false;
            }
        }

        private static bool EnsureMediaDirectory()
        {
            try
            {
                Directory.CreateDirectory("/mnt/media");
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error("StorageManager", "Media dizini olusturulamadi; ek diskler atlanacak: " + ex.Message);
                return false;
            }
        }

        private static bool IsSystemPartition(PartitionInfo partition)
        {
            foreach (MountedFileSystem mount in FilesystemManager.Mounts)
                if (mount.MountPoint == "/mnt" && mount.Partition != null && ReferenceEquals(mount.Partition.Partition, partition.Partition))
                    return true;
            return false;
        }

        private static string GetPartitionSuffix(PartitionInfo partition)
        {
            return (partition.Disk.Name.StartsWith("nvme", StringComparison.OrdinalIgnoreCase) ? "p" : "") + (partition.Index + 1);
        }

        private static string GetLinuxDiskName(DiskInfo disk)
        {
            string name = disk.Name;
            if (name.StartsWith("nvme", StringComparison.OrdinalIgnoreCase)) return name;
            if (name.StartsWith("cdrom", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.Substring(5), out int cdromIndex)) return "sr" + cdromIndex;
            if (name.StartsWith("vblk", StringComparison.OrdinalIgnoreCase))
            {
                int index = int.TryParse(name.Substring(4), out int parsedIndex) ? parsedIndex : disk.Index;
                return "vd" + ToDriveLetters(index);
            }
            if (name.StartsWith("sata", StringComparison.OrdinalIgnoreCase) || name.StartsWith("usb", StringComparison.OrdinalIgnoreCase))
            {
                int index = 0;
                foreach (DiskInfo current in DiskManager.Disks)
                {
                    bool isScsiLike = current.Name.StartsWith("sata", StringComparison.OrdinalIgnoreCase) || current.Name.StartsWith("usb", StringComparison.OrdinalIgnoreCase);
                    if (!isScsiLike) continue;
                    if (ReferenceEquals(current.Device, disk.Device)) return "sd" + ToDriveLetters(index);
                    index++;
                }
            }
            return "disk" + disk.Index;
        }

        private static string ToDriveLetters(int index)
        {
            string result = string.Empty;
            do
            {
                result = (char)('a' + index % 26) + result;
                index = index / 26 - 1;
            }
            while (index >= 0);
            return result;
        }
    }
}