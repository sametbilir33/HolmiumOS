namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Dirname : ICommand
    {
        public string Name => "dirname";
        public string Description => "Dosya yolunun dizin kısmını gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: dirname path..."); return 1; }

            foreach (string arg in args)
            {
                string path = arg.TrimEnd('/');
                string result;

                if (path.Length == 0)
                    result = "/";
                else
                {
                    int index = path.LastIndexOf('/');
                    result = index < 0 ? "." : index == 0 ? "/" : path.Substring(0, index);
                }

                VfsCommand.Write(context, result + "\n");
            }

            return 0;
        }
    }
}