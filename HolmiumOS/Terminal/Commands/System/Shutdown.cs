using Cosmos.Kernel.System;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Shutdown : ICommand
    {
        public string Name => "shutdown";
        public string Description => "Sistemi kapatır.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: shutdown\n");
                return 1;
            }

            return PowerCommandHelper.Execute(context, "shutdown", () => Power.Shutdown());
        }
    }
}