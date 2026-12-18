namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Echo : ICommand
    {
        public string Name => "echo";
        public string Description => "Metni standart çıktıya yazar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool newline = true;
            int start = 0;
            if (args.Length > 0 && args[0] == "-n") { newline = false; start = 1; }
            context.Write(string.Join(" ", args.Skip(start)) + (newline ? "\n" : ""));
            return 0;
        }
    }
}