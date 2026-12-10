using System;
using System.IO;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Storage
{
    public static class StorageManager
    {
        private const string InstallMarker = "HolmiumOS";
        private static MemoryBlockDevice? _liveDisk;
        private static bool _initialized;

        public static bool IsLiveMode { get; private set; }
        public static MountedFileSystem? BootMedia { get; private set; }
        public static global::System.Collections.Generic.IReadOnlyList<DiskInfo> Disks =>
            DiskManager.Disks;
        public static global::System.Collections.Generic.IReadOnlyList<PartitionInfo> Partitions =>
            PartitionManager.Partitions;
        public static global::System.Collections.Generic.IReadOnlyList<MountedFileSystem> MountedFileSystems =>
            FilesystemManager.Mounts;

        public static bool Initialize()
        {
            if (_initialized)
                return true;

            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== HolmiumOS Storage Manager ===");
            Console.ResetColor();

            if (!FilesystemManager.Initialize())
            {
                Console.WriteLine("FilesystemManager baslatilamadi.");
                return false;
            }

            if (!DiskManager.Refresh())
                return false;

            if (!PartitionManager.Refresh())
                return false;

            MountedFileSystem? bootMedia = FindBootMedia();
            BootMedia = bootMedia;
            if (bootMedia != null)
            {
                Console.WriteLine(
                    "Boot medyasi bulundu: " + bootMedia.Device.Name +
                    " (" + bootMedia.MountPoint + ")");

                if (!InitializeLiveStorage())
                    return false;

                MountDataPartitions();
                _initialized = true;
                return true;
            }

            MountDataPartitions();
            if (TryMountInstalledSystem())
            {
                IsLiveMode = false;
                _initialized = true;
                return true;
            }

            if (!InitializeLiveStorage())
                return false;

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
                                Console.WriteLine(
                                    "Kurulu disk boot medyasi olarak kaldirilamadi: " +
                                    unmountError);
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
                                Console.WriteLine(
                                    "Kurulu bolum boot medyasi olarak kaldirilamadi: " +
                                    unmountError);
                                return null;
                            }

                            continue;
                        }

                        return mounted;
                    }
                }
            }

            Console.WriteLine("ISO9660 boot medyasi bulunamadi.");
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
                Console.WriteLine("Ek diskler mount edilmeden devam ediliyor.");
                return;
            }

            foreach (PartitionInfo partition in PartitionManager.Partitions)
            {
                if (IsBootMediaPartition(partition))
                    continue;

                string mountPoint =
                    "/media/disk" + partition.Disk.Index + "p" + partition.Index;

                if (!FilesystemManager.TryDetectAndMount(
                        partition,
                        mountPoint,
                        out _,
                        out string error))
                {
                    Console.WriteLine(
                        "Bolum kullanilamiyor (" + partition.Name + "): " + error);
                }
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
            MountedFileSystem[] mounts = new MountedFileSystem[FilesystemManager.Mounts.Count];
            for (int i = 0; i < mounts.Length; i++)
                mounts[i] = FilesystemManager.Mounts[i];

            foreach (MountedFileSystem candidate in mounts)
            {
                PartitionInfo? candidatePartition = candidate.Partition;
                if (candidatePartition == null ||
                    candidate.FileSystem == FileSystemKind.Iso9660)
                {
                    continue;
                }

                string markerPath =
                    candidate.MountPoint + "/etc/holmiumos-installed";

                try
                {
                    if (!File.Exists(markerPath) ||
                        !string.Equals(
                            File.ReadAllText(markerPath).Trim(),
                            InstallMarker,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        "Kurulum isareti okunamadi (" + candidate.MountPoint +
                        "): " + ex.Message);
                    continue;
                }

                if (!FilesystemManager.Unmount(candidate.MountPoint, out string unmountError))
                {
                    Console.WriteLine(
                        "Kurulu sistem adayi mount noktasindan kaldirilamadi: " +
                        unmountError);
                    continue;
                }

                if (!FilesystemManager.TryMountPartition(
                        candidatePartition,
                        "/mnt",
                        candidate.FileSystem,
                        out _,
                        out string mountError))
                {
                    Console.WriteLine(
                        "Kurulu sistem /mnt konumuna mount edilemedi: " + mountError);
                    if (!FilesystemManager.TryMountPartition(
                            candidatePartition,
                            candidate.MountPoint,
                            candidate.FileSystem,
                            out _,
                            out string restoreError))
                    {
                        Console.WriteLine(
                            "Kurulum bolumu eski mount noktasina geri alinamadi: " +
                            restoreError);
                    }

                    continue;
                }

                Console.WriteLine(
                    "Kurulu HolmiumOS bulundu: " + candidatePartition.Name +
                    " -> /mnt");
                return true;
            }

            return false;
        }

        private static bool InitializeLiveStorage()
        {
            try
            {
                Console.WriteLine();
                Console.WriteLine("=== HolmiumOS Live Mode ===");

                _liveDisk = new MemoryBlockDevice("HOLMIUM_RAM", 512, 65536);
                if (!FilesystemManager.FormatAndMountLiveFat16(
                        _liveDisk,
                        "/mnt",
                        "HOLMIUM",
                        out _,
                        out string error))
                {
                    Console.WriteLine("Live Mode baslatilamadi: " + error);
                    return false;
                }

                IsLiveMode = true;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("Live Mode basariyla baslatildi.");
                Console.WriteLine("RAM disk: 32 MiB");
                Console.WriteLine("Mount: /mnt");
                Console.ResetColor();
                return true;
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Live Mode hatasi: " + ex.Message);
                Console.ResetColor();
                return false;
            }
        }

        private static bool EnsureMediaDirectory()
        {
            try
            {
                Directory.CreateDirectory("/media");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Media dizini olusturulamadi; ek diskler atlanacak: " + ex.Message);
                return false;
            }
        }
    }
}
