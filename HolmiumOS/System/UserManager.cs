using System;
using System.Collections.Generic;
using System.IO;
using HolmiumOS.Crypto;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public static class UserManager
    {
        private const string LogSource = "UserManager";
        private static readonly object StateLock = new object();

        public static string StorageRoot { get; set; } = "/mnt";
        private static string PasswdFile => StorageRoot.TrimEnd('/') + "/etc/passwd";
        private static string ShadowFile => StorageRoot.TrimEnd('/') + "/etc/shadow";

        public static string CurrentUser { get; private set; } = string.Empty;
        public static bool IsRoot => CurrentUser.Equals("root", StringComparison.OrdinalIgnoreCase);
        public static bool IsLoggedIn => !string.IsNullOrWhiteSpace(CurrentUser);
        public static bool IsLocked { get; private set; }
        public static string HomeDirectory => IsRoot
            ? StorageRoot.TrimEnd('/') + "/root"
            : StorageRoot.TrimEnd('/') + "/home/" + CurrentUser;

        public static void Logout()
        {
            lock (StateLock)
            {
                CurrentUser = string.Empty;
                IsLocked = false;
            }
            Polkit.ClearAuthorizations();
        }

        public static void LockSession()
        {
            lock (StateLock)
            {
                if (IsLoggedIn)
                    IsLocked = true;
            }
        }

        public static bool UnlockSession()
        {
            lock (StateLock)
            {
                if (!IsLocked || !IsLoggedIn)
                    return false;

                IsLocked = false;
                return true;
            }
        }

        public static bool Login(string? username, string? password)
        {
            if (string.IsNullOrWhiteSpace(username) || password == null)
            {
                LogManager.Warning(LogSource, "Login gecersiz kimlik bilgisi aldi.");
                return false;
            }

            lock (StateLock)
            {
                if (IsLocked)
                {
                    LogManager.Warning(LogSource, "Oturum kilitliyken giris denendi.");
                    return false;
                }
            }

            string normalized = username.Trim().ToLowerInvariant();
            if (!UserExists(normalized) || !VerifyPassword(normalized, password))
            {
                LogManager.Warning(LogSource, $"Basarisiz giris denemesi: '{normalized}'");
                return false;
            }

            Polkit.ClearAuthorizations();

            lock (StateLock)
            {
                CurrentUser = normalized;
                IsLocked = false;
            }

            return true;
        }

        public static bool VerifyPassword(string? username, string? password)
        {
            if (string.IsNullOrWhiteSpace(username) || password == null)
                return false;

            Dictionary<string, string> passwords = LoadPasswords();
            return passwords.TryGetValue(username.Trim().ToLowerInvariant(), out string? storedPassword) &&
                   storedPassword != null &&
                   PasswordHasher.Verify(password, storedPassword);
        }

        public static bool SwitchUser(string? username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return false;

            lock (StateLock)
            {
                if (IsLocked)
                    return false;
            }

            string normalized = username.Trim().ToLowerInvariant();
            if (!UserExists(normalized) ||
                (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers)))
            {
                LogManager.Warning(LogSource, $"Kullanici degistirme reddedildi: '{normalized}'");
                return false;
            }

            bool changed;
            lock (StateLock)
            {
                changed = !CurrentUser.Equals(normalized, StringComparison.OrdinalIgnoreCase);
                CurrentUser = normalized;
            }

            if (changed)
                Polkit.ClearAuthorizations();

            return true;
        }

        public static bool UserExists(string? username)
        {
            if (string.IsNullOrWhiteSpace(username) || !File.Exists(PasswdFile))
                return false;

            string normalized = username.Trim().ToLowerInvariant();
            try
            {
                foreach (string line in File.ReadAllLines(PasswdFile))
                {
                    if (line.Trim().Equals(normalized, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"UserExists okuma hatasi: {ex.Message}");
            }

            return false;
        }

        public static bool CreateUser(string? username, string? password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                LogManager.Warning(LogSource, "CreateUser bos kullanici adi veya sifre aldi.");
                return false;
            }

            string normalized = username.Trim().ToLowerInvariant();
            if (!IsValidUsername(normalized, out string validationError) || UserExists(normalized))
            {
                LogManager.Warning(LogSource, $"CreateUser gecersiz/mevcut kullanici ('{normalized}'): {validationError}");
                return false;
            }

            bool rootExists = UserExists("root");
            if (rootExists && !IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
            {
                LogManager.Warning(LogSource, $"CreateUser yetkisiz deneme: '{normalized}'");
                return false;
            }

            if (!rootExists && normalized != "root")
            {
                LogManager.Warning(LogSource, "Ilk kullanici root olmalidir.");
                return false;
            }

            try
            {
                string etc = StorageRoot.TrimEnd('/') + "/etc";
                string home = normalized == "root"
                    ? StorageRoot.TrimEnd('/') + "/root"
                    : StorageRoot.TrimEnd('/') + "/home/" + normalized;

                Directory.CreateDirectory(etc);
                Directory.CreateDirectory(home);

                string hash = PasswordHasher.CreateHash(password);
                File.AppendAllText(PasswdFile, normalized + Environment.NewLine);
                File.AppendAllText(ShadowFile, normalized + ":" + hash + Environment.NewLine);
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"CreateUser hatasi ('{normalized}'): {ex.Message}");
                return false;
            }
        }

        public static bool CreateRoot(string password) => CreateUser("root", password);

        public static bool DeleteUser(string? username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return false;

            string normalized = username.Trim().ToLowerInvariant();
            if (normalized == "root" || !UserExists(normalized))
                return false;

            if (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
            {
                LogManager.Warning(LogSource, $"DeleteUser yetkisiz deneme: '{normalized}'");
                return false;
            }

            try
            {
                if (File.Exists(PasswdFile))
                {
                    List<string> passwd = new List<string>();
                    foreach (string line in File.ReadAllLines(PasswdFile))
                    {
                        if (!line.Trim().Equals(normalized, StringComparison.OrdinalIgnoreCase))
                            passwd.Add(line);
                    }
                    File.WriteAllLines(PasswdFile, passwd);
                }

                if (File.Exists(ShadowFile))
                {
                    List<string> shadow = new List<string>();
                    foreach (string line in File.ReadAllLines(ShadowFile))
                    {
                        if (!line.StartsWith(normalized + ":", StringComparison.OrdinalIgnoreCase))
                            shadow.Add(line);
                    }
                    File.WriteAllLines(ShadowFile, shadow);
                }

                string home = StorageRoot.TrimEnd('/') + "/home/" + normalized;
                if (Directory.Exists(home))
                    Directory.Delete(home, true);

                if (CurrentUser.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                    Logout();

                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"DeleteUser hatasi ('{normalized}'): {ex.Message}");
                return false;
            }
        }

        public static bool RenameUser(string? oldUsername, string? newUsername)
        {
            if (string.IsNullOrWhiteSpace(oldUsername) || string.IsNullOrWhiteSpace(newUsername))
                return false;

            string oldNorm = oldUsername.Trim().ToLowerInvariant();
            string newNorm = newUsername.Trim().ToLowerInvariant();

            if (oldNorm == "root" || newNorm == "root")
                return false;
            if (oldNorm.Equals(newNorm, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!UserExists(oldNorm) || UserExists(newNorm))
                return false;
            if (!IsValidUsername(newNorm, out _))
                return false;
            if (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
            {
                LogManager.Warning(LogSource, $"RenameUser yetkisiz deneme: '{oldNorm}' -> '{newNorm}'");
                return false;
            }

            try
            {
                if (File.Exists(PasswdFile))
                {
                    List<string> passwd = new List<string>();
                    foreach (string line in File.ReadAllLines(PasswdFile))
                    {
                        if (line.Trim().Equals(oldNorm, StringComparison.OrdinalIgnoreCase))
                            passwd.Add(newNorm);
                        else if (!string.IsNullOrWhiteSpace(line))
                            passwd.Add(line);
                    }
                    File.WriteAllLines(PasswdFile, passwd);
                }

                if (File.Exists(ShadowFile))
                {
                    List<string> shadow = new List<string>();
                    foreach (string line in File.ReadAllLines(ShadowFile))
                    {
                        int separator = line.IndexOf(':');
                        if (separator > 0 && line.Substring(0, separator).Equals(oldNorm, StringComparison.OrdinalIgnoreCase))
                            shadow.Add(newNorm + line.Substring(separator));
                        else if (!string.IsNullOrWhiteSpace(line))
                            shadow.Add(line);
                    }
                    File.WriteAllLines(ShadowFile, shadow);
                }

                string oldHome = StorageRoot.TrimEnd('/') + "/home/" + oldNorm;
                string newHome = StorageRoot.TrimEnd('/') + "/home/" + newNorm;
                if (Directory.Exists(oldHome) && !Directory.Exists(newHome))
                {
                    try
                    {
                        Directory.Move(oldHome, newHome);
                    }
                    catch (Exception moveEx)
                    {
                        LogManager.Warning(LogSource, $"Directory.Move basarisiz, kopyalama deneniyor: {moveEx.Message}");
                        CopyDirectoryRecursive(oldHome, newHome);
                        Directory.Delete(oldHome, true);
                    }
                }
                else if (!Directory.Exists(newHome))
                {
                    Directory.CreateDirectory(newHome);
                }

                lock (StateLock)
                {
                    if (CurrentUser.Equals(oldNorm, StringComparison.OrdinalIgnoreCase))
                        CurrentUser = newNorm;
                }

                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"RenameUser hatasi ('{oldNorm}' -> '{newNorm}'): {ex.Message}");
                return false;
            }
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(sourceDir))
                CopyDirectoryRecursive(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }

        public static bool ChangePassword(string? username, string? newPassword)
        {
            if (string.IsNullOrWhiteSpace(username) || !File.Exists(ShadowFile) || string.IsNullOrEmpty(newPassword))
                return false;

            string normalized = username.Trim().ToLowerInvariant();
            bool changingAnotherUser = !IsRoot &&
                !CurrentUser.Equals(normalized, StringComparison.OrdinalIgnoreCase);
            if (changingAnotherUser && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
            {
                LogManager.Warning(LogSource, $"ChangePassword yetkisiz deneme: '{normalized}'");
                return false;
            }

            try
            {
                bool found = false;
                List<string> lines = new List<string>();
                foreach (string line in File.ReadAllLines(ShadowFile))
                {
                    int separator = line.IndexOf(':');
                    if (separator < 1)
                        continue;

                    string storedUsername = line.Substring(0, separator);
                    if (storedUsername.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        lines.Add(normalized + ":" + PasswordHasher.CreateHash(newPassword));
                        found = true;
                    }
                    else
                    {
                        lines.Add(line);
                    }
                }

                if (!found)
                    return false;

                File.WriteAllLines(ShadowFile, lines);
                return true;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"ChangePassword hatasi ('{normalized}'): {ex.Message}");
                return false;
            }
        }

        public static IEnumerable<string> GetUsers()
        {
            if (!File.Exists(PasswdFile))
                return Array.Empty<string>();

            try
            {
                string[] lines = File.ReadAllLines(PasswdFile);
                List<string> users = new List<string>();
                foreach (string line in lines)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        users.Add(line.Trim());
                }
                return users;
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"GetUsers hatasi: {ex.Message}");
                return Array.Empty<string>();
            }
        }

        public static bool IsValidUsername(string username, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(username)) { error = "Kullanici adi bos olamaz."; return false; }
            username = username.Trim().ToLowerInvariant();
            if (username.Length < 3) { error = "Kullanici adi en az 3 karakter olmalidir."; return false; }
            if (username.Length > 32) { error = "Kullanici adi en fazla 32 karakter olabilir."; return false; }
            if (username == "." || username == "..") { error = "Gecersiz kullanici adi."; return false; }
            foreach (char c in username)
            {
                bool valid = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!valid) { error = "Kullanici adi sadece a-z, 0-9, '_' ve '-' karakterlerini icerebilir."; return false; }
            }
            return true;
        }

        private static Dictionary<string, string> LoadPasswords()
        {
            Dictionary<string, string> users = new Dictionary<string, string>();
            if (!File.Exists(ShadowFile))
                return users;

            try
            {
                foreach (string line in File.ReadAllLines(ShadowFile))
                {
                    int separator = line.IndexOf(':');
                    if (separator < 1 || separator == line.Length - 1)
                        continue;

                    string username = line.Substring(0, separator).ToLowerInvariant();
                    string hash = line.Substring(separator + 1);
                    users[username] = hash;
                }
            }
            catch (Exception ex)
            {
                LogManager.Error(LogSource, $"LoadPasswords hatasi: {ex.Message}");
            }

            return users;
        }
    }
}