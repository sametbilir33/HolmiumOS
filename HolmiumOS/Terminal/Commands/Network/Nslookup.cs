using System.Collections.Generic;
using Cosmos.Kernel.System.Network;
using Cosmos.Kernel.System.Network.Protocols.Dns;
using NetworkManager = HolmiumOS.Network.NetworkManager;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Nslookup : ICommand
    {
        public string Name => "nslookup";
        public string Description => "DNS üzerinden alan adı sorgular.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 1 && args.Length != 3)
            {
                context.WriteError("Usage: nslookup [-type A|AAAA] hostname\n");
                return 2;
            }

            ushort recordType = DnsRecordType.A;
            string host;

            if (args.Length == 3)
            {
                if (args[0] != "-type")
                {
                    context.WriteError("nslookup: unknown option: " + args[0] + "\n");
                    return 2;
                }

                if (args[1].Equals("A", global::System.StringComparison.OrdinalIgnoreCase))
                    recordType = DnsRecordType.A;
                else if (args[1].Equals("AAAA", global::System.StringComparison.OrdinalIgnoreCase))
                    recordType = DnsRecordType.AAAA;
                else
                {
                    context.WriteError("nslookup: supported record types are A and AAAA.\n");
                    return 2;
                }

                host = args[2];
            }
            else
            {
                host = args[0];
            }

            if (!NetworkManager.IsConnected)
            {
                context.WriteError("nslookup: network unavailable.\n");
                return 1;
            }

            if (NetworkManager.DNSClient == null)
            {
                context.WriteError("nslookup: DNS client is not initialized.\n");
                return 1;
            }

            context.Write("Server: " + NetworkManager.DnsServerIp + "\n");
            context.Write("Query: " + host + "\n\n");

            try
            {
                NetworkManager.DNSClient.SendQuery(host, recordType);

                List<Address>? addresses = NetworkManager.DNSClient.ReceiveAll(5000);

                if (addresses == null || addresses.Count == 0)
                {
                    context.WriteError("nslookup: no records found for " + host + "\n");
                    return 1;
                }

                context.Write("Name: " + host + "\n");

                foreach (Address address in addresses)
                    context.Write("Address: " + address + "\n");

                return 0;
            }
            catch (global::System.Exception ex)
            {
                context.WriteError("nslookup: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}