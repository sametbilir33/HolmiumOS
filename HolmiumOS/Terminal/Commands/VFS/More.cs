using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class More : ICommand
    {
        public string Name => "more";
        public string Description => "Metin dosyalarını sayfa sayfa görüntüler.";

        private const int PageSize = 20;

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1)
            {
                context.WriteError("Usage: more [file]\n");
                return 1;
            }

            try
            {
                string content;

                if (args.Length == 0)
                {
                    using MemoryStream memory = new MemoryStream();
                    context.StandardInput.CopyTo(memory);
                    content = Encoding.UTF8.GetString(memory.ToArray());
                }
                else
                {
                    string path = context.ResolvePath(args[0]);

                    if (!FileSystemManager.FileExists(path))
                    {
                        context.WriteError("more: file not found: " + path + "\n");
                        return 1;
                    }

                    using Stream stream = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read);
                    using MemoryStream memory = new MemoryStream();
                    stream.CopyTo(memory);
                    content = Encoding.UTF8.GetString(memory.ToArray());
                }

                string[] lines = content.Replace("\r\n", "\n").Split('\n');
                int line = 0;

                while (line < lines.Length)
                {
                    int displayed = 0;

                    while (line < lines.Length && displayed < PageSize)
                    {
                        context.Write(lines[line++] + "\n");
                        displayed++;
                    }

                    if (line < lines.Length)
                    {
                        context.Write("--More-- (Enter: next page, q: quit)");

                        string input = context.ReadLine(false, false);

                        if (input.Equals("q", StringComparison.OrdinalIgnoreCase))
                        {
                            context.Write("\n");
                            break;
                        }

                        context.Write("\n");
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("more: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}