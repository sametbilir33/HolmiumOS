using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Fdisk : ICommand
    {
        public string Name => "fdisk";
        public string Description => "Disk bölüm tablolarını yönetir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 1 && args[0] == "-l")
                return ListDisks(context);

            if (args.Length == 5 && args[0] == "-n" && args[4] == "--confirm")
                return CreatePartition(context, args);

            if (args.Length == 4 && args[0] == "-d" && args[3] == "--confirm")
                return DeletePartition(context, args);

            context.WriteError(
                "Usage:\n" +
                "  fdisk -l\n" +
                "  fdisk -n <disk> <start-sector> <sector-count> --confirm\n" +
                "  fdisk -d <disk> <partition-number> --confirm\n");
            return 1;
        }

        private static int ListDisks(CommandContext context)
        {
            if (!StorageCommandHelper.Refresh())
            {
                context.WriteError("fdisk: disk bilgileri okunamadı.\n");
                return 1;
            }

            foreach (DiskInfo disk in DiskManager.Disks)
            {
                context.Write($"\nDisk /dev/{disk.Name}: {disk.SizeBytes} bytes, {disk.BlockCount} sectors\n");
                context.Write($"Sector size: {disk.BlockSize} bytes\n");
                context.Write($"Read-only: {(disk.IsReadOnly ? "yes" : "no")}\n");
                context.Write("NUMBER  START       SECTORS     SIZE\n");

                foreach (PartitionInfo partition in PartitionManager.GetPartitions(disk))
                {
                    context.Write($"{partition.Index + 1,-7} {partition.StartSector,-11} {partition.SectorCount,-11} {partition.SizeBytes} bytes\n");
                }
            }

            return 0;
        }

        private static int CreatePartition(CommandContext context, string[] args)
        {
            if (!ulong.TryParse(args[2], out ulong start) ||
                !ulong.TryParse(args[3], out ulong count) ||
                count == 0)
            {
                context.WriteError("fdisk: geçersiz sektör aralığı.\n");
                return 1;
            }

            if (!StorageCommandHelper.IsAuthorized(context, "fdisk"))
                return 1;

            if (!StorageCommandHelper.Refresh())
            {
                context.WriteError("fdisk: disk bilgileri okunamadı.\n");
                return 1;
            }

            DiskInfo? disk = StorageCommandHelper.FindDisk(args[1]);
            if (disk == null)
            {
                context.WriteError("fdisk: disk bulunamadı.\n");
                return 1;
            }

            context.WriteError($"UYARI: /dev/{disk.Name} üzerinde bölüm tablosu değiştirilecek.\n");

            if (!PartitionManager.CreatePartition(disk, start, count, out PartitionInfo? created, out string error))
            {
                context.WriteError("fdisk: " + error + "\n");
                return 1;
            }

            context.Write($"Created partition {created!.Index + 1} on /dev/{disk.Name}.\n");
            return 0;
        }

        private static int DeletePartition(CommandContext context, string[] args)
        {
            if (!int.TryParse(args[2], out int number) || number < 1)
            {
                context.WriteError("fdisk: geçersiz bölüm numarası.\n");
                return 1;
            }

            if (!StorageCommandHelper.IsAuthorized(context, "fdisk"))
                return 1;

            if (!StorageCommandHelper.Refresh())
            {
                context.WriteError("fdisk: disk bilgileri okunamadı.\n");
                return 1;
            }

            PartitionInfo? partition = StorageCommandHelper.FindPartition(args[1] + ":" + number);
            if (partition == null)
            {
                context.WriteError("fdisk: bölüm bulunamadı.\n");
                return 1;
            }

            context.WriteError($"UYARI: /dev/{partition.Disk.Name}:{number} bölüm kaydı silinecek.\n");

            if (!PartitionManager.DeletePartition(partition, out string error))
            {
                context.WriteError("fdisk: " + error + "\n");
                return 1;
            }

            context.Write($"Deleted partition {number} on /dev/{partition.Disk.Name}.\n");
            return 0;
        }
    }
}