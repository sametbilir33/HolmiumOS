using System.Text;

namespace HolmiumOS.Terminal.Shell
{
    public static class HereDocumentReader
    {
        public static async Task CollectAsync(ShellNode node, TerminalInput input, CancellationToken cancellationToken = default)
        {
            if (node == null)
                throw new ArgumentNullException(nameof(node));

            if (input == null)
                throw new ArgumentNullException(nameof(input));

            foreach (ShellCommandNode command in node.Commands)
            {
                foreach (ShellRedirection redirection in command.Redirections)
                {
                    if (redirection.Type != ShellTokenType.HereDocument)
                        continue;

                    StringBuilder content = new StringBuilder();

                    while (true)
                    {
                        string line = await input.ReadLineAsync(true, true, cancellationToken);

                        if (line == redirection.Target)
                            break;

                        content.Append(line);
                        content.Append('\n');
                    }

                    redirection.HereDocumentContent = content.ToString();
                }
            }
        }
    }
}