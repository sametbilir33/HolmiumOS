
namespace HolmiumOS.Terminal.Shell
{
    public enum ShellTokenType
    {
        Word,
        Pipe,
        RedirectOutput,
        RedirectAppend,
        RedirectInput,
        HereDocument,
        RedirectError,
        RedirectErrorAppend,
        RedirectErrorToOutput
    }

    public sealed class ShellToken
    {
        public ShellTokenType Type { get; }
        public string Value { get; }
        public int Position { get; }

        public ShellToken(ShellTokenType type, string value, int position)
        {
            Type = type;
            Value = value;
            Position = position;
        }

        public override string ToString()
        {
            return $"{Type}: {Value}";
        }
    }
}
