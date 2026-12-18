using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Cat : ICommand
    {
        public string Name => "cat";
        public string Description => "Dosya içeriğini veya standart girdiyi gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) return Copy(context.StandardInput, context.StandardOutput, context);
            foreach (string arg in args)
            {
                if (arg == "-") { if (Copy(context.StandardInput, context.StandardOutput, context) != 0) return 1; continue; }
                try
                {
                    using Stream input = FileSystemManager.OpenStream(arg, FileMode.Open, FileAccess.Read, context.WorkingDirectory);
                    if (Copy(input, context.StandardOutput, context) != 0) return 1;
                }
                catch (Exception ex) { VfsCommand.Error(context, "cat: " + arg + ": " + ex.Message); return 1; }
            }
            return 0;
        }

        private static int Copy(Stream input, Stream output, CommandContext context)
        {
            try
            {
                byte[] buffer = new byte[512];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0) output.Write(buffer, 0, read);
                output.Flush();
                return 0;
            }
            catch (Exception ex) { VfsCommand.Error(context, "cat: " + ex.Message); return 1; }
        }
    }
}