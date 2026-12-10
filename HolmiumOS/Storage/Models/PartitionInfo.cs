using Cosmos.Kernel.System.Storage;

namespace HolmiumOS.Storage.Models
{
    public sealed class PartitionInfo
    {
        internal PartitionInfo(DiskInfo disk, Partition partition, int index)
        {
            Disk = disk;
            Partition = partition;
            Index = index;
        }

        public DiskInfo Disk { get; }
        public Partition Partition { get; }
        public int Index { get; }
        public string Name => Partition.Name;
        public ulong StartSector => Partition.StartSector;
        public ulong SectorCount => Partition.BlockCount;
        public ulong SizeBytes => checked(Partition.BlockSize * Partition.BlockCount);
        public bool IsWholeDevice =>
            Partition.StartSector == 0 &&
            Partition.BlockCount == Disk.BlockCount;
    }
}
