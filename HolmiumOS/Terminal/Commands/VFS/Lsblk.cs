using HolmiumOS.Storage;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Lsblk : ICommand
    {
        public string Name => "lsblk";
        public string Description => "Blok aygitlarini listeler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (!DiskManager.Refresh()) { VfsCommand.Error(context, "lsblk: Disk bilgileri alinamadi."); return 1; }

            VfsCommand.Write(context, "NAME                 SIZE       TYPE   RO   RM   BLOCK SIZE\n");

            foreach (var disk in DiskManager.Disks)
            {
                string size = VfsCommand.FormatSize((long)Math.Min(disk.SizeBytes, (ulong)long.MaxValue));
                VfsCommand.Write(context, $"{disk.Name,-20} {size,-10} disk   {(disk.IsReadOnly ? "1" : "0"),-4} {(disk.IsRemovable ? "1" : "0"),-4} {disk.BlockSize}\n");
            }

            return 0;
        }
    }
}