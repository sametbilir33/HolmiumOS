using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Stat : ICommand
    {
        public string Name => "stat";
        public string Description => "Dosya veya dizin bilgilerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: stat path..."); return 1; }
            int result = 0;

            foreach (string arg in args)
            {
                try
                {
                    string path = context.ResolvePath(arg);
                    if (Directory.Exists(path))
                    {
                        DirectoryInfo info = new DirectoryInfo(path);
                        VfsCommand.Write(context, $"  File: {path}\n  Type: directory\n  Created: {info.CreationTimeUtc:O}\n  Modified: {info.LastWriteTimeUtc:O}\n");
                    }
                    else if (File.Exists(path))
                    {
                        FileInfo info = new FileInfo(path);
                        VfsCommand.Write(context, $"  File: {path}\n  Type: regular file\n  Size: {info.Length} bytes\n  Created: {info.CreationTimeUtc:O}\n  Modified: {info.LastWriteTimeUtc:O}\n");
                    }
                    else throw new FileNotFoundException("Dosya veya dizin bulunamadi.");
                }
                catch (Exception ex) { VfsCommand.Error(context, $"stat: {arg}: {ex.Message}"); result = 1; }
            }

            return result;
        }
    }
}