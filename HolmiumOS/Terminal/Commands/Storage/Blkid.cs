using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Blkid : ICommand
    {
        public string Name => "blkid";
        public string Description => "Bölüm ve dosya sistemi bilgilerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1)
            {
                context.WriteError("Usage: blkid [disk]\n");
                return 1;
            }

            if (!StorageCommandHelper.Refresh())
            {
                context.WriteError("blkid: disk bilgileri okunamadı.\n");
                return 1;
            }

            string? filter = args.Length == 1
                ? StorageCommandHelper.NormalizeDeviceName(args[0])
                : null;

            bool found = false;

            foreach (DiskInfo disk in DiskManager.Disks)
            {
                if (filter != null && !disk.Name.Equals(filter, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (PartitionInfo partition in PartitionManager.GetPartitions(disk))
                {
                    found = true;
                    MountedFileSystem? mounted = null;

                    foreach (MountedFileSystem mount in FilesystemManager.Mounts)
                    {
                        if (mount.Partition != null &&
                            ReferenceEquals(mount.Partition.Disk.Device, disk.Device) &&
                            mount.Partition.StartSector == partition.StartSector)
                        {
                            mounted = mount;
                            break;
                        }
                    }

                    string device = $"/dev/{disk.Name}:{partition.Index + 1}";
                    string type = mounted?.FileSystem switch
                    {
                        FileSystemKind.Fat => "vfat",
                        FileSystemKind.Ext2 => "ext2",
                        FileSystemKind.Iso9660 => "iso9660",
                        _ => "unknown"
                    };

                    context.Write($"{device}: TYPE=\"{type}\" START=\"{partition.StartSector}\" SECTORS=\"{partition.SectorCount}\"");
                    if (mounted != null)
                        context.Write($" MOUNTPOINT=\"{mounted.MountPoint}\"");
                    context.Write("\n");
                }
            }

            if (!found)
            {
                if (filter != null && StorageCommandHelper.FindDisk(filter) == null)
                {
                    context.WriteError("blkid: disk bulunamadı: " + filter + "\n");
                    return 1;
                }

                context.Write("Bölüm bulunamadı.\n");
            }

            return 0;
        }
    }
}