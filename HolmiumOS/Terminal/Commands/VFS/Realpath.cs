using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Realpath : ICommand
    {
        public string Name => "realpath";
        public string Description => "Dosya veya dizinin mutlak yolunu çözümler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: realpath path..."); return 1; }

            int result = 0;

            foreach (string arg in args)
            {
                try
                {
                    string path = context.ResolvePath(arg);

                    if (!FileSystemManager.FileExists(path) && !FileSystemManager.DirectoryExists(path) && !FileSystemManager.IsDeviceFile(path))
                    {
                        VfsCommand.Error(context, $"realpath: {arg}: Dosya veya dizin bulunamadi.");
                        result = 1;
                        continue;
                    }

                    VfsCommand.Write(context, path + "\n");
                }
                catch (Exception ex)
                {
                    VfsCommand.Error(context, $"realpath: {arg}: {ex.Message}");
                    result = 1;
                }
            }

            return result;
        }
    }
}