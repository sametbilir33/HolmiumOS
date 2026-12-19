using System.IO;
using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Sed : ICommand
    {
        public string Name => "sed";
        public string Description => "Satırlardaki metinleri değiştirir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length < 1 || args.Length > 2)
            {
                context.WriteError("Usage: sed 's/OLD/NEW/[g]' [FILE]\n");
                return 1;
            }

            string[] parts = args[0].Split(new[] { '/' }, 4);

            if (parts.Length < 3 || parts[0] != "s" || string.IsNullOrEmpty(parts[1]))
            {
                context.WriteError("sed: only s/OLD/NEW/[g] is supported.\n");
                return 1;
            }

            string oldValue = parts[1];
            string newValue = parts[2];
            bool global = parts.Length == 4 && parts[3] == "g";
            Stream input = context.StandardInput;
            bool closeInput = false;

            try
            {
                if (args.Length == 2)
                {
                    input = FileSystemManager.OpenStream(args[1], FileMode.Open, FileAccess.Read, context.WorkingDirectory);
                    closeInput = true;
                }

                using var reader = new StreamReader(input, Encoding.UTF8, true, 1024, true);
                string? line;

                while ((line = reader.ReadLine()) != null)
                {
                    context.ThrowIfCancellationRequested();

                    if (global)
                    {
                        line = line.Replace(oldValue, newValue, StringComparison.Ordinal);
                    }
                    else
                    {
                        int index = line.IndexOf(oldValue, StringComparison.Ordinal);
                        if (index >= 0) line = line.Substring(0, index) + newValue + line.Substring(index + oldValue.Length);
                    }

                    context.Write(line + "\n");
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("sed: " + ex.Message + "\n");
                return 1;
            }
            finally
            {
                if (closeInput) input.Dispose();
            }
        }
    }
}