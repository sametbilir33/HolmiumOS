
namespace HolmiumOS.System
{
    public static class HostnameManager
    {
        private const string HostnameFile = "/mnt/etc/hostname";
        private static string _hostname = "holmium";

        public static string Hostname => GetHostname();

        public static void Initialize()
        {
            if (!File.Exists(HostnameFile))
                File.WriteAllText(HostnameFile, _hostname);

            GetHostname();
        }

        public static string GetHostname()
        {
            try
            {
                if (!File.Exists(HostnameFile))
                    return _hostname;

                string hostname = File.ReadAllText(HostnameFile).Trim().ToLowerInvariant();

                if (IsValid(hostname))
                    _hostname = hostname;
            }
            catch
            {
                // Dosya okunamazsa son geçerli hostname kullanılır.
            }

            return _hostname;
        }

        public static void SetHostname(string hostname)
        {
            if (hostname == null)
                throw new ArgumentNullException(nameof(hostname));

            hostname = hostname.Trim().ToLowerInvariant();

            if (!IsValid(hostname))
                throw new ArgumentException("Invalid hostname.", nameof(hostname));

            File.WriteAllText(HostnameFile, hostname);
            _hostname = hostname;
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