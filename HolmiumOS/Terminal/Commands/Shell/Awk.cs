using System.IO;
using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Awk : ICommand
    {
        public string Name => "awk";
        public string Description => "Satırlardan alanları seçerek çıktı üretir.";

        public int Execute(CommandContext context, string[] args)
        {
            string delimiter = "";
            int index = 0;

            if (args.Length >= 2 && args[0] == "-F")
            {
                delimiter = args[1];
                index = 2;
            }

            if (args.Length - index < 1 || args.Length - index > 2)
            {
                context.WriteError("Usage: awk [-F DELIMITER] '{print $1}' [FILE]\n");
                return 1;
            }

            string script = args[index].Trim();
            if (script.StartsWith("{") && script.EndsWith("}")) script = script.Substring(1, script.Length - 2).Trim();
            if (!script.StartsWith("print ", StringComparison.Ordinal))
            {
                context.WriteError("awk: only print expressions are supported.\n");
                return 1;
            }

            string[] fields = script.Substring(6).Trim().TrimEnd(';').Split(',');
            foreach (string field in fields)
            {
                string token = field.Trim();
                if (token.Length < 2 || token[0] != '$' || !int.TryParse(token.Substring(1), out int number) || number < 0)
                {
                    context.WriteError("awk: supported expressions are $0, $1, $2, etc.\n");
                    return 1;
                }
            }

            Stream input = context.StandardInput;
            bool closeInput = false;

            try
            {
                if (args.Length - index == 2)
                {
                    input = FileSystemManager.OpenStream(args[index + 1], FileMode.Open, FileAccess.Read, context.WorkingDirectory);
                    closeInput = true;
                }

                using var reader = new StreamReader(input, Encoding.UTF8, true, 1024, true);
                string? line;

                while ((line = reader.ReadLine()) != null)
                {
                    context.ThrowIfCancellationRequested();
                    string[] columns = string.IsNullOrEmpty(delimiter) ? line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries) : line.Split(new[] { delimiter }, StringSplitOptions.None);
                    var output = new List<string>();

                    foreach (string field in fields)
                    {
                        int number = int.Parse(field.Trim().Substring(1));
                        output.Add(number == 0 ? line : number <= columns.Length ? columns[number - 1] : "");
                    }

                    context.Write(string.Join(" ", output) + "\n");
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("awk: " + ex.Message + "\n");
                return 1;
            }
            finally
            {
                if (closeInput) input.Dispose();
            }
        }
    }
}