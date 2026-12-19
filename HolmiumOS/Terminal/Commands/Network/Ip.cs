using Cosmos.Kernel.System.Network;
using CosmosNetworkManager = Cosmos.Kernel.System.Network.NetworkManager;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Ip : ICommand
    {
        public string Name => "ip";
        public string Description => "Ağ arayüzü ve IP yapılandırmasını gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0 || args[0] == "addr" || args[0] == "a" || args[0] == "address")
            {
                if (CosmosNetworkManager.DeviceCount == 0)
                {
                    context.Write("No network interfaces found.\n");
                    return 1;
                }

                for (int i = 0; i < CosmosNetworkManager.DeviceCount; i++)
                {
                    NetworkAdapter adapter = CosmosNetworkManager.GetAdapter(i);
                    IPConfig? config = adapter.IPConfig;

                    context.Write((i + 1) + ": " + (adapter.Name ?? "unknown") + (adapter.LinkUp ? " UP" : " DOWN") + "\n");
                    context.Write("    link/ether " + adapter.MacAddress + "\n");
                    context.Write("    inet " + (config?.Address.ToString() ?? "unconfigured") + "\n");

                    if (config != null)
                    {
                        context.Write("    netmask " + config.SubnetMask + "\n");
                        context.Write("    gateway " + config.DefaultGateway + "\n");
                    }

                    if (adapter.LinkLocalAddress != null)
                        context.Write("    inet6 " + adapter.LinkLocalAddress + "\n");
                }

                return 0;
            }

            if (args[0] == "route" || args[0] == "r")
            {
                IPConfig? config = CosmosNetworkManager.Primary.IPConfig;
                if (config == null)
                {
                    context.Write("No configured routes.\n");
                    return 1;
                }

                context.Write("default via " + config.DefaultGateway + "\n");
                context.Write("local " + config.Address + " mask " + config.SubnetMask + "\n");
                return 0;
            }

            if (args[0] == "link")
            {
                for (int i = 0; i < CosmosNetworkManager.DeviceCount; i++)
                {
                    NetworkAdapter adapter = CosmosNetworkManager.GetAdapter(i);
                    context.Write((i + 1) + ": " + adapter.Name + ": " + (adapter.LinkUp ? "UP" : "DOWN") + " state " + (adapter.Ready ? "READY" : "NOT READY") + "\n");
                }

                return 0;
            }

            context.WriteError("Usage: ip [addr|route|link]\n");
            return 2;
        }
    }
}