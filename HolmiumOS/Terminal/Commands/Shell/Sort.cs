namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Sort : ICommand
    {
        public string Name => "sort";
        public string Description => "Satırları alfabetik olarak sıralar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool reverse = args.Contains("-r");
            var lines = new List<string>();

            try
            {
                using var reader = new StreamReader(context.StandardInput, global::System.Text.Encoding.UTF8, true, 1024, true);
                string? line;

                while ((line = reader.ReadLine()) != null)
                {
                    context.ThrowIfCancellationRequested();
                    lines.Add(line);
                }

                lines.Sort(StringComparer.Ordinal);
                if (reverse) lines.Reverse();

                foreach (string item in lines) context.Write(item + "\n");
                return 0;
            }
            catch (Exception ex) { context.WriteError("sort: " + ex.Message + "\n"); return 1; }
        }
    }
}