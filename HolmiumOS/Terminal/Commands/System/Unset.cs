using HolmiumOS.Terminal.Commands;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Unset : ICommand
    {
        public string Name => "unset";
        public string Description => "Remove environment variables.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                context.WriteError("unset: usage: unset NAME [NAME...]\n");
                return 2;
            }

            int exitCode = 0;

            foreach (string name in args)
            {
                if (string.IsNullOrWhiteSpace(name) || !(char.IsLetter(name[0]) || name[0] == '_') || name.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
                {
                    context.WriteError($"unset: invalid variable name: {name}\n");
                    exitCode = 1;
                    continue;
                }

                context.EnvironmentVariables.Remove(name);
            }

            return exitCode;
        }
    }
}