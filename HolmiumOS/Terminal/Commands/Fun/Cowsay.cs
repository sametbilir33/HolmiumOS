namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Cowsay : ICommand
    {
        public string Name => "cowsay";
        public string Description => "Verilen metni ASCII inek balonunda gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            string message = args.Length == 0 ? "Moo!" : string.Join(" ", args);

            if (message.Length == 0)
                message = "Moo!";

            string border = new string('-', message.Length + 2);

            context.Write(
                " " + border + "\n" +
                "< " + message + " >\n" +
                " " + border + "\n" +
                "        \\   ^__^\n" +
                "         \\  (oo)\\_______\n" +
                "            (__)\\       )\\/\\\n" +
                "                ||----w |\n" +
                "                ||     ||\n");

            return 0;
        }
    }
}