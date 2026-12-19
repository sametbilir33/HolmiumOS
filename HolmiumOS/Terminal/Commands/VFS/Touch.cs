using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Touch : ICommand
    {
        public string Name => "touch";
        public string Description => "Dosya oluşturur veya değiştirilme zamanını günceller.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: touch file..."); return 1; }

            foreach (string path in args)
            {
                try
                {
                    string resolved = context.ResolvePath(path);

                    if (FileSystemManager.DirectoryExists(resolved))
                        throw new IOException("Bir dizin: " + path);

                    if (FileSystemManager.IsDeviceFile(resolved))
                        throw new IOException("Sanal aygit dosyasinin zamani degistirilemez.");

                    using (FileSystemManager.OpenStream(resolved, FileMode.OpenOrCreate, FileAccess.Write)) { }
                    FileSystemManager.SetLastWriteTimeUtc(resolved, DateTime.UtcNow);
                }
                catch (Exception ex) { VfsCommand.Error(context, "touch: " + ex.Message); return 1; }
            }

            return 0;
        }
    }
}