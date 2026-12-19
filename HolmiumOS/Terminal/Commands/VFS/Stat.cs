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

                    if (FileSystemManager.IsDeviceFile(path))
                    {
                        VfsCommand.Write(context, $"  File: {path}\n  Type: character device\n  Size: virtual\n");
                        continue;
                    }

                    FileSystemManager.FileMetadata info = FileSystemManager.GetMetadata(path);
                    string type = info.IsDirectory ? "directory" : "regular file";
                    string size = info.IsDirectory ? "" : $"  Size: {info.Length} bytes\n";

                    VfsCommand.Write(context, $"  File: {path}\n  Type: {type}\n{size}  Created: {info.CreationTimeUtc:O}\n  Modified: {info.LastWriteTimeUtc:O}\n");
                }
                catch (Exception ex) { VfsCommand.Error(context, $"stat: {arg}: {ex.Message}"); result = 1; }
            }

            return result;
        }
    }
}