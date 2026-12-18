using System.Collections.Generic;

namespace HolmiumOS.Terminal.Shell
{
    public sealed class ShellNode
    {
        public List<ShellCommandNode> Commands { get; } = new List<ShellCommandNode>();
    }

    public sealed class ShellCommandNode
    {
        public List<string> Arguments { get; } = new List<string>();
        public List<ShellRedirection> Redirections { get; } = new List<ShellRedirection>();
    }

    public sealed class ShellRedirection
    {
        public ShellTokenType Type { get; }
        public string Target { get; }
        public string HereDocumentContent { get; set; } = string.Empty;

        public ShellRedirection(ShellTokenType type, string target)
        {
            Type = type;
            Target = target;
        }
    }
}
