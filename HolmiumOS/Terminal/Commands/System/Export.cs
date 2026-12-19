using HolmiumOS.Terminal.Commands;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Export : ICommand
    {
        public string Name => "export";
        public string Description => "Create or update exported environment variables.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                foreach (var item in context.EnvironmentVariables.All.OrderBy(x => x.Key))
                    context.Write($"export {item.Key}='{item.Value}'\n");

                return 0;
            }

            foreach (string arg in args)
            {
                int separator = arg.IndexOf('=');
                string name = separator < 0 ? arg : arg.Substring(0, separator);
                string value = separator < 0 ? string.Empty : arg.Substring(separator + 1);

                if (string.IsNullOrWhiteSpace(name) || !(char.IsLetter(name[0]) || name[0] == '_') || name.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
                {
                    context.WriteError($"export: invalid variable name: {name}\n");
                    return 1;
                }

                context.EnvironmentVariables.Set(name, value);
            }

            return 0;
        }
    }
}