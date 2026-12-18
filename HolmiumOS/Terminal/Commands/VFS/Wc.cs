using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Wc : ICommand
    {
        public string Name => "wc";
        public string Description => "Satır, kelime ve bayt sayılarını hesaplar.";

        private struct Counts
        {
            public long Lines;
            public long Words;
            public long Bytes;
        }

        public int Execute(CommandContext context, string[] args)
        {
            bool showLines = false, showWords = false, showBytes = false, optionsEnded = false;
            List<string> paths = new List<string>();

            foreach (string arg in args)
            {
                if (!optionsEnded && arg == "--") { optionsEnded = true; continue; }
                if (!optionsEnded && (arg == "-l" || arg == "--lines")) showLines = true;
                else if (!optionsEnded && (arg == "-w" || arg == "--words")) showWords = true;
                else if (!optionsEnded && (arg == "-c" || arg == "--bytes")) showBytes = true;
                else if (!optionsEnded && arg.StartsWith("-") && arg != "-")
                {
                    if (arg.Length > 2 && arg[0] == '-')
                    {
                        foreach (char option in arg.Substring(1))
                        {
                            if (option == 'l') showLines = true;
                            else if (option == 'w') showWords = true;
                            else if (option == 'c') showBytes = true;
                            else { VfsCommand.Error(context, "wc: gecersiz secenek: -" + option); return 1; }
                        }
                    }
                    else { VfsCommand.Error(context, "wc: gecersiz secenek: " + arg); return 1; }
                }
                else paths.Add(arg);
            }

            if (!showLines && !showWords && !showBytes)
                showLines = showWords = showBytes = true;

            if (paths.Count == 0)
            {
                try { Print(context, Count(context.StandardInput), null, showLines, showWords, showBytes); return 0; }
                catch (Exception ex) { VfsCommand.Error(context, "wc: " + ex.Message); return 1; }
            }

            Counts total = new Counts();
            int result = 0;

            foreach (string item in paths)
            {
                try
                {
                    if (item == "-")
                        Print(context, Count(context.StandardInput), null, showLines, showWords, showBytes);
                    else
                    {
                        string path = context.ResolvePath(item);
                        using Stream stream = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read);
                        Counts counts = Count(stream);
                        Print(context, counts, item, showLines, showWords, showBytes);
                        total.Lines += counts.Lines;
                        total.Words += counts.Words;
                        total.Bytes += counts.Bytes;
                    }
                }
                catch (Exception ex)
                {
                    VfsCommand.Error(context, $"wc: {item}: {ex.Message}");
                    result = 1;
                }
            }

            if (paths.Count > 1)
                Print(context, total, "total", showLines, showWords, showBytes);

            return result;
        }

        private static Counts Count(Stream stream)
        {
            using MemoryStream buffer = new MemoryStream();
            stream.CopyTo(buffer);
            byte[] data = buffer.ToArray();
            string content = Encoding.UTF8.GetString(data);
            Counts counts = new Counts { Bytes = data.Length };

            bool inWord = false;
            foreach (char c in content)
            {
                if (c == '\n') counts.Lines++;
                if (char.IsWhiteSpace(c)) inWord = false;
                else if (!inWord) { counts.Words++; inWord = true; }
            }

            return counts;
        }

        private static void Print(CommandContext context, Counts counts, string? name, bool lines, bool words, bool bytes)
        {
            string output = "";
            if (lines) output += $"{counts.Lines,8}";
            if (words) output += $"{counts.Words,8}";
            if (bytes) output += $"{counts.Bytes,8}";
            if (name != null) output += " " + name;
            VfsCommand.Write(context, output + "\n");
        }
    }
}