using HolmiumOS.Network;
using HolmiumOS.Storage;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Fetch : ICommand
    {
        public string Name => "fetch";
        public string Description => "Sistem bilgilerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0)
            {
                context.WriteError("Usage: fetch\n");
                return 1;
            }

            string username = UserManager.IsLoggedIn ? UserManager.CurrentUser : "none";
            string hostname = HostnameManager.GetHostname();

            #if ARCH_ARM64
                string architecture = "ARM64";
            #else
                string architecture = "x86_64";
            #endif

            string network = NetworkManager.IsConnected ? "Connected" : "Disconnected";
            string ip = NetworkManager.IsConnected ? NetworkManager.LocalIp : "N/A";
            string gateway = NetworkManager.IsConnected ? NetworkManager.GatewayIp : "N/A";
            string storage = StorageManager.IsLiveMode ? "Live Mode (RAM)" : "Installed";

            context.Write(
                "   ___     ___     " + "HolmiumOS\n" +
                "  |   |   |   |    " + "-------------------------\n" +
                "  |   |   |   |    " + "OS:            HolmiumOS\n" +
                "  |   |   |   |    " + "Architecture:  " + architecture + "\n" +
                "  |   |___|   |    " + "Hostname:      " + hostname + "\n" +
                "  |    ___    |    " + "User:          " + username + "\n" +
                "  |   |   |   |    " + "Storage:       " + storage + "\n" +
                "  |   |   |   |    " + "Network:       " + network + "\n" +
                "  |   |   |   |    " + "Local IP:      " + ip + "\n" +
                "  |   |   |   |    " + "Gateway:       " + gateway + "\n" +
                "  |___|   |___|    " + "Directory:     " + context.WorkingDirectory + "\n");

            return 0;
        }
    }
}