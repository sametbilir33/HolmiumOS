using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Ls : ICommand
    {
        public string Name => "ls";
        public string Description => "Dosya ve dizinleri listeler.";

        public int Execute(CommandContext context, string[] args)
        {
            bool longFormat = false;
            string path = context.WorkingDirectory;

            foreach (string arg in args)
            {
                if (arg == "-l") longFormat = true;
                else if (arg.StartsWith("-")) { VfsCommand.Error(context, "Usage: ls [-l] [path]"); return 1; }
                else path = context.ResolvePath(arg);
            }

            try
            {
                if (FileSystemManager.FileExists(path) && !Directory.Exists(path))
                {
                    VfsCommand.Write(context, VfsCommand.Name(path) + "\n");
                    return 0;
                }

                string[] directories = FileSystemManager.GetDirectories(path);
                string[] files = FileSystemManager.GetFiles(path);

                foreach (string directory in directories)
                {
                    string name = VfsCommand.Name(directory);
                    if (longFormat) VfsCommand.Write(context, $"drwxr-xr-x  <DIR>  {name}\n");
                    else VfsCommand.Write(context, name + "/  ");
                }

                foreach (string file in files)
                {
                    string name = VfsCommand.Name(file);
                    if (longFormat)
                    {
                        long size = new FileInfo(file).Length;
                        VfsCommand.Write(context, $"-rw-r--r--  {size,10}  {name}\n");
                    }
                    else VfsCommand.Write(context, name + "  ");
                }

                if (!longFormat) VfsCommand.Write(context, "\n");
                return 0;
            }
            catch (Exception ex) { VfsCommand.Error(context, "ls: " + ex.Message); return 1; }
        }
    }
}