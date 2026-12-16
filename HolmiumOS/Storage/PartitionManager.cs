using CosmosPartitionManager = Cosmos.Kernel.System.Storage.PartitionManager;
using CosmosGpt = Cosmos.Kernel.System.Storage.Gpt;
using CosmosMbr = Cosmos.Kernel.System.Storage.Mbr;
using CosmosStorageManager = Cosmos.Kernel.System.Storage.StorageManager;
using HolmiumOS.Storage.Models;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.Storage
{
    public static class PartitionManager
    {
        private const ulong FirstInstallerSector = 2048;
        private const ulong MinimumInstallerDiskBytes = 128UL * 1024UL * 1024UL;
        private const uint GptEntryCount = 128;
        private const uint GptEntrySize = 128;
        private const int GptHeaderSize = 92;
        private const int GptHeaderCrcOffset = 16;
        private const int GptCurrentLbaOffset = 24;
        private const int GptBackupLbaOffset = 32;
        private const int GptFirstUsableLbaOffset = 40;
        private const int GptLastUsableLbaOffset = 48;
        private const int GptEntryArrayLbaOffset = 72;
        private const int GptEntryCountOffset = 80;
        private const int GptEntrySizeOffset = 84;
        private const int GptEntryArrayCrcOffset = 88;
        private const ulong GptSignature = 0x5452_4150_2049_4645UL;
        private static readonly Guid EfiSystemPartitionGuid =
            new Guid("C12A7328-F81F-11D2-BA4B-00A0C93EC93B");
        private static readonly List<PartitionInfo> _partitions =
            new List<PartitionInfo>();

        public static IReadOnlyList<PartitionInfo> Partitions => _partitions;

        public static bool Refresh()
        {
            _partitions.Clear();

            foreach (DiskInfo disk in DiskManager.Disks)
            {
                try
                {
                    IReadOnlyList<Cosmos.Kernel.System.Storage.Partition> partitions =
                        CosmosStorageManager.GetPartitions(disk.Device);

                    for (int i = 0; i < partitions.Count; i++)
                        _partitions.Add(new PartitionInfo(disk, partitions[i], i));
                }
                catch (Exception ex)
                {
                    LogManager.Error("PartitionManager", "Bolum tablosu okunamadi (" + disk.Name + "): " + ex.Message);
                }
            }

            return true;
        }

        public static IReadOnlyList<PartitionInfo> GetPartitions(DiskInfo disk)
        {
            List<PartitionInfo> result = new List<PartitionInfo>();
            foreach (PartitionInfo partition in _partitions)
            {
                if (ReferenceEquals(partition.Disk.Device, disk.Device))
                    result.Add(partition);
            }

            return result;
        }

        public static bool CreateInstallerPartition(
            DiskInfo disk,
            PartitionTableKind tableKind,
            out PartitionInfo? partition,
            out string error)
        {
            partition = null;
            error = string.Empty;

            if (!DiskManager.IsWritable(disk))
            {
                error = "Secilen aygit yazilabilir degil.";
                return false;
            }

            if (disk.SizeBytes < MinimumInstallerDiskBytes)
            {
                error = "UEFI FAT32 kurulumu icin disk en az 128 MiB olmalidir.";
                return false;
            }

            ulong sectorCount;
            Guid gptType = Guid.Empty;

            if (tableKind == PartitionTableKind.Gpt)
            {
                if (!TryGetGptPartitionSize(disk, out sectorCount, out error))
                    return false;

                gptType = EfiSystemPartitionGuid;
            }
            else if (tableKind == PartitionTableKind.Mbr)
            {
                if (disk.BlockCount <= FirstInstallerSector ||
                    disk.BlockCount > uint.MaxValue + 1UL)
                {
                    error = "Secilen disk MBR bolumleme sinirlarini asiyor.";
                    return false;
                }

                sectorCount = disk.BlockCount - FirstInstallerSector;
            }
            else
            {
                error = "Gecersiz bolum tablosu turu.";
                return false;
            }

            try
            {
                if (tableKind == PartitionTableKind.Gpt)
                    CosmosGpt.Create(disk.Device);
                else
                    CosmosMbr.Create(disk.Device);

                if (!CosmosPartitionManager.Create(
                        disk.Device,
                        startSector: FirstInstallerSector,
                        sectorCount: sectorCount,
                        mbrSystemId: 0xEF,
                        gptType: gptType))
                {
                    error = "UEFI sistem bolumu olusturulamadi.";
                    return false;
                }

                if (tableKind == PartitionTableKind.Gpt &&
                    !WriteValidGptMetadata(disk.Device, out error))
                {
                    return false;
                }

                CosmosStorageManager.RescanPartitions(disk.Device);
                if (!Refresh())
                {
                    error = "Yeni bolum tablosu okunamadi.";
                    return false;
                }

                foreach (PartitionInfo candidate in _partitions)
                {
                    if (ReferenceEquals(candidate.Disk.Device, disk.Device) &&
                        candidate.StartSector == FirstInstallerSector &&
                        candidate.SectorCount == sectorCount)
                    {
                        partition = candidate;
                        return true;
                    }
                }

                error = "Olusturulan EFI bolumu bulunamadi.";
                return false;
            }
            catch (Exception ex)
            {
                error = "Disk bolumlenemedi: " + ex.Message;
                LogManager.Error("PartitionManager", error);
                return false;
            }
        }


        private static readonly Guid BasicDataPartitionGuid = new Guid("EBD0A0A2-B9E5-4433-87C0-68B6B72699C7");

        public static bool CreatePartition(DiskInfo disk, ulong startSector, ulong sectorCount, out PartitionInfo? created, out string error)
        {
            created = null;
            error = string.Empty;

            if (!DiskManager.IsWritable(disk)) { error = "Disk yazilabilir degil."; return false; }
            if (startSector == 0 || sectorCount == 0 || startSector >= disk.BlockCount || sectorCount > disk.BlockCount - startSector) { error = "Gecersiz sektor araligi."; return false; }

            bool isGpt = CosmosGpt.IsGpt(disk.Device);
            bool isMbr = CosmosMbr.IsMbr(disk.Device);
            if (!isGpt && !isMbr) { error = "Diskte GPT veya MBR bolum tablosu bulunamadi. Once bolum tablosu olusturulmalidir."; return false; }

            try
            {
                if (!CosmosPartitionManager.Create(disk.Device, startSector, sectorCount, 0x0C, BasicDataPartitionGuid)) { error = "Bolum olusturulamadi. Bos alan veya uygun bolum tablosu yeri bulunamamis olabilir."; return false; }
                CosmosStorageManager.RescanPartitions(disk.Device);
                Refresh();

                foreach (PartitionInfo item in GetPartitions(disk))
                {
                    if (item.StartSector == startSector && item.SectorCount == sectorCount) { created = item; return true; }
                }

                error = "Bolum yazildi ancak yeniden taramada bulunamadi.";
                return false;
            }
            catch (Exception ex)
            {
                error = "Bolum olusturma hatasi: " + ex.Message;
                LogManager.Error("PartitionManager", error);
                return false;
            }
        }

        public static bool DeletePartition(PartitionInfo partition, out string error)
        {
            error = string.Empty;

            if (!DiskManager.IsWritable(partition.Disk)) { error = "Disk yazilabilir degil."; return false; }
            if (partition.IsWholeDevice) { error = "Tum disk aygiti bolum olarak silinemez."; return false; }

            foreach (MountedFileSystem mount in FilesystemManager.Mounts)
            {
                if (mount.Partition != null && ReferenceEquals(mount.Partition.Disk.Device, partition.Disk.Device) && mount.Partition.StartSector == partition.StartSector)
                {
                    error = "Bu bolum halen mount edilmis: " + mount.MountPoint;
                    return false;
                }
            }

            try
            {
                var location = new CosmosPartitionManager.PartitionLocation(partition.StartSector, partition.SectorCount);
                if (!CosmosPartitionManager.Delete(partition.Disk.Device, location)) { error = "Bolum silinemedi."; return false; }
                CosmosStorageManager.RescanPartitions(partition.Disk.Device);
                Refresh();
                return true;
            }
            catch (Exception ex)
            {
                error = "Bolum silme hatasi: " + ex.Message;
                LogManager.Error("PartitionManager", error);
                return false;
            }
        }

        public static bool ResizePartitionTable(PartitionInfo partition, ulong newSectorCount, bool filesystemResizeCompleted, out string error)
        {
            error = string.Empty;

            if (!filesystemResizeCompleted) { error = "Dosya sistemi boyutu once guvenli sekilde degistirilmelidir. Cosmos suruculerinde bu islem henuz desteklenmiyor."; return false; }
            if (!DiskManager.IsWritable(partition.Disk)) { error = "Disk yazilabilir degil."; return false; }
            if (partition.IsWholeDevice || newSectorCount == 0 || newSectorCount > partition.Disk.BlockCount - partition.StartSector) { error = "Gecersiz yeni bolum boyutu."; return false; }

            foreach (MountedFileSystem mount in FilesystemManager.Mounts)
            {
                if (mount.Partition != null && ReferenceEquals(mount.Partition.Disk.Device, partition.Disk.Device) && mount.Partition.StartSector == partition.StartSector)
                {
                    error = "Mount edilmis bolum boyutlandirilamaz: " + mount.MountPoint;
                    return false;
                }
            }

            try
            {
                var location = new CosmosPartitionManager.PartitionLocation(partition.StartSector, partition.SectorCount);
                if (!CosmosPartitionManager.Resize(partition.Disk.Device, location, newSectorCount)) { error = "Bolum tablosu boyutlandirilamadi. Komşu bolumlerle cakisma olabilir."; return false; }
                CosmosStorageManager.RescanPartitions(partition.Disk.Device);
                Refresh();
                return true;
            }
            catch (Exception ex)
            {
                error = "Boyutlandirma hatasi: " + ex.Message;
                LogManager.Error("PartitionManager", error);
                return false;
            }
        }

        private static bool TryGetGptPartitionSize(
            DiskInfo disk,
            out ulong sectorCount,
            out string error)
        {
            sectorCount = 0;
            error = string.Empty;

            if (disk.BlockSize < 512 ||
                disk.BlockSize > int.MaxValue ||
                disk.BlockSize % GptEntrySize != 0)
            {
                error = "GPT icin desteklenmeyen sektor boyutu.";
                return false;
            }

            ulong entryArrayBytes = (ulong)GptEntryCount * GptEntrySize;
            ulong entryArraySectors =
                (entryArrayBytes + disk.BlockSize - 1) / disk.BlockSize;
            ulong reservedTailSectors = entryArraySectors + 1;

            if (disk.BlockCount <= FirstInstallerSector + reservedTailSectors)
            {
                error = "GPT EFI bolumu icin disk yeterince buyuk degil.";
                return false;
            }

            sectorCount =
                disk.BlockCount - FirstInstallerSector - reservedTailSectors;
            return true;
        }

        private static bool WriteValidGptMetadata(
            Cosmos.Kernel.HAL.Devices.Storage.IBlockDevice device,
            out string error)
        {
            // Cosmos writes the primary GPT layout without CRCs or a backup header.
            error = string.Empty;
            int blockSize = checked((int)device.BlockSize);
            int entryArrayByteCount = checked((int)(GptEntryCount * GptEntrySize));
            ulong entryArraySectors =
                ((ulong)entryArrayByteCount + device.BlockSize - 1) / device.BlockSize;
            ulong backupHeaderLba = device.BlockCount - 1;
            ulong backupEntryArrayLba = backupHeaderLba - entryArraySectors;
            ulong lastUsableLba = backupEntryArrayLba - 1;

            byte[] entries = new byte[entryArrayByteCount];
            byte[] sector = new byte[blockSize];
            for (ulong i = 0; i < entryArraySectors; i++)
            {
                device.ReadBlock(CosmosGpt.PrimaryHeaderLba + 1 + i, 1, sector);
                int offset = checked((int)(i * device.BlockSize));
                int copyLength = Math.Min(blockSize, entryArrayByteCount - offset);
                Array.Copy(sector, 0, entries, offset, copyLength);
            }

            uint entryArrayCrc = CalculateCrc32(entries);
            for (ulong i = 0; i < entryArraySectors; i++)
            {
                Array.Clear(sector, 0, sector.Length);
                int offset = checked((int)(i * device.BlockSize));
                int copyLength = Math.Min(blockSize, entryArrayByteCount - offset);
                Array.Copy(entries, offset, sector, 0, copyLength);
                device.WriteBlock(backupEntryArrayLba + i, 1, sector);
            }

            byte[] primaryHeader = new byte[blockSize];
            device.ReadBlock(CosmosGpt.PrimaryHeaderLba, 1, primaryHeader);
            if (BitConverter.ToUInt64(primaryHeader, 0) != GptSignature)
            {
                error = "Cosmos GPT basligi olusturulamadi.";
                return false;
            }

            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptCurrentLbaOffset, sizeof(ulong)),
                CosmosGpt.PrimaryHeaderLba);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptBackupLbaOffset, sizeof(ulong)),
                backupHeaderLba);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptFirstUsableLbaOffset, sizeof(ulong)),
                CosmosGpt.FirstUsableLba);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptLastUsableLbaOffset, sizeof(ulong)),
                lastUsableLba);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptEntryArrayLbaOffset, sizeof(ulong)),
                CosmosGpt.PrimaryHeaderLba + 1);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptEntryCountOffset, sizeof(uint)),
                GptEntryCount);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptEntrySizeOffset, sizeof(uint)),
                GptEntrySize);
            BitConverter.TryWriteBytes(
                primaryHeader.AsSpan(GptEntryArrayCrcOffset, sizeof(uint)),
                entryArrayCrc);
            WriteHeaderCrc(primaryHeader);
            device.WriteBlock(CosmosGpt.PrimaryHeaderLba, 1, primaryHeader);

            byte[] backupHeader = (byte[])primaryHeader.Clone();
            BitConverter.TryWriteBytes(
                backupHeader.AsSpan(GptCurrentLbaOffset, sizeof(ulong)),
                backupHeaderLba);
            BitConverter.TryWriteBytes(
                backupHeader.AsSpan(GptBackupLbaOffset, sizeof(ulong)),
                CosmosGpt.PrimaryHeaderLba);
            BitConverter.TryWriteBytes(
                backupHeader.AsSpan(GptEntryArrayLbaOffset, sizeof(ulong)),
                backupEntryArrayLba);
            WriteHeaderCrc(backupHeader);
            device.WriteBlock(backupHeaderLba, 1, backupHeader);
            device.Flush();
            return true;
        }

        private static void WriteHeaderCrc(byte[] header)
        {
            BitConverter.TryWriteBytes(
                header.AsSpan(GptHeaderCrcOffset, sizeof(uint)),
                0u);
            uint headerCrc = CalculateCrc32(header.AsSpan(0, GptHeaderSize));
            BitConverter.TryWriteBytes(
                header.AsSpan(GptHeaderCrcOffset, sizeof(uint)),
                headerCrc);
        }

        private static uint CalculateCrc32(ReadOnlySpan<byte> data)
        {
            uint crc = uint.MaxValue;
            foreach (byte value in data)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0
                        ? (crc >> 1) ^ 0xEDB88320u
                        : crc >> 1;
                }
            }

            return ~crc;
        }
    }
}
