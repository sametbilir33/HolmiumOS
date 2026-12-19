namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Basename : ICommand
    {
        public string Name => "basename";
        public string Description => "Dosya yolunun son bileşenini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length < 1 || args.Length > 2) { VfsCommand.Error(context, "Usage: basename path [suffix]"); return 1; }

            string path = args[0].TrimEnd('/');
            string name = path.Length == 0 ? "/" : path.Substring(path.LastIndexOf('/') + 1);

            if (args.Length == 2 && args[1].Length > 0 && name.EndsWith(args[1], StringComparison.Ordinal) && name.Length > args[1].Length)
                name = name.Substring(0, name.Length - args[1].Length);

            VfsCommand.Write(context, name + "\n");
            return 0;
        }
    }
}