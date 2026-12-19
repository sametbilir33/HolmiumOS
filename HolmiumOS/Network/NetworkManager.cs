using HolmiumOS.Messaging.Logging;
using CosmosNetworkManager = Cosmos.Kernel.System.Network.NetworkManager;
using Cosmos.Kernel.System.Network;

namespace HolmiumOS.Network;

public static class NetworkManager
{
    public static DnsClient DNSClient { get; private set; } = null!;
    public static string DnsServerIp { get; private set; } = "1.1.1.1";

    public static bool IsConnected =>
        CosmosNetworkManager.DeviceCount > 0 &&
        CosmosNetworkManager.Ready &&
        CosmosNetworkManager.Primary.IPConfig != null;

    public static string LocalIp =>
        CosmosNetworkManager.Primary.IPConfig?.Address.ToString() ?? "Yok";

    public static string GatewayIp =>
        CosmosNetworkManager.Primary.IPConfig?.DefaultGateway?.ToString() ?? "Yok";

    public static bool SetDns(string dnsIp)
    {
        if (string.IsNullOrWhiteSpace(dnsIp))
            return false;

        try
        {
            Address? parsed = Address.Parse(dnsIp.Trim());
            if (parsed is null) return false;

            try { DNSClient?.Close(); } catch { }
            DnsConfig.Add(parsed);
            DNSClient = new DnsClient();
            DNSClient.Connect(parsed);
            DnsServerIp = parsed.ToString()!;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static int PingHost(string hostOrIp, int timeout = 5000)
    {
        Address? address = Resolve(hostOrIp);
        if (address is null) return -1;
        return Ping(address, timeout);
    }

    public static int Ping(Address address, int timeout = 5000)
    {
        IcmpClient? icmp = null;

        try
        {
            icmp = new IcmpClient();
            icmp.Connect(address);
            icmp.SendEcho();

            EndPoint source = new EndPoint(Address4.Zero, 0);
            return icmp.Receive(ref source, timeout);
        }
        catch (Exception ex)
        {
            LogManager.Error("NetworkManager", $"ICMP error: {ex.Message}");
            return -1;
        }
        finally
        {
            try { icmp?.Close(); } catch { }
        }
    }

    public static void Init()
    {
        try
        {
            try
            {
                DNSClient?.Close();
            }
            catch
            {
            }

            DNSClient = null!;

            if (CosmosNetworkManager.DeviceCount == 0 || !CosmosNetworkManager.Ready)
            {
                throw new InvalidOperationException("No ready network adapter found.");
            }

            NetworkStack.RemoveAllConfigIP();

            DhcpClient dhcpClient = new();

            int result = dhcpClient.SendDiscoverPacket();

            if (result == -1)
            {
                throw new InvalidOperationException("DHCP request timed out.");
            }

            IPConfig? config = CosmosNetworkManager.Primary.IPConfig;

            if (config is null)
            {
                throw new InvalidOperationException("DHCP did not configure the primary adapter.");
            }

            Address4 dnsServer = new(1, 1, 1, 1);

            DnsConfig.Add(dnsServer);

            DNSClient = new DnsClient();
            DNSClient.Connect(dnsServer);

        }
        catch (Exception ex)
        {
            LogManager.Error("NetworkManager", "[Network] Initialization failed.");
            LogManager.Error("NetworkManager", ex.Message);
        }
    }

    public static List<Address>? ResolveAll(string host, ushort recordType = 1, int timeout = 5000)
    {
        if (string.IsNullOrWhiteSpace(host) || DNSClient is null) return null;
        try { DNSClient.SendQuery(host, recordType); return DNSClient.ReceiveAll(timeout); }
        catch { return null; }
    }

    public static Address? Resolve(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        try
        {
            Address? address = Address.Parse(host);

            if (address is not null)
            {
                return address;
            }
        }
        catch
        {
            // Hostname, continue with DNS.
        }

        try
        {
            if (DNSClient is null)
            {
                return null;
            }

            DNSClient.SendQuery(host);

            return DNSClient.Receive(5000);
        }
        catch
        {
            return null;
        }
    }

    public static void Shutdown()
    {
        try
        {
            DNSClient?.Close();
        }
        catch
        {
        }

        DNSClient = null!;

        try
        {
            NetworkStack.RemoveAllConfigIP();
        }
        catch
        {
        }

        LogManager.Info("NetworkManager", "[Network] Shutdown completed.");
    }
}