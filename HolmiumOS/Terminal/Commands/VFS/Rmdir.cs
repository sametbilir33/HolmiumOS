using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Rmdir : ICommand
    {
        public string Name => "rmdir";
        public string Description => "Boş dizini siler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: rmdir directory..."); return 1; }
            foreach (string item in args)
            {
                try
                {
                    string path = context.ResolvePath(item);
                    if (path == "/" || path == "/mnt") throw new IOException("Bu dizin silinemez.");
                    FileSystemManager.DeleteDirectory(path, false);
                }
                catch (Exception ex) { VfsCommand.Error(context, "rmdir: " + ex.Message); return 1; }
            }
            return 0;
        }
    }
}