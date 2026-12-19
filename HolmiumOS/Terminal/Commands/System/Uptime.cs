using System.Diagnostics;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Uptime : ICommand
    {
        public string Name => "uptime";
        public string Description => "Sistemin çalışma süresini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: uptime\n");
                return 2;
            }

            if (global::HolmiumOS.Kernel.BootTimestamp == 0)
            {
                context.WriteError("uptime: boot timestamp unavailable.\n");
                return 1;
            }

            TimeSpan uptime = Stopwatch.GetElapsedTime(global::HolmiumOS.Kernel.BootTimestamp);

            context.Write("up ");

            if (uptime.Days > 0)
                context.Write(uptime.Days + " days, ");

            context.Write(uptime.Hours.ToString("00") + ":" + uptime.Minutes.ToString("00") + ":" + uptime.Seconds.ToString("00") + "\n");

            return 0;
        }
    }
}