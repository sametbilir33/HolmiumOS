using System;
using System.Collections.Generic;
using System.IO;
using HolmiumOS.Crypto;

namespace HolmiumOS.System
{
    public static class UserManager
    {
        public static string StorageRoot { get; set; } = "/mnt";
        private static string PasswdFile => StorageRoot.TrimEnd('/') + "/etc/passwd";
        private static string ShadowFile => StorageRoot.TrimEnd('/') + "/etc/shadow";
        public static string CurrentUser { get; private set; } = string.Empty;
        public static bool IsRoot => CurrentUser.Equals("root", StringComparison.OrdinalIgnoreCase);
        public static bool IsLoggedIn => !string.IsNullOrWhiteSpace(CurrentUser);
        public static bool IsLocked { get; private set; }
        public static string HomeDirectory => IsRoot ? StorageRoot.TrimEnd('/') + "/root" : StorageRoot.TrimEnd('/') + "/home/" + CurrentUser;

        public static void Logout()
        {
            CurrentUser = string.Empty;
            IsLocked = false;
            Polkit.ClearAuthorizations();
        }

        public static void LockSession()
        {
            if (IsLoggedIn)
                IsLocked = true;
        }

        public static bool UnlockSession()
        {
            if (!IsLocked || !IsLoggedIn)
                return false;

            IsLocked = false;
            return true;
        }

        public static bool Login(string username, string password)
        {
            if (IsLocked)
                return false;

            username = username.Trim().ToLowerInvariant();
            if (!UserExists(username) || !VerifyPassword(username, password)) return false;
            Polkit.ClearAuthorizations();
            CurrentUser = username;
            IsLocked = false;
            return true;
        }

        public static bool VerifyPassword(string username, string password)
        {
            Dictionary<string, string> passwords = LoadPasswords();
            return passwords.TryGetValue(username.ToLowerInvariant(), out string? storedPassword) &&
                   storedPassword != null &&
                   PasswordHasher.Verify(password, storedPassword);
        }

        public static bool SwitchUser(string username)
        {
            if (IsLocked)
                return false;

            username = username.Trim().ToLowerInvariant();
            if (!UserExists(username) ||
                (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers)))
                return false;

            if (!CurrentUser.Equals(username, StringComparison.OrdinalIgnoreCase))
                Polkit.ClearAuthorizations();
            CurrentUser = username;
            return true;
        }

