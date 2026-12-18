using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Rm : ICommand
    {
        public string Name => "rm";
        public string Description => "Dosya veya dizin siler.";

        public int Execute(CommandContext context, string[] args)
        {
            bool recursive = false;
            bool force = false;
            List<string> paths = new List<string>();
            foreach (string arg in args) { if (arg == "-r" || arg == "-R") recursive = true; else if (arg == "-f") force = true; else if (arg.StartsWith("-")) { VfsCommand.Error(context, "Usage: rm [-r] [-f] path..."); return 1; } else paths.Add(arg); }
            if (paths.Count == 0) { VfsCommand.Error(context, "Usage: rm [-r] [-f] path..."); return 1; }

            foreach (string item in paths)
            {
                try
                {
                    string path = context.ResolvePath(item);
                    if (Directory.Exists(path))
                    {
                        if (!recursive) throw new IOException("Dizin silmek için -r kullanın.");
                        if (path == "/" || path == "/mnt") throw new IOException("Bu dizin silinemez.");
                        FileSystemManager.DeleteDirectory(path, true);
                    }
                    else if (FileSystemManager.FileExists(path)) FileSystemManager.DeleteFile(path);
                    else if (!force) throw new FileNotFoundException("Dosya bulunamadı: " + item);
                }
                catch (Exception ex) { if (!force) { VfsCommand.Error(context, "rm: " + ex.Message); return 1; } }
            }
            return 0;
        }
    }
}