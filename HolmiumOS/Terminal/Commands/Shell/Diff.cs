using System.IO;
using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Diff : ICommand
    {
        public string Name => "diff";
        public string Description => "İki dosyanın satırlarını karşılaştırır.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 2)
            {
                context.WriteError("Usage: diff FILE1 FILE2\n");
                return 2;
            }

            try
            {
                List<string> first = ReadLines(context, args[0]);
                List<string> second = ReadLines(context, args[1]);
                int count = Math.Max(first.Count, second.Count);
                bool different = false;

                for (int i = 0; i < count; i++)
                {
                    context.ThrowIfCancellationRequested();

                    if (i >= first.Count)
                    {
                        context.Write("+ " + second[i] + "\n");
                        different = true;
                    }
                    else if (i >= second.Count)
                    {
                        context.Write("- " + first[i] + "\n");
                        different = true;
                    }
                    else if (first[i] != second[i])
                    {
                        context.Write("- " + first[i] + "\n");
                        context.Write("+ " + second[i] + "\n");
                        different = true;
                    }
                }

                return different ? 1 : 0;
            }
            catch (Exception ex)
            {
                context.WriteError("diff: " + ex.Message + "\n");
                return 2;
            }
        }

        private static List<string> ReadLines(CommandContext context, string path)
        {
            using Stream input = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read, context.WorkingDirectory);
            using StreamReader reader = new StreamReader(input, Encoding.UTF8, true);
            var lines = new List<string>();
            string? line;

            while ((line = reader.ReadLine()) != null)
            {
                context.ThrowIfCancellationRequested();
                lines.Add(line);
            }

            return lines;
        }
    }
}