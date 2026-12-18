using System;
using System.IO;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Head : ICommand
    {
        public string Name => "head";
        public string Description => "Akışın ilk satırlarını veya byte'larını gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            int count = 10;
            bool bytes = false;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-c" && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], out count) || count < 0)
                        return 1;

                    bytes = true;
                }
                else if (args[i] == "-n" && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], out count) || count < 0)
                        return 1;

                    bytes = false;
                }
                else
                {
                    context.StandardError.Write(global::System.Text.Encoding.UTF8.GetBytes("Usage: head [-n lines | -c bytes]\n"));
                    return 1;
                }
            }

            if (bytes)
            {
                byte[] buffer = new byte[256];
                int remaining = count;

                while (remaining > 0)
                {
                    int read = context.StandardInput.Read(buffer, 0, Math.Min(buffer.Length, remaining));

                    if (read == 0)
                        break;

                    context.StandardOutput.Write(buffer, 0, read);
                    remaining -= read;
                }

                return 0;
            }

            using (MemoryStream lineBuffer = new MemoryStream())
            {
                int lines = 0;
                int value;

                while (lines < count && (value = context.StandardInput.ReadByte()) != -1)
                {
                    lineBuffer.WriteByte((byte)value);

                    if (value == '\n')
                    {
                        lines++;
                        byte[] line = lineBuffer.ToArray();
                        context.StandardOutput.Write(line, 0, line.Length);
                        lineBuffer.SetLength(0);
                    }
                }

                if (lineBuffer.Length > 0)
                {
                    byte[] remaining = lineBuffer.ToArray();
                    context.StandardOutput.Write(remaining, 0, remaining.Length);
                }
            }

            return 0;
        }
    }
}