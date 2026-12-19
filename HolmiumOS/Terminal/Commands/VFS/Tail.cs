using System;
using System.Collections.Generic;
using System.IO;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Tail : ICommand
    {
        public string Name => "tail";
        public string Description => "Dosyanın veya standart girdinin son satırlarını gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            int count = 10;
            bool bytes = false;
            List<string> paths = new List<string>();

            for (int i = 0; i < args.Length; i++)
            {
                if ((args[i] == "-n" || args[i] == "--lines") && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], out count) || count < 0)
                    {
                        VfsCommand.Error(context, "tail: geçersiz satır sayısı.");
                        return 1;
                    }
                    bytes = false;
                }
                else if ((args[i] == "-c" || args[i] == "--bytes") && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], out count) || count < 0)
                    {
                        VfsCommand.Error(context, "tail: geçersiz byte sayısı.");
                        return 1;
                    }
                    bytes = true;
                }
                else if (args[i].StartsWith("-") && args[i] != "-")
                {
                    VfsCommand.Error(context, "tail: bilinmeyen seçenek: " + args[i]);
                    return 1;
                }
                else
                {
                    paths.Add(args[i]);
                }
            }

            if (paths.Count == 0)
                return Process(context, context.StandardInput, count, bytes);

            int result = 0;

            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];

                if (paths.Count > 1)
                {
                    if (i > 0) VfsCommand.Write(context, "\n");
                    VfsCommand.Write(context, "==> " + path + " <==\n");
                }

                if (path == "-")
                {
                    if (Process(context, context.StandardInput, count, bytes) != 0)
                        result = 1;
                    continue;
                }

                try
                {
                    using Stream input = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read, context.WorkingDirectory);
                    if (Process(context, input, count, bytes) != 0)
                        result = 1;
                }
                catch (Exception ex)
                {
                    VfsCommand.Error(context, "tail: " + path + ": " + ex.Message);
                    result = 1;
                }
            }

            return result;
        }

        private static int Process(CommandContext context, Stream input, int count, bool bytes)
        {
            try
            {
                using MemoryStream buffer = new MemoryStream();
                byte[] chunk = new byte[512];
                int read;

                while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    context.ThrowIfCancellationRequested();
                    buffer.Write(chunk, 0, read);
                }

                byte[] data = buffer.ToArray();
                int start = 0;

                if (bytes)
                {
                    start = Math.Max(0, data.Length - count);
                }
                else if (count == 0)
                {
                    start = data.Length;
                }
                else
                {
                    int lines = 0;
                    int index = data.Length - 1;

                    if (index >= 0 && data[index] == '\n')
                        index--;

                    for (; index >= 0; index--)
                    {
                        if (data[index] == '\n')
                        {
                            lines++;
                            if (lines == count)
                            {
                                start = index + 1;
                                break;
                            }
                        }
                    }
                }

                context.StandardOutput.Write(data, start, data.Length - start);
                context.StandardOutput.Flush();
                return 0;
            }
            catch (Exception ex)
            {
                VfsCommand.Error(context, "tail: " + ex.Message);
                return 1;
            }
        }
    }
}