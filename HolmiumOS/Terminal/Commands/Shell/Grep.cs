namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Grep : ICommand
    {
        public string Name => "grep";
        public string Description => "Satırlarda belirtilen metni arar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool ignoreCase = args.Contains("-i");
            string pattern = args.FirstOrDefault(a => a != "-i") ?? "";

            if (string.IsNullOrEmpty(pattern)) { context.WriteError("Usage: grep [-i] PATTERN\n"); return 1; }

            try
            {
                using var reader = new StreamReader(context.StandardInput, global::System.Text.Encoding.UTF8, true, 1024, true);
                string? line;
                StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

                while ((line = reader.ReadLine()) != null)
                {
                    context.ThrowIfCancellationRequested();
                    if (line.Contains(pattern, comparison)) context.Write(line + "\n");
                }

                return 0;
            }
            catch (Exception ex) { context.WriteError("grep: " + ex.Message + "\n"); return 1; }
        }
    }
}