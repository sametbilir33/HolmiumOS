using System.Globalization;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Date : ICommand
    {
        public string Name => "date";
        public string Description => "Sistem tarihini ve saatini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: date\n");
                return 1;
            }

            context.Write(DateTime.Now.ToString("ddd MMM dd HH:mm:ss yyyy", CultureInfo.InvariantCulture) + "\n");
            return 0;
        }
    }
}