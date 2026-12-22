using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Input.Layouts;
using HolmiumOS.GUI;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public static class UserConfig
    {
        private const string LogSource = "UserConfig";

        private static string ConfigDir =>
            UserManager.IsLoggedIn
                ? UserManager.HomeDirectory.TrimEnd('/') + "/.config"
                : UserManager.StorageRoot.TrimEnd('/') + "/etc";

        private static string WallpaperConfigPath => ConfigDir + "/wallpaper";
        private static string KeyboardConfigPath => ConfigDir + "/keyboard-layout";
        private static string DesktopLayoutConfigPath => ConfigDir + "/desktoplayout";
        private static string SystemKeyboardConfigPath => UserManager.StorageRoot.TrimEnd('/') + "/etc/keyboard-layout";

        public static string CurrentKeyboardLayout { get; private set; } = "tr";

        public static bool SaveWallpaper(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                LogManager.Warning(LogSource, "SaveWallpaper bos yol aldi.");
                return false;
            }

            if (!UserManager.IsLoggedIn)
            {
                LogManager.Warning(LogSource, "Oturum acilmadan duvar kagidi kaydedilemez.");
                return false;
            }

            string configDir = ConfigDir;
            if (!FileSystemManager.DirectoryExists(configDir) && !FileSystemManager.CreateDirectory(configDir))
                return false;

            return FileSystemManager.WriteFile(WallpaperConfigPath, "image:" + path.Trim());
        }

        public static bool SaveBackgroundColor(Color color)
        {
            if (!UserManager.IsLoggedIn)
            {
                LogManager.Warning(LogSource, "Oturum acilmadan arkaplan rengi kaydedilemez.");
                return false;
            }

            string configDir = ConfigDir;
            if (!FileSystemManager.DirectoryExists(configDir) && !FileSystemManager.CreateDirectory(configDir))
                return false;

            return FileSystemManager.WriteFile(
                WallpaperConfigPath,
                $"color:{color.A},{color.R},{color.G},{color.B}");
        }

        public static bool ApplyKeyboardLayout(string layout, bool save = true)
        {
            if (string.IsNullOrWhiteSpace(layout))
            {
                LogManager.Warning(LogSource, "ApplyKeyboardLayout bos duzen aldi.");
                return false;
            }

            string normalized = layout.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "us":
                    KeyboardManager.SetLayout(new USStandardLayout());
                    break;
                case "fr":
                    KeyboardManager.SetLayout(new FRStandardLayout());
                    break;
                case "de":
                    KeyboardManager.SetLayout(new DEStandardLayout());
                    break;
                case "es":
                    KeyboardManager.SetLayout(new ESStandardLayout());
                    break;
                case "gb":
                    KeyboardManager.SetLayout(new GBStandardLayout());
                    break;
                case "dvorak":
                    KeyboardManager.SetLayout(new USDvorakLayout());
                    break;
                case "tr":
                    KeyboardManager.SetLayout(new TRStandardLayout());
                    break;
                default:
                    LogManager.Warning(LogSource, $"Desteklenmeyen klavye duzeni: '{layout}'");
                    return false;
            }

            CurrentKeyboardLayout = normalized;

            if (save)
            {
                string configDir = ConfigDir;
                if (!FileSystemManager.DirectoryExists(configDir) && !FileSystemManager.CreateDirectory(configDir))
                    LogManager.Warning(LogSource, $"Kullanici config dizini olusturulamadi: {configDir}");
                else if (!FileSystemManager.WriteFile(KeyboardConfigPath, normalized))
                    LogManager.Warning(LogSource, $"Klavye duzeni kaydedilemedi: {KeyboardConfigPath}");

                string etcDir = UserManager.StorageRoot.TrimEnd('/') + "/etc";
                if (!FileSystemManager.DirectoryExists(etcDir) && !FileSystemManager.CreateDirectory(etcDir))
                    LogManager.Warning(LogSource, $"Sistem etc dizini olusturulamadi: {etcDir}");
                else if (!FileSystemManager.WriteFile(SystemKeyboardConfigPath, normalized))
                    LogManager.Warning(LogSource, $"Sistem klavye duzeni kaydedilemedi: {SystemKeyboardConfigPath}");
            }

            return true;
        }

        public static void ApplyForCurrentUser()
        {
            if (!UserManager.IsLoggedIn)
                return;

            try
            {
                if (FileSystemManager.FileExists(WallpaperConfigPath))
                {
                    string raw = FileSystemManager.ReadFile(WallpaperConfigPath).Trim();
                    if (raw.StartsWith("image:", StringComparison.OrdinalIgnoreCase))
                    {
                        string path = raw.Substring(6).Trim();
                        if (!string.IsNullOrEmpty(path) && FileSystemManager.FileExists(path))
                            Init.SetWallpaper(path);
                    }
                    else if (raw.StartsWith("color:", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = raw.Substring(6).Split(',');
                        if (parts.Length == 4 &&
                            byte.TryParse(parts[0], out byte a) &&
                            byte.TryParse(parts[1], out byte r) &&
                            byte.TryParse(parts[2], out byte g) &&
                            byte.TryParse(parts[3], out byte b))
                        {
                            Init.SetDesktopBackground(Color.FromArgb(a, r, g, b));
                        }
                        else
                        {
                            LogManager.Warning(LogSource, $"Gecersiz arkaplan rengi formati: '{raw}'");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"Duvar kagidi uygulanamadi: {ex.Message}");
            }

            try
            {
                string? layout = null;
                if (FileSystemManager.FileExists(KeyboardConfigPath))
                    layout = FileSystemManager.ReadFile(KeyboardConfigPath).Trim();
                else if (FileSystemManager.FileExists(SystemKeyboardConfigPath))
                    layout = FileSystemManager.ReadFile(SystemKeyboardConfigPath).Trim();

                if (!string.IsNullOrWhiteSpace(layout))
                    ApplyKeyboardLayout(layout, save: false);
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"Klavye duzeni uygulanamadi: {ex.Message}");
            }
        }

        public static Dictionary<string, Point> LoadDesktopIconPositions(out string? error)
        {
            var positions = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);
            error = null;

            try
            {
                if (!FileSystemManager.FileExists(DesktopLayoutConfigPath))
                    return positions;

                string[] lines = FileSystemManager.ReadFile(DesktopLayoutConfigPath).Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    int firstSeparator = line.IndexOf('|');
                    int secondSeparator = firstSeparator < 0 ? -1 : line.IndexOf('|', firstSeparator + 1);
                    if (firstSeparator <= 0 || secondSeparator <= firstSeparator + 1)
                        continue;

                    if (!int.TryParse(line.Substring(0, firstSeparator), out int x) ||
                        !int.TryParse(line.Substring(firstSeparator + 1, secondSeparator - firstSeparator - 1), out int y))
                        continue;

                    string path = line.Substring(secondSeparator + 1);
                    if (!string.IsNullOrWhiteSpace(path))
                        positions[FileSystemManager.ResolvePath(path)] = new Point(x, y);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                LogManager.Error(LogSource, $"Masaustu simge konumlari okunamadi: {ex.Message}");
            }

            return positions;
        }

        public static bool SaveDesktopIconPositions(IEnumerable<(int X, int Y, string Path)> iconPositions, out string? error)
        {
            error = null;
            if (!UserManager.IsLoggedIn)
            {
                error = "Oturum acilmamis.";
                LogManager.Warning(LogSource, "Oturum acilmadan masaustu simge konumlari kaydedilemez.");
                return false;
            }

            var lines = new List<string>();
            foreach (var item in iconPositions)
                lines.Add(item.X + "|" + item.Y + "|" + item.Path);

            try
            {
                string configDir = ConfigDir;
                if (!FileSystemManager.DirectoryExists(configDir) && !FileSystemManager.CreateDirectory(configDir))
                {
                    error = "Config dizini olusturulamadi.";
                    return false;
                }

                if (!FileSystemManager.WriteFile(DesktopLayoutConfigPath, string.Join(Environment.NewLine, lines)))
                {
                    error = "Masaustu duzeni dosyaya yazilamadi.";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                LogManager.Error(LogSource, $"Masaustu simge konumlari kaydedilemedi: {ex.Message}");
                return false;
            }
        }
    }
}