using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Env : ICommand
    {
        public string Name => "env";
        public string Description => "Ortam değişkenlerini görüntüler ve düzenler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                foreach (var variable in context.EnvironmentVariables.All.OrderBy(x => x.Key, StringComparer.Ordinal))
                    context.Write($"{variable.Key}={variable.Value}\n");
                return 0;
            }

            if (args.Length == 1 && args[0] == "-u")
            {
                context.WriteError("Usage: env -u <NAME>\n");
                return 1;
            }

            if (args.Length == 2 && args[0] == "-u")
            {
                return context.EnvironmentVariables.Remove(args[1]) ? 0 : 1;
            }

            if (args.Length == 1)
            {
                int separator = args[0].IndexOf('=');
                if (separator < 1)
                {
                    if (context.EnvironmentVariables.TryGet(args[0], out string value))
                    {
                        context.Write(value + "\n");
                        return 0;
                    }

                    context.WriteError("env: variable not found: " + args[0] + "\n");
                    return 1;
                }

                string name = args[0].Substring(0, separator);
                string variableValue = args[0].Substring(separator + 1);

                try
                {
                    context.EnvironmentVariables.Set(name, variableValue);
                    return 0;
                }
                catch (ArgumentException ex)
                {
                    context.WriteError("env: " + ex.Message + "\n");
                    return 1;
                }
            }

            context.WriteError("Usage: env [NAME[=VALUE]] | env -u NAME\n");
            return 1;
        }
    }
}