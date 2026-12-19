using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Du : ICommand
    {
        public string Name => "du";
        public string Description => "Dosya ve dizinlerin disk kullanımını gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            bool summary = args.Contains("-s") || args.Contains("--summarize");
            List<string> paths = args.Where(x => !x.StartsWith("-")).ToList();
            if (paths.Count == 0) paths.Add(context.WorkingDirectory);
            int result = 0;

            foreach (string item in paths)
            {
                try
                {
                    string path = context.ResolvePath(item);
                    long size = GetSize(path);
                    VfsCommand.Write(context, $"{VfsCommand.FormatSize(size),10}\t{path}\n");
                }
                catch (Exception ex) { VfsCommand.Error(context, $"du: {item}: {ex.Message}"); result = 1; }
            }

            return result;
        }

        private static long GetSize(string path)
        {
            if (FileSystemManager.FileExists(path))
            {
                if (FileSystemManager.IsDeviceFile(path))
                    return 0;

                return FileSystemManager.GetMetadata(path).Length;
            }

            if (!FileSystemManager.DirectoryExists(path))
                throw new FileNotFoundException("Dosya veya dizin bulunamadi: " + path);

            long total = 0;

            foreach (string file in FileSystemManager.GetFiles(path))
                total += FileSystemManager.GetMetadata(file).Length;

            foreach (string directory in FileSystemManager.GetDirectories(path))
                total += GetSize(directory);

            return total;
        }
    }
}