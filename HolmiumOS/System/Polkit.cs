using System;
using System.Collections.Generic;

namespace HolmiumOS.System
{
    public static class PolkitActions
    {
        public const string ReadProtectedFiles = "org.holmiumos.filesystem.read-protected";
        public const string ModifyProtectedFiles = "org.holmiumos.filesystem.modify-protected";
        public const string ManageUsers = "org.holmiumos.users.manage";
        public const string Administrator = "org.holmiumos.administrator";

        public static string GetDisplayTitle(string actionId)
        {
            return actionId switch
            {
                ReadProtectedFiles => "Korumali Dosyalari Okuma",
                ModifyProtectedFiles => "Sistem Dosyalarini Degistirme",
                ManageUsers => "Kullanici Hesaplarini Yonetme",
                Administrator => "Yonetici Yetkisi Alma",
                _ => "Yonetici Yetkilendirmesi"
            };
        }
    }

    internal sealed class PolkitAuthorizationRequest
    {
        internal long Id { get; }
        public string ActionId { get; }
        public string Reason { get; }
        internal string UserName { get; }

        internal PolkitAuthorizationRequest(long id, string actionId, string reason, string userName)
        {
            Id = id;
            ActionId = actionId;
            Reason = reason;
            UserName = userName;
        }
    }

    public static class Polkit
    {
        private readonly struct AuthorizationGrant
        {
            public readonly string UserName;
            public readonly long ExpiresAt;

            public AuthorizationGrant(string userName, long expiresAt)
            {
                UserName = userName;
                ExpiresAt = expiresAt;
            }
        }

        private const long GrantLifetimeMs = 120_000;
        private static readonly Dictionary<string, AuthorizationGrant> Grants =
            new Dictionary<string, AuthorizationGrant>(StringComparer.Ordinal);
        private static readonly Dictionary<long, (PolkitAuthorizationRequest request, Action<bool> callback)> Pending =
            new Dictionary<long, (PolkitAuthorizationRequest, Action<bool>)>();
        private static long _nextRequestId;

        internal static event Action<PolkitAuthorizationRequest>? AuthorizationRequested;

        public static bool IsElevated =>
            UserManager.IsLoggedIn &&
            !UserManager.IsRoot &&
            HasActiveGrant(PolkitActions.Administrator);

        public static int GetRemainingSeconds()
        {
            if (!UserManager.IsLoggedIn || UserManager.IsRoot)
                return 0;

            long maxRemainingMs = 0;
            long now = Environment.TickCount64;
            var expired = new List<string>();

            foreach (var pair in Grants)
            {
                if (pair.Value.ExpiresAt <= now ||
                    !pair.Value.UserName.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase))
                {
                    expired.Add(pair.Key);
                    continue;
                }

                long remaining = pair.Value.ExpiresAt - now;
                if (remaining > maxRemainingMs)
                    maxRemainingMs = remaining;
            }

            for (int i = 0; i < expired.Count; i++)
                Grants.Remove(expired[i]);

            return maxRemainingMs <= 0 ? 0 : (int)Math.Ceiling(maxRemainingMs / 1000.0);
        }

        private static bool HasActiveGrant(string actionId)
        {
            if (!Grants.TryGetValue(actionId, out AuthorizationGrant grant))
                return false;

            if (grant.ExpiresAt <= Environment.TickCount64 ||
                !grant.UserName.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase))
            {
                Grants.Remove(actionId);
                return false;
            }

            return true;
        }

        public static bool IsAuthorized(string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId) || !UserManager.IsLoggedIn)
                return false;

            if (UserManager.IsRoot)
                return true;

            if (HasActiveGrant(PolkitActions.Administrator))
                return true;

            return HasActiveGrant(actionId);
        }

        public static void RequestAuthorization(string actionId, string reason, Action<bool> onCompleted)
        {
            if (string.IsNullOrWhiteSpace(actionId))
                throw new ArgumentException("An authorization action ID is required.", nameof(actionId));
            if (onCompleted == null)
                throw new ArgumentNullException(nameof(onCompleted));
            if (actionId.Length > 128)
                throw new ArgumentException("An authorization action ID cannot exceed 128 characters.", nameof(actionId));

            for (int i = 0; i < actionId.Length; i++)
            {
                char character = actionId[i];
                bool valid = (character >= 'a' && character <= 'z') ||
                             (character >= 'A' && character <= 'Z') ||
                             (character >= '0' && character <= '9') ||
                             character == '.' || character == '-' || character == '_';
                if (!valid)
                    throw new ArgumentException("Action IDs may contain only letters, digits, '.', '-' and '_'.", nameof(actionId));
            }

            if (IsAuthorized(actionId))
            {
                onCompleted(true);
                return;
            }

            if (!UserManager.IsLoggedIn || AuthorizationRequested == null)
            {
                onCompleted(false);
                return;
            }

            long id = ++_nextRequestId;
            var request = new PolkitAuthorizationRequest(
                id,
                actionId,
                string.IsNullOrWhiteSpace(reason) ? "Bu islem yonetici yetkisi gerektiriyor." : reason.Trim(),
                UserManager.CurrentUser);
            Pending.Add(id, (request, onCompleted));
            AuthorizationRequested.Invoke(request);
        }

        public static void RequestAuthorization(string actionId, string reason, Action onAuthorized, Action? onDenied = null)
        {
            if (onAuthorized == null)
                throw new ArgumentNullException(nameof(onAuthorized));

            RequestAuthorization(actionId, reason, granted =>
            {
                if (granted)
                    onAuthorized();
                else
                    onDenied?.Invoke();
            });
        }

        internal static void CompleteRequest(long requestId, bool authenticated)
        {
            if (!Pending.TryGetValue(requestId, out var pending))
                return;

            Pending.Remove(requestId);
            bool granted = authenticated &&
                UserManager.IsLoggedIn &&
                UserManager.CurrentUser.Equals(pending.request.UserName, StringComparison.OrdinalIgnoreCase);

            if (granted && !UserManager.IsRoot)
            {
                long expiresAt = Environment.TickCount64 + GrantLifetimeMs;
                var grant = new AuthorizationGrant(pending.request.UserName, expiresAt);
                Grants[pending.request.ActionId] = grant;
                // Root parolasiyla yapilan dogrulama ayni oturum suresince yonetici yetkisini acar
                Grants[PolkitActions.Administrator] = grant;
            }

            pending.callback(granted);
        }

        public static void ClearAuthorizations()
        {
            Grants.Clear();
        }
    }
}
