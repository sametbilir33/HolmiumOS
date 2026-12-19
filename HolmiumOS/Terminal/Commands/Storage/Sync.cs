using HolmiumOS.Storage;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Sync : ICommand
    {
        public string Name => "sync";
        public string Description => "Bekleyen disk yazmalarını tamamlar.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: sync\n");
                return 1;
            }

            if (!DiskManager.Refresh())
            {
                context.WriteError("sync: disk bilgileri okunamadı.\n");
                return 1;
            }

            bool failed = false;

            foreach (var disk in DiskManager.Disks)
            {
                try
                {
                    disk.Device.Flush();
                    context.Write($"{disk.Name}: synchronized\n");
                }
                catch (Exception ex)
                {
                    failed = true;
                    context.WriteError($"{disk.Name}: {ex.Message}\n");
                }
            }

            return failed ? 1 : 0;
        }
    }
}