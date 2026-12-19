namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Halt : ICommand
    {
        public string Name => "halt";
        public string Description => "Kernel'i durdurur.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: halt\n");
                return 1;
            }

            return PowerCommandHelper.Execute(context, "halt", () =>
            {
                if (global::HolmiumOS.Kernel.Current == null)
                    throw new InvalidOperationException("Kernel instance bulunamadi.");

                global::HolmiumOS.Kernel.Current.Stop();
            });
        }
    }
}