using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Mkdir : ICommand
    {
        public string Name => "mkdir";
        public string Description => "Yeni dizin oluşturur.";

        public int Execute(CommandContext context, string[] args)
        {
            bool parents = false;
            List<string> paths = new List<string>();

            foreach (string arg in args) { if (arg == "-p") parents = true; else if (arg.StartsWith("-")) { VfsCommand.Error(context, "Usage: mkdir [-p] directory..."); return 1; } else paths.Add(arg); }

            if (paths.Count == 0) { VfsCommand.Error(context, "Usage: mkdir [-p] directory..."); return 1; }

            foreach (string item in paths)
            {
                try
                {
                    string path = context.ResolvePath(item);

                    if (!parents) FileSystemManager.CreateDirectory(path);
                    else
                    {
                        string current = "/";
                        foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
                        {
                            current = current == "/" ? "/" + part : current + "/" + part;

                            if (!FileSystemManager.DirectoryExists(current) && !FileSystemManager.FileExists(current)) FileSystemManager.CreateDirectory(current);
                            else if (FileSystemManager.FileExists(current)) throw new IOException("Aynı adda dosya var: " + current);
                        }
                    }
                }
                catch (Exception ex) { VfsCommand.Error(context, "mkdir: " + ex.Message); return 1; }
            }

            return 0;
        }
    }
}