using System.Globalization;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Sleep : ICommand
    {
        public string Name => "sleep";
        public string Description => "Belirtilen süre kadar bekler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 1)
            {
                context.WriteError("Usage: sleep <seconds>[s|m|h]\n");
                return 1;
            }

            string input = args[0];
            double multiplier = 1;

            if (input.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
            {
                multiplier = 0.001;
                input = input.Substring(0, input.Length - 2);
            }
            else if (input.EndsWith("s", StringComparison.OrdinalIgnoreCase))
                input = input.Substring(0, input.Length - 1);
            else if (input.EndsWith("m", StringComparison.OrdinalIgnoreCase))
            {
                multiplier = 60;
                input = input.Substring(0, input.Length - 1);
            }
            else if (input.EndsWith("h", StringComparison.OrdinalIgnoreCase))
            {
                multiplier = 3600;
                input = input.Substring(0, input.Length - 1);
            }

            if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount) ||
                double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0 ||
                amount * multiplier > int.MaxValue / 1000.0)
            {
                context.WriteError("sleep: invalid duration.\n");
                return 1;
            }

            int milliseconds = (int)Math.Ceiling(amount * multiplier * 1000);

            try
            {
                int remaining = milliseconds;
                while (remaining > 0)
                {
                    context.ThrowIfCancellationRequested();
                    int interval = Math.Min(remaining, 100);
                    Thread.Sleep(interval);
                    remaining -= interval;
                }

                return 0;
            }
            catch (OperationCanceledException)
            {
                return 130;
            }
        }
    }
}