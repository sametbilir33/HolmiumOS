namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Pause : ICommand
    {
        public string Name => "pause";
        public string Description => "Devam etmek için Enter tuşunu bekler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: pause\n");
                return 1;
            }

            context.Write("Press Enter to continue...");
            context.ReadLine();
            return 0;
        }
    }
}