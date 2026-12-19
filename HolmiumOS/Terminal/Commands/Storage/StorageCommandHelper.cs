using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Terminal.Commands.Storage
{
    internal static class StorageCommandHelper
    {
        public static bool Refresh()
        {
            if (!DiskManager.Refresh())
                return false;

            return PartitionManager.Refresh();
        }

        public static DiskInfo? FindDisk(string name)
        {
            name = NormalizeDeviceName(name);

            foreach (DiskInfo disk in DiskManager.Disks)
                if (disk.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return disk;

            return null;
        }

        public static PartitionInfo? FindPartition(string selector)
        {
            string[] parts = selector.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int number) || number < 1)
                return null;

            DiskInfo? disk = FindDisk(parts[0]);
            if (disk == null)
                return null;

            foreach (PartitionInfo partition in PartitionManager.GetPartitions(disk))
                if (partition.Index + 1 == number)
                    return partition;

            return null;
        }

        public static string NormalizeDeviceName(string name)
        {
            name = name.Trim();
            if (name.StartsWith("/dev/", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(5);
            return name;
        }

        public static bool IsAuthorized(CommandContext context, string command)
        {
            if (!HolmiumOS.System.UserManager.IsLoggedIn)
            {
                context.WriteError(command + ": oturum açmalısınız.\n");
                return false;
            }

            if (!HolmiumOS.System.Polkit.IsAuthorized(HolmiumOS.System.PolkitActions.ModifyProtectedFiles))
            {
                context.WriteError(command + ": yönetici yetkisi gerekli. sudo kullanın.\n");
                return false;
            }

            return true;
        }
    }
}