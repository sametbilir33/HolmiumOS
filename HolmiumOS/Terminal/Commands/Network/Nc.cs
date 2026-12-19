using System.Net.Sockets;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Nc : ICommand
    {
        public string Name => "nc";
        public string Description => "TCP bağlantısını test eder.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length < 2 || !int.TryParse(args[1], out int port) || port < 1 || port > 65535)
            {
                context.WriteError("Usage: nc -z [-v] hostname port\n");
                return 2;
            }

            bool verbose = args.Contains("-v");
            bool zero = args.Contains("-z");

            if (!zero)
            {
                context.WriteError("nc: only connection testing (-z) is supported.\n");
                return 2;
            }

            context.ThrowIfCancellationRequested();

            try
            {
                using TcpClient client = new TcpClient();
                client.Connect(args[0], port);

                if (verbose)
                    context.Write(args[0] + " [" + client.Client.RemoteEndPoint + "] " + port + " open\n");

                return 0;
            }
            catch (Exception ex)
            {
                if (verbose)
                    context.WriteError("nc: connection failed: " + ex.Message + "\n");

                return 1;
            }
        }
    }
}