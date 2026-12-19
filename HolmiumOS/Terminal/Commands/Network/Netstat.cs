using Cosmos.Kernel.System.Network;
using CosmosNetworkManager = Cosmos.Kernel.System.Network.NetworkManager;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Netstat : ICommand
    {
        public string Name => "netstat";
        public string Description => "Ağ arayüzü bilgilerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            bool interfaces = args.Length == 0 || args.Contains("-i") || args.Contains("--interfaces");

            if (!interfaces)
            {
                context.WriteError("netstat: socket connection table is not exposed by the current network API.\n");
                context.WriteError("Usage: netstat [-i|--interfaces]\n");
                return 2;
            }

            context.Write("Kernel network interfaces:\n\n");
            context.Write("Name       State       IP address       MAC address\n");

            for (int i = 0; i < CosmosNetworkManager.DeviceCount; i++)
            {
                NetworkAdapter adapter = CosmosNetworkManager.GetAdapter(i);
                string name = adapter.Name ?? "unknown";
                string state = adapter.LinkUp && adapter.Ready ? "UP" : "DOWN";
                string address = adapter.IPConfig?.Address.ToString() ?? "-";
                string mac = adapter.MacAddress?.ToString() ?? "-";

                context.Write(name + "    " + state + "    " + address + "    " + mac + "\n");
            }

            return 0;
        }
    }
}