using System;
using System.IO;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public static class HostnameManager
    {
        private const string LogSource = "HostnameManager";
        private const string HostnameFile = "/mnt/etc/hostname";
        private const string HostnameDir = "/mnt/etc";

        private static readonly object StateLock = new object();
        private static string _hostname = "holmium";
        private static bool _initialized;

        public static string Hostname
        {
            get
            {
                lock (StateLock)
                    return _hostname;
            }
        }

        public static void Initialize()
        {
            lock (StateLock)
            {
                try
                {
                    if (!Directory.Exists(HostnameDir))
                        Directory.CreateDirectory(HostnameDir);

                    if (!File.Exists(HostnameFile))
                    {
                        File.WriteAllText(HostnameFile, _hostname);
                        _initialized = true;
                        return;
                    }

                    string content = File.ReadAllText(HostnameFile).Trim().ToLowerInvariant();
                    if (IsValid(content))
                        _hostname = content;
                    else
                        LogManager.Warning(LogSource, $"Gecersiz hostname dosyasi icerigi, varsayilan korunuyor: '{content}'");

                    _initialized = true;
                }
                catch (Exception ex)
                {
                    LogManager.Error(LogSource, $"Initialize hatasi: {ex.Message}");
                }
            }
        }

        public static string GetHostname()
        {
            lock (StateLock)
            {
                if (!_initialized)
                    InitializeUnlocked();

                return _hostname;
            }
        }

        public static bool SetHostname(string hostname)
        {
            if (string.IsNullOrWhiteSpace(hostname))
            {
                LogManager.Warning(LogSource, "SetHostname bos veya null deger aldi.");
                return false;
            }

            string normalized = hostname.Trim().ToLowerInvariant();
            if (!IsValid(normalized))
            {
                LogManager.Warning(LogSource, $"Gecersiz hostname reddedildi: '{hostname}'");
                return false;
            }

            lock (StateLock)
            {
                try
                {
                    if (!Directory.Exists(HostnameDir))
                        Directory.CreateDirectory(HostnameDir);

                    File.WriteAllText(HostnameFile, normalized);
                    _hostname = normalized;
                    _initialized = true;
                    return true;
                }
                catch (Exception ex)
                {
                    LogManager.Error(LogSource, $"SetHostname hatasi ('{normalized}'): {ex.Message}");
                    return false;
                }
            }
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

        private static void InitializeUnlocked()
        {
            try
            {
                if (!Directory.Exists(HostnameDir))
                    Directory.CreateDirectory(HostnameDir);

                if (!File.Exists(HostnameFile))
                {
                    File.WriteAllText(HostnameFile, _hostname);
                    _initialized = true;
                    return;
                }

                string content = File.ReadAllText(HostnameFile).Trim().ToLowerInvariant();
                if (IsValid(content))
                    _hostname = content;
                else
                    LogManager.Warning(LogSource, $"Gecersiz hostname dosyasi icerigi: '{content}'");

                _initialized = true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"GetHostname okuma hatasi: {ex.Message}");
            }
        }
    }
}