using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Printenv : ICommand
    {
        public string Name => "printenv";
        public string Description => "Ortam değişkenlerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                foreach (var variable in context.EnvironmentVariables.All.OrderBy(x => x.Key, StringComparer.Ordinal))
                    context.Write(variable.Value + "\n");
                return 0;
            }

            int exitCode = 0;

            foreach (string name in args)
            {
                if (context.EnvironmentVariables.TryGet(name, out string value))
                    context.Write(value + "\n");
                else
                    exitCode = 1;
            }

            return exitCode;
        }
    }
}