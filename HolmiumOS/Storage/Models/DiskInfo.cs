using Cosmos.Kernel.HAL.Devices.Storage;

namespace HolmiumOS.Storage.Models
{
    public sealed class DiskInfo
    {
        internal DiskInfo(IBlockDevice device, int index)
        {
            Device = device;
            Index = index;
            Name = string.IsNullOrWhiteSpace(device.Name)
                ? "Device " + index
                : device.Name;
            SizeBytes = checked(device.BlockSize * device.BlockCount);
            IsRemovable = device is IRemovableMedia;
            IsReadOnly = device is IRemovableMedia { IsReadOnly: true };
        }

        public IBlockDevice Device { get; }
        public int Index { get; }
        public string Name { get; }
        public ulong BlockSize => Device.BlockSize;
        public ulong BlockCount => Device.BlockCount;
        public ulong SizeBytes { get; }
        public bool IsRemovable { get; }
        public bool IsReadOnly { get; }
    }
}
