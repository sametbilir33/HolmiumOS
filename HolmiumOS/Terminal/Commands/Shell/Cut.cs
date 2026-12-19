namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Cut : ICommand
    {
        public string Name => "cut";
        public string Description => "Satırlardan belirtilen sütunları seçer.";

        public int Execute(CommandContext context, string[] args)
        {
            string delimiter = "\t";
            string? fields = null;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-d" && i + 1 < args.Length) delimiter = args[++i];
                else if (args[i] == "-f" && i + 1 < args.Length) fields = args[++i];
                else { context.WriteError("Usage: cut -f LIST [-d DELIMITER]\n"); return 1; }
            }

            if (string.IsNullOrEmpty(fields) || delimiter.Length == 0) { context.WriteError("cut: missing field list or delimiter.\n"); return 1; }

            try
            {
                using var reader = new StreamReader(context.StandardInput, global::System.Text.Encoding.UTF8, true, 1024, true);
                string? line;

                while ((line = reader.ReadLine()) != null)
                {
                    context.ThrowIfCancellationRequested();
                    string[] columns = line.Split(new[] { delimiter }, StringSplitOptions.None);
                    var selected = new List<string>();

                    foreach (string part in fields.Split(','))
                    {
                        if (int.TryParse(part, out int field) && field > 0 && field <= columns.Length) selected.Add(columns[field - 1]);
                    }

                    context.Write(string.Join(delimiter, selected) + "\n");
                }

                return 0;
            }
            catch (Exception ex) { context.WriteError("cut: " + ex.Message + "\n"); return 1; }
        }
    }
}