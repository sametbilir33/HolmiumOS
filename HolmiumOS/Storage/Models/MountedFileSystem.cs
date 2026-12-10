using Cosmos.Kernel.HAL.Devices.Storage;

namespace HolmiumOS.Storage.Models
{
    public sealed class MountedFileSystem
    {
        internal MountedFileSystem(
            FileSystemKind fileSystem,
            string mountPoint,
            IBlockDevice device,
            DiskInfo? disk,
            PartitionInfo? partition,
            bool isReadOnly)
        {
            FileSystem = fileSystem;
            MountPoint = mountPoint;
            Device = device;
            Disk = disk;
            Partition = partition;
            IsReadOnly = isReadOnly;
        }

        public FileSystemKind FileSystem { get; }
        public string MountPoint { get; }
        public IBlockDevice Device { get; }
        public DiskInfo? Disk { get; }
        public PartitionInfo? Partition { get; }
        public bool IsReadOnly { get; }
    }
}
