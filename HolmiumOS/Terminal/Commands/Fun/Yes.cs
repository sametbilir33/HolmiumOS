namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Yes : ICommand
    {
        public string Name => "yes";
        public string Description => "Verilen metni sürekli standart çıktıya yazar.";

        public int Execute(CommandContext context, string[] args)
        {
            string value = args.Length == 0 ? "y" : string.Join(" ", args);
            byte[] data = global::System.Text.Encoding.UTF8.GetBytes(value + "\n");

            try
            {
                while (true)
                {
                    context.ThrowIfCancellationRequested();
                    context.StandardOutput.Write(data, 0, data.Length);
                    context.StandardOutput.Flush();
                }
            }
            catch (OperationCanceledException)
            {
                return 130;
            }
            catch (Exception ex)
            {
                context.WriteError("yes: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}