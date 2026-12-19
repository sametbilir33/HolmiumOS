using System.Text;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Uniq : ICommand
    {
        public string Name => "uniq";
        public string Description => "Ardışık tekrarlanan satırları ayıklar.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1)
            {
                context.WriteError("Usage: uniq [file]\n");
                return 1;
            }

            Stream input = context.StandardInput;
            bool closeInput = false;

            try
            {
                if (args.Length == 1 && args[0] != "-")
                {
                    input = HolmiumOS.System.FileSystemManager.OpenStream(args[0], FileMode.Open, FileAccess.Read, context.WorkingDirectory);
                    closeInput = true;
                }

                using (StreamReader reader = new StreamReader(input, Encoding.UTF8, true, 1024, true))
                {
                    string? previous = null;
                    string? current;

                    while ((current = reader.ReadLine()) != null)
                    {
                        context.ThrowIfCancellationRequested();

                        if (current != previous)
                        {
                            context.Write(current + "\n");
                            previous = current;
                        }
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("uniq: " + ex.Message + "\n");
                return 1;
            }
            finally
            {
                if (closeInput)
                    input.Dispose();
            }
        }
    }
}