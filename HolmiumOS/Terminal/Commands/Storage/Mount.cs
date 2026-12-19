using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Mount : ICommand
    {
        public string Name => "mount";
        public string Description => "Dosya sistemi bağlar.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                foreach (MountedFileSystem mount in FilesystemManager.Mounts)
                    context.Write($"{mount.Device.Name} on {mount.MountPoint} type {mount.FileSystem} {(mount.IsReadOnly ? "ro" : "rw")}\n");
                return 0;
            }

            if (args.Length < 2 || args.Length > 4)
            {
                context.WriteError("Usage: mount <disk[:partition]> <mountpoint> [-t fat|ext2|iso9660]\n");
                return 1;
            }

            if (!StorageCommandHelper.Refresh())
            {
                context.WriteError("mount: disk bilgileri okunamadı.\n");
                return 1;
            }

            string selector = args[0];
            string mountPoint = args[1];
            string? type = null;

            if (args.Length == 4)
            {
                if (args[2] != "-t")
                {
                    context.WriteError("mount: geçersiz seçenek.\n");
                    return 1;
                }

                type = args[3].ToLowerInvariant();
            }
            else if (args.Length == 3)
            {
                context.WriteError("mount: -t seçeneği bir dosya sistemi türü gerektirir.\n");
                return 1;
            }

            bool success;
            MountedFileSystem? mounted;
            string error;

            if (selector.Contains(':'))
            {
                PartitionInfo? partition = StorageCommandHelper.FindPartition(selector);
                if (partition == null)
                {
                    context.WriteError("mount: bölüm bulunamadı: " + selector + "\n");
                    return 1;
                }

                if (type == null)
                {
                    success = FilesystemManager.TryDetectAndMount(partition, mountPoint, out mounted, out error);
                }
                else
                {
                    FileSystemKind kind = type switch
                    {
                        "fat" => FileSystemKind.Fat,
                        "ext2" => FileSystemKind.Ext2,
                        _ => (FileSystemKind)(-1)
                    };

                    if (!Enum.IsDefined(typeof(FileSystemKind), kind))
                    {
                        context.WriteError("mount: desteklenmeyen dosya sistemi türü.\n");
                        return 1;
                    }

                    success = FilesystemManager.TryMountPartition(partition, mountPoint, kind, out mounted, out error);
                }
            }
            else
            {
                if (type != null && type != "iso9660")
                {
                    context.WriteError("mount: disk aygıtı için yalnızca iso9660 destekleniyor.\n");
                    return 1;
                }

                DiskInfo? disk = StorageCommandHelper.FindDisk(selector);
                if (disk == null)
                {
                    context.WriteError("mount: disk bulunamadı: " + selector + "\n");
                    return 1;
                }

                success = FilesystemManager.TryMountIsoDevice(disk, mountPoint, out mounted, out error);
            }

            if (!success)
            {
                context.WriteError("mount: " + error + "\n");
                return 1;
            }

            context.Write($"Mounted {mounted!.Device.Name} on {mounted.MountPoint} ({mounted.FileSystem}).\n");
            return 0;
        }
    }
}