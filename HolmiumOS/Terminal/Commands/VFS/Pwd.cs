namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Pwd : ICommand
    {
        public string Name => "pwd";
        public string Description => "Geçerli çalışma dizinini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0) { VfsCommand.Error(context, "Usage: pwd"); return 1; }
            VfsCommand.Write(context, context.WorkingDirectory + "\n");
            return 0;
        }
    }
}