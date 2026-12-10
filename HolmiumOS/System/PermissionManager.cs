namespace HolmiumOS.System
{
    public static class PermissionManager
    {
        public static bool IsElevated =>
            UserManager.IsLoggedIn &&
            !IsRoot &&
            (Polkit.IsElevated ||
             Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
             Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles) ||
             Polkit.IsAuthorized(PolkitActions.ManageUsers));

        public static bool IsRoot => UserManager.IsRoot;

        private static string RootPath => UserManager.StorageRoot.TrimEnd('/');

        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "/";
            path = path.Replace('\\', '/').Trim();
            while (path.Contains("//")) path = path.Replace("//", "/");
            if (path.Length > 1) path = path.TrimEnd('/');
            return path;
        }

        private static bool IsInside(string path, string directory)
        {
            path = Normalize(path);
            directory = Normalize(directory);
            return path.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSystem(string path)
        {
            return IsInside(path, RootPath + "/system") ||
                   IsInside(path, RootPath + "/bin") ||
                   IsInside(path, RootPath + "/boot") ||
                   IsInside(path, RootPath + "/dev");
        }

        private static bool IsEtc(string path) => IsInside(path, RootPath + "/etc");

        private static bool IsRootHome(string path) => IsInside(path, RootPath + "/root");

        private static bool IsTmp(string path) => IsInside(path, RootPath + "/tmp");

        private static bool IsShadow(string path) =>
            Normalize(path).Equals(RootPath + "/etc/shadow", StringComparison.OrdinalIgnoreCase);

        private static bool IsUserDatabase(string path) =>
            Normalize(path).Equals(RootPath + "/etc/passwd", StringComparison.OrdinalIgnoreCase) || IsShadow(path);

        internal static bool RequiresUserManagement(string path) => IsUserDatabase(path);

        private static bool IsOwnHome(string path)
        {
            if (!UserManager.IsLoggedIn) return false;
            return IsInside(path, UserManager.HomeDirectory);
        }

        private static bool IsOtherHome(string path)
        {
            string homeRoot = RootPath + "/home";
            if (!IsInside(path, homeRoot) || Normalize(path).Equals(homeRoot, StringComparison.OrdinalIgnoreCase))
                return false;
            return !IsOwnHome(path);
        }

        public static string GetRequiredReadAction(string path) =>
            RequiresUserManagement(path) ? PolkitActions.ManageUsers : PolkitActions.ReadProtectedFiles;

        public static string GetRequiredWriteAction(string path) =>
            RequiresUserManagement(path) ? PolkitActions.ManageUsers : PolkitActions.ModifyProtectedFiles;

        public static bool CanRead(string path)
        {
            path = Normalize(path);
            if (IsRoot) return true;
            if (IsUserDatabase(path))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);
            if (IsSystem(path) || IsRootHome(path) || IsOtherHome(path))
                return Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
                       Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);
            return true;
        }

        public static bool CanWrite(string path)
        {
            path = Normalize(path);
            if (IsRoot) return true;
            if (IsUserDatabase(path))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);
            if (IsSystem(path) || IsEtc(path) || IsRootHome(path) || IsOtherHome(path))
                return Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);
            if (IsTmp(path))
                return UserManager.IsLoggedIn && !path.Equals(RootPath + "/tmp", StringComparison.OrdinalIgnoreCase);
            return IsOwnHome(path);
        }

        public static bool CanDelete(string path) => CanWrite(path);

        public static bool CanCreate(string path)
        {
            path = Normalize(path);
            if (IsRoot) return true;
            if (IsTmp(path))
                return UserManager.IsLoggedIn;
            return CanWrite(path);
        }

        public static bool CanEnter(string path)
        {
            path = Normalize(path);
            if (IsRoot) return true;
            if (IsUserDatabase(path))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);
            if (IsSystem(path) || IsRootHome(path) || IsOtherHome(path))
                return Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
                       Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);
            return true;
        }
    }
}