        public static bool UserExists(string username)
        {
            if (string.IsNullOrWhiteSpace(username) || !File.Exists(PasswdFile)) return false;
            string normalized = username.Trim().ToLowerInvariant();
            foreach (string line in File.ReadAllLines(PasswdFile))
                if (line.Trim().Equals(normalized, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool CreateUser(string username, string password)
        {
            username = username.Trim().ToLowerInvariant();
            if (!IsValidUsername(username, out _) || UserExists(username) || string.IsNullOrEmpty(password)) return false;
            if (UserExists("root") && !IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
                return false;
            if (!UserExists("root") && username != "root")
                return false;

            string etc = StorageRoot.TrimEnd('/') + "/etc";
            string home = username == "root" ? StorageRoot.TrimEnd('/') + "/root" : StorageRoot.TrimEnd('/') + "/home/" + username;
            Directory.CreateDirectory(etc);
            Directory.CreateDirectory(home);
            string hash = PasswordHasher.CreateHash(password);
            File.AppendAllText(PasswdFile, username + Environment.NewLine);
            File.AppendAllText(ShadowFile, username + ":" + hash + Environment.NewLine);
            return true;
        }

        public static bool CreateRoot(string password) => CreateUser("root", password);

        public static bool DeleteUser(string username)
        {
            username = username.Trim().ToLowerInvariant();
            if (username == "root" || !UserExists(username)) return false;
            if (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
                return false;

            List<string> passwd = new List<string>();
            if (File.Exists(PasswdFile))
            {
                foreach (string line in File.ReadAllLines(PasswdFile))
                    if (!line.Trim().Equals(username, StringComparison.OrdinalIgnoreCase)) passwd.Add(line);
                File.WriteAllLines(PasswdFile, passwd);
            }

            if (File.Exists(ShadowFile))
            {
                List<string> shadow = new List<string>();
                foreach (string line in File.ReadAllLines(ShadowFile))
                    if (!line.StartsWith(username + ":", StringComparison.OrdinalIgnoreCase)) shadow.Add(line);
                File.WriteAllLines(ShadowFile, shadow);
            }

            string home = StorageRoot.TrimEnd('/') + "/home/" + username;
            if (Directory.Exists(home)) Directory.Delete(home, true);
            if (CurrentUser.Equals(username, StringComparison.OrdinalIgnoreCase)) Logout();
            return true;
        }

        public static bool RenameUser(string oldUsername, string newUsername)
        {
            oldUsername = oldUsername.Trim().ToLowerInvariant();
            newUsername = newUsername.Trim().ToLowerInvariant();

            if (oldUsername == "root" || newUsername == "root")
                return false;
            if (oldUsername.Equals(newUsername, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!UserExists(oldUsername) || UserExists(newUsername))
                return false;
            if (!IsValidUsername(newUsername, out _))
                return false;
            if (!IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
                return false;

            if (File.Exists(PasswdFile))
            {
                List<string> passwd = new List<string>();
                foreach (string line in File.ReadAllLines(PasswdFile))
                {
                    if (line.Trim().Equals(oldUsername, StringComparison.OrdinalIgnoreCase))
                        passwd.Add(newUsername);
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
                    if (separator > 0 && line.Substring(0, separator).Equals(oldUsername, StringComparison.OrdinalIgnoreCase))
                        shadow.Add(newUsername + line.Substring(separator));
                    else if (!string.IsNullOrWhiteSpace(line))
                        shadow.Add(line);
                }
                File.WriteAllLines(ShadowFile, shadow);
            }

            string oldHome = StorageRoot.TrimEnd('/') + "/home/" + oldUsername;
            string newHome = StorageRoot.TrimEnd('/') + "/home/" + newUsername;
            if (Directory.Exists(oldHome) && !Directory.Exists(newHome))
            {
                try
                {
                    Directory.Move(oldHome, newHome);
                }
                catch
                {
                    CopyDirectoryRecursive(oldHome, newHome);
                    Directory.Delete(oldHome, true);
                }
            }
            else if (!Directory.Exists(newHome))
            {
                Directory.CreateDirectory(newHome);
            }

            if (CurrentUser.Equals(oldUsername, StringComparison.OrdinalIgnoreCase))
                CurrentUser = newUsername;

            return true;
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(sourceDir))
                CopyDirectoryRecursive(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }

        public static bool ChangePassword(string username, string newPassword)
        {
            username = username.Trim().ToLowerInvariant();
            if (!File.Exists(ShadowFile) || string.IsNullOrEmpty(newPassword)) return false;
            bool changingAnotherUser = !IsRoot &&
                !CurrentUser.Equals(username, StringComparison.OrdinalIgnoreCase);
            if (changingAnotherUser && !Polkit.IsAuthorized(PolkitActions.ManageUsers))
                return false;

            bool found = false;
            List<string> lines = new List<string>();
            foreach (string line in File.ReadAllLines(ShadowFile))
            {
                int separator = line.IndexOf(':');
                if (separator < 1) continue;
                string storedUsername = line.Substring(0, separator);
                if (storedUsername.Equals(username, StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add(username + ":" + PasswordHasher.CreateHash(newPassword));
                    found = true;
                }
                else lines.Add(line);
            }
            if (!found) return false;
            File.WriteAllLines(ShadowFile, lines);
            return true;
        }

        public static IEnumerable<string> GetUsers()
        {
            if (!File.Exists(PasswdFile)) yield break;
            foreach (string line in File.ReadAllLines(PasswdFile))
                if (!string.IsNullOrWhiteSpace(line)) yield return line.Trim();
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
            if (!File.Exists(ShadowFile)) return users;
            foreach (string line in File.ReadAllLines(ShadowFile))
            {
                int separator = line.IndexOf(':');
                if (separator < 1 || separator == line.Length - 1) continue;
                string username = line.Substring(0, separator).ToLowerInvariant();
                string hash = line.Substring(separator + 1);
                users[username] = hash;
            }
            return users;
        }
    }
}
