using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    internal static class VfsCommand
    {
        public static void Write(CommandContext context, string value)
        {
            byte[] data = Encoding.UTF8.GetBytes(value);
            context.StandardOutput.Write(data, 0, data.Length);
            context.StandardOutput.Flush();
        }

        public static void Error(CommandContext context, string value)
        {
            byte[] data = Encoding.UTF8.GetBytes(value + "\n");
            context.StandardError.Write(data, 0, data.Length);
            context.StandardError.Flush();
        }

        public static string Name(string path) => Path.GetFileName(path.TrimEnd('/'));

        public static string FormatSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
            return size.ToString("0.##") + " " + units[unit];
        }
    }
}