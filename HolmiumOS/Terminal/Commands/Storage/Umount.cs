using HolmiumOS.Storage;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Umount : ICommand
    {
        public string Name => "umount";
        public string Description => "Dosya sistemi bağlantısını kaldırır.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 1)
            {
                context.WriteError("Usage: umount <mountpoint>\n");
                return 1;
            }

            if (!FilesystemManager.Unmount(args[0], out string error))
            {
                context.WriteError("umount: " + error + "\n");
                return 1;
            }

            context.Write("Unmounted " + args[0] + "\n");
            return 0;
        }
    }
}