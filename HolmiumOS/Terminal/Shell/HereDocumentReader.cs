using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Shell
{
    public static class HereDocumentReader
    {
        public static async Task CollectAsync(ShellNode node, TerminalInput input)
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
                        string line = await input.ReadLineAsync();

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