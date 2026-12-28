using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public static class PermissionManager
    {
        private const string LogSource = "PermissionManager";

        public static bool IsElevated =>
            UserManager.IsLoggedIn &&
            !IsRoot &&
            (Polkit.IsElevated ||
             Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
             Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles) ||
             Polkit.IsAuthorized(PolkitActions.ManageUsers));

        public static bool IsRoot => UserManager.IsRoot;

        private static string RootPath => NormalizeStorageRoot(UserManager.StorageRoot);

        private static string NormalizeStorageRoot(string? storageRoot)
        {
            if (string.IsNullOrWhiteSpace(storageRoot) || storageRoot == "/")
                return string.Empty;

            return NormalizePath(storageRoot);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "/";

            path = path.Replace('\\', '/').Trim();
            string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return "/";

            string[] stack = new string[parts.Length];
            int top = 0;

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part == ".")
                    continue;

                if (part == "..")
                {
                    if (top > 0)
                        top--;
                    continue;
                }

                stack[top++] = part;
            }

            if (top == 0)
                return "/";

            return "/" + string.Join("/", stack, 0, top);
        }

        private static string CombineRoot(string relative)
        {
            string root = RootPath;
            string clean = relative.TrimStart('/');
            return string.IsNullOrEmpty(root) ? "/" + clean : root + "/" + clean;
        }

        private static bool IsInside(string path, string directory)
        {
            path = NormalizePath(path);
            directory = NormalizePath(directory);

            if (directory == "/")
                return true;

            return path.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSystem(string path) =>
            IsInside(path, CombineRoot("bin")) ||
            IsInside(path, CombineRoot("boot")) ||
            IsInside(path, CombineRoot("dev")) ||
            IsInside(path, CombineRoot("usr")) ||
            IsInside(path, CombineRoot("var"));

        private static bool IsEtc(string path) => IsInside(path, CombineRoot("etc"));

        private static bool IsRootHome(string path) => IsInside(path, CombineRoot("root"));

        private static bool IsTmp(string path) => IsInside(path, CombineRoot("tmp"));

        private static bool IsShadow(string path) =>
            NormalizePath(path).Equals(CombineRoot("etc/shadow"), StringComparison.OrdinalIgnoreCase);

        private static bool IsUserDatabase(string path) =>
            NormalizePath(path).Equals(CombineRoot("etc/passwd"), StringComparison.OrdinalIgnoreCase) || IsShadow(path);

        internal static bool RequiresUserManagement(string path) => IsUserDatabase(path);

        private static bool IsOwnHome(string path)
        {
            if (!UserManager.IsLoggedIn)
                return false;

            return IsInside(path, NormalizePath(UserManager.HomeDirectory));
        }

        private static bool IsOtherHome(string path)
        {
            string homeRoot = CombineRoot("home");
            string normalized = NormalizePath(path);
            if (!IsInside(normalized, homeRoot) || normalized.Equals(homeRoot, StringComparison.OrdinalIgnoreCase))
                return false;

            return !IsOwnHome(normalized);
        }

        public static string GetRequiredReadAction(string path) =>
            RequiresUserManagement(path) ? PolkitActions.ManageUsers : PolkitActions.ReadProtectedFiles;

        public static string GetRequiredWriteAction(string path) =>
            RequiresUserManagement(path) ? PolkitActions.ManageUsers : PolkitActions.ModifyProtectedFiles;

        public static bool CanRead(string path)
        {
            string normalized = NormalizePath(path);
            if (IsRoot)
                return true;

            if (IsUserDatabase(normalized))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);

            if (IsSystem(normalized) || IsRootHome(normalized) || IsOtherHome(normalized))
                return Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
                       Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);

            if (!UserManager.IsLoggedIn)
            {
                LogManager.Warning(LogSource, $"Oturum acilmadan okuma denendi: {normalized}");
                return false;
            }

            return true;
        }

        public static bool CanWrite(string path)
        {
            string normalized = NormalizePath(path);
            if (IsRoot)
                return true;

            if (IsUserDatabase(normalized))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);

            if (IsSystem(normalized) || IsEtc(normalized) || IsRootHome(normalized) || IsOtherHome(normalized))
                return Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);

            if (IsTmp(normalized))
                return UserManager.IsLoggedIn && !normalized.Equals(CombineRoot("tmp"), StringComparison.OrdinalIgnoreCase);

            return IsOwnHome(normalized);
        }

        public static bool CanDelete(string path) => CanWrite(path);

        public static bool CanCreate(string path)
        {
            string normalized = NormalizePath(path);
            if (IsRoot)
                return true;

            if (IsTmp(normalized))
                return UserManager.IsLoggedIn;

            return CanWrite(normalized);
        }

        public static bool CanEnter(string path)
        {
            string normalized = NormalizePath(path);
            if (IsRoot)
                return true;

            if (IsUserDatabase(normalized))
                return Polkit.IsAuthorized(PolkitActions.ManageUsers);

            if (IsSystem(normalized) || IsRootHome(normalized) || IsOtherHome(normalized))
                return Polkit.IsAuthorized(PolkitActions.ReadProtectedFiles) ||
                       Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles);

            if (!UserManager.IsLoggedIn)
            {
                LogManager.Warning(LogSource, $"Oturum acilmadan dizine giris denendi: {normalized}");
                return false;
            }

            return true;
        }
    }
}