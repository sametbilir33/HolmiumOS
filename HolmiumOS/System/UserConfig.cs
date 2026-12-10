using System;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Input.Layouts;
using HolmiumOS.GUI;

namespace HolmiumOS.System
{
    public static class UserConfig
    {
        private static string ConfigDir =>
            UserManager.IsLoggedIn
                ? UserManager.HomeDirectory.TrimEnd('/') + "/.config"
                : UserManager.StorageRoot.TrimEnd('/') + "/etc";

        private static string WallpaperConfigPath => ConfigDir + "/wallpaper";
        private static string KeyboardConfigPath => ConfigDir + "/keyboard-layout";
        private static string SystemKeyboardConfigPath => UserManager.StorageRoot.TrimEnd('/') + "/etc/keyboard-layout";

        public static string CurrentKeyboardLayout { get; private set; } = "tr";

        public static void SaveWallpaper(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                Directory.CreateDirectory(ConfigDir);
                File.WriteAllText(WallpaperConfigPath, "image:" + path.Trim());
            }
            catch
            {
            }
        }

        public static void SaveBackgroundColor(Color color)
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                File.WriteAllText(WallpaperConfigPath, $"color:{color.A},{color.R},{color.G},{color.B}");
            }
            catch
            {
            }
        }

        public static bool ApplyKeyboardLayout(string layout, bool save = true)
        {
            if (string.IsNullOrWhiteSpace(layout))
                return false;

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
                    return false;
            }

            CurrentKeyboardLayout = normalized;

            if (save)
            {
                try
                {
                    Directory.CreateDirectory(ConfigDir);
                    File.WriteAllText(KeyboardConfigPath, normalized);
                }
                catch
                {
                }

                try
                {
                    string etcDir = UserManager.StorageRoot.TrimEnd('/') + "/etc";
                    Directory.CreateDirectory(etcDir);
                    File.WriteAllText(SystemKeyboardConfigPath, normalized);
                }
                catch
                {
                }
            }

            return true;
        }

        public static void ApplyForCurrentUser()
        {
            if (!UserManager.IsLoggedIn)
                return;

            try
            {
                if (File.Exists(WallpaperConfigPath))
                {
                    string raw = File.ReadAllText(WallpaperConfigPath).Trim();
                    if (raw.StartsWith("image:", StringComparison.OrdinalIgnoreCase))
                    {
                        string path = raw.Substring(6).Trim();
                        if (!string.IsNullOrEmpty(path) && File.Exists(path))
                            Init.SetWallpaper(path);
                    }
                    else if (raw.StartsWith("color:", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = raw.Substring(6).Split(',');
                        if (parts.Length == 4 &&
                            int.TryParse(parts[0], out int a) &&
                            int.TryParse(parts[1], out int r) &&
                            int.TryParse(parts[2], out int g) &&
                            int.TryParse(parts[3], out int b))
                        {
                            Init.SetDesktopBackground(Color.FromArgb(a, r, g, b));
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                string? layout = null;
                if (File.Exists(KeyboardConfigPath))
                    layout = File.ReadAllText(KeyboardConfigPath).Trim();
                else if (File.Exists(SystemKeyboardConfigPath))
                    layout = File.ReadAllText(SystemKeyboardConfigPath).Trim();

                if (!string.IsNullOrWhiteSpace(layout))
                    ApplyKeyboardLayout(layout, save: false);
            }
            catch
            {
            }
        }
    }
}
