
namespace HolmiumOS.System
{
    public static class HostnameManager
    {
        private const string HostnameFile = "/mnt/etc/hostname";
        public static string Hostname { get; private set; } = "holmium";

        public static void Initialize()
        {
            if (!File.Exists(HostnameFile))
            {
                File.WriteAllText(HostnameFile, Hostname);
                return;
            }

            string hostname = File.ReadAllText(HostnameFile).Trim().ToLowerInvariant();
            if (IsValid(hostname))
                Hostname = hostname;
        }

        public static bool IsValid(string hostname)
        {
            if (string.IsNullOrWhiteSpace(hostname) || hostname.Length > 63 || hostname[0] == '-' || hostname[hostname.Length - 1] == '-')
                return false;

            foreach (char c in hostname)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                    return false;

            return true;
        }
    }
}