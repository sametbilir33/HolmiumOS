using System.Globalization;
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
                if (arg == "-l")
                    longFormat = true;
                else if (arg.StartsWith("-"))
                {
                    VfsCommand.Error(context, "Usage: ls [-l] [path]");
                    return 1;
                }
                else
                    path = context.ResolvePath(arg);
            }

            try
            {
                if (FileSystemManager.FileExists(path) && !FileSystemManager.DirectoryExists(path))
                {
                    if (longFormat)
                    {
                        WriteHeader(context);
                        WriteFileEntry(context, path);
                    }
                    else
                    {
                        VfsCommand.Write(context, VfsCommand.Name(path) + (FileSystemManager.IsDeviceFile(path) ? " [device]" : "") + "\n");
                    }

                    return 0;
                }

                string[] directories = FileSystemManager.GetDirectories(path);
                string[] files = FileSystemManager.GetFiles(path);

                if (longFormat && (directories.Length > 0 || files.Length > 0))
                    WriteHeader(context);

                foreach (string directory in directories)
                {
                    string name = VfsCommand.Name(directory);

                    if (longFormat)
                        WriteDirectoryEntry(context, directory);
                    else
                        VfsCommand.Write(context, name + "/  ");
                }

                foreach (string file in files)
                {
                    string name = VfsCommand.Name(file);

                    if (longFormat)
                        WriteFileEntry(context, file);
                    else
                        VfsCommand.Write(context, name + (FileSystemManager.IsDeviceFile(file) ? " [device]" : "") + "  ");
                }

                if (!longFormat)
                    VfsCommand.Write(context, "\n");

                return 0;
            }
            catch (Exception ex)
            {
                VfsCommand.Error(context, "ls: " + ex.Message);
                return 1;
            }
        }

        private static void WriteHeader(CommandContext context)
        {
            VfsCommand.Write(context, $"{"TYPE",-4} {"MODE",-4} {"DEL",-3} {"SIZE",10}  NAME\n");
        }

        private static void WriteDirectoryEntry(CommandContext context, string path)
        {
            string childProbe = path.TrimEnd('/') + "/.ls-permission-check";
            string mode = (PermissionManager.CanRead(path) ? "r" : "-") +
                          (PermissionManager.CanCreate(childProbe) && PermissionManager.CanDelete(childProbe) ? "w" : "-") +
                          (PermissionManager.CanEnter(path) ? "x" : "-");

            string canDelete = PermissionManager.CanDelete(path) ? "yes" : "no";

            VfsCommand.Write(context, $"{"d",-4} {mode,-4} {canDelete,-3} {"<DIR>",10}  {VfsCommand.Name(path)}\n");
        }

        private static void WriteFileEntry(CommandContext context, string path)
        {
            bool isDevice = FileSystemManager.IsDeviceFile(path);
            string mode = (isDevice || PermissionManager.CanRead(path) ? "r" : "-") +
                          (isDevice || PermissionManager.CanWrite(path) ? "w" : "-") +
                          "-";

            string canDelete = !isDevice && PermissionManager.CanDelete(path) ? "yes" : "no";
            string type = isDevice ? "c" : "-";
            string size = "-";

            if (!isDevice && FileSystemManager.TryGetMetadata(path, out FileSystemManager.FileMetadata metadata))
                size = metadata.Length.ToString("N0", CultureInfo.InvariantCulture);

            VfsCommand.Write(context, $"{type,-4} {mode,-4} {canDelete,-3} {size,10}  {VfsCommand.Name(path)}\n");
        }
    }
}