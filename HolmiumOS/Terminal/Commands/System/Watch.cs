using System.Globalization;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Watch : ICommand
    {
        public string Name => "watch";
        public string Description => "Bir komutu belirli aralıklarla çalıştırır.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                context.WriteError("Usage: watch [-n seconds] <command> [args...]\n");
                return 1;
            }

            double interval = 2;
            int commandIndex = 0;

            if (args[0] == "-n")
            {
                if (args.Length < 3 ||
                    !double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out interval) ||
                    double.IsNaN(interval) || double.IsInfinity(interval) ||
                    interval <= 0 || interval > 86400)
                {
                    context.WriteError("watch: invalid interval.\n");
                    return 1;
                }

                commandIndex = 2;
            }

            string[] commandArgs = args.Skip(commandIndex).ToArray();
            if (commandArgs.Length == 0)
            {
                context.WriteError("watch: missing command.\n");
                return 1;
            }

            while (true)
            {
                context.ThrowIfCancellationRequested();
                context.ClearScreen();
                context.Write($"Every {interval.ToString(CultureInfo.InvariantCulture)}s: {string.Join(" ", commandArgs)}\n");
                context.Write($"Time: {DateTime.Now:HH:mm:ss}\n\n");

                int result = context.ExecuteCommand(commandArgs);
                context.Write($"\nExit status: {result}\n");

                int remaining = (int)Math.Ceiling(interval * 1000);
                while (remaining > 0)
                {
                    context.ThrowIfCancellationRequested();
                    int delay = Math.Min(remaining, 100);
                    Thread.Sleep(delay);
                    remaining -= delay;
                }
            }
        }
    }
}