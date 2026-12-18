namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Clear : ICommand
    {
        public string Name => "clear";
        public string Description => "Terminal ekranını temizler.";

        public int Execute(CommandContext context, string[] args)
        {
            context.ClearScreen();
            return 0;
        }
    }
}