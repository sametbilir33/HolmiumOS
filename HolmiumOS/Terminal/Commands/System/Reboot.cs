using Cosmos.Kernel.System;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Reboot : ICommand
    {
        public string Name => "reboot";
        public string Description => "Sistemi yeniden başlatır.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: reboot\n");
                return 1;
            }

            return PowerCommandHelper.Execute(context, "reboot", () => Power.Reboot());
        }
    }
}