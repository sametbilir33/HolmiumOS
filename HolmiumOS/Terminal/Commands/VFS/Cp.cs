using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Cp : ICommand
    {
        public string Name => "cp";
        public string Description => "Dosyaları kopyalar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool overwrite = true;
            List<string> paths = new List<string>();

            foreach (string arg in args)
            {
                if (arg == "-n" || arg == "--no-clobber")
                    overwrite = false;
                else if (arg == "-f" || arg == "--force")
                    overwrite = true;
                else if (arg == "--")
                    continue;
                else if (arg.StartsWith("-"))
                {
                    Error(context, $"cp: bilinmeyen seçenek: {arg}");
                    return 1;
                }
                else
                    paths.Add(arg);
            }

            if (paths.Count != 2)
            {
                Error(context, "Kullanım: cp [-f | -n] kaynak hedef");
                return 1;
            }

            try
            {
                string source = FileSystemManager.ResolvePath(paths[0]);
                string destination = FileSystemManager.ResolvePath(paths[1]);

                if (Directory.Exists(source))
                    throw new IOException("Şimdilik yalnızca dosyalar kopyalanabilir.");

                if (Directory.Exists(destination))
                {
                    int separator = source.LastIndexOf('/');
                    string fileName = separator >= 0 ? source.Substring(separator + 1) : source;
                    destination = destination.TrimEnd('/') + "/" + fileName;
                }

                FileSystemManager.CopyFile(source, destination, overwrite);
                return 0;
            }
            catch (Exception ex)
            {
                Error(context, "cp: " + ex.Message);
                return 1;
            }
        }

        private static void Error(CommandContext context, string message)
        {
            byte[] data = global::System.Text.Encoding.UTF8.GetBytes(message + "\n");
            context.StandardError.Write(data, 0, data.Length);
            context.StandardError.Flush();
        }
    }
}