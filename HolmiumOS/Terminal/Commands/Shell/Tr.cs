namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Tr : ICommand
    {
        public string Name => "tr";
        public string Description => "Karakterleri dönüştürür veya siler.";

        public int Execute(CommandContext context, string[] args)
        {
            bool delete = args.Length > 0 && args[0] == "-d";
            int offset = delete ? 1 : 0;

            if (args.Length - offset != (delete ? 1 : 2))
            {
                context.WriteError("Usage: tr [-d] SET1 [SET2]\n");
                return 1;
            }

            string set1 = args[offset];
            string set2 = delete ? "" : args[offset + 1];

            if (!delete && set2.Length == 0)
            {
                context.WriteError("tr: SET2 cannot be empty.\n");
                return 1;
            }

            try
            {
                using (var reader = new StreamReader(context.StandardInput, global::System.Text.Encoding.UTF8, true, 1024, true))
                {
                    int value;
                    while ((value = reader.Read()) != -1)
                    {
                        context.ThrowIfCancellationRequested();
                        char current = (char)value;
                        int index = set1.IndexOf(current);

                        if (index < 0) context.Write(current.ToString());
                        else if (!delete) context.Write(set2[Math.Min(index, set2.Length - 1)].ToString());
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("tr: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}