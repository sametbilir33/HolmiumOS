using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Cd : ICommand
    {
        public string Name => "cd";
        public string Description => "Çalışma dizinini değiştirir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1) { VfsCommand.Error(context, "Usage: cd [directory]"); return 1; }
            string path = context.ResolvePath(args.Length == 0 ? "~" : args[0]);
            if (!PermissionManager.CanEnter(path)) { VfsCommand.Error(context, "cd: erişim reddedildi: " + path); return 1; }
            if (!Directory.Exists(path)) { VfsCommand.Error(context, "cd: dizin bulunamadı: " + path); return 1; }
            context.SetWorkingDirectory(path);
            return 0;
        }
    }
}