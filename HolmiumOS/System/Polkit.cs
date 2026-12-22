using System;
using System.Collections.Generic;
using HolmiumOS.Messaging.Logging;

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
        private const string LogSource = "Polkit";
        private const long GrantLifetimeMs = 120_000;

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

        private static readonly object StateLock = new object();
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
            string? currentUser = UserManager.CurrentUser;
            if (!UserManager.IsLoggedIn || UserManager.IsRoot || string.IsNullOrWhiteSpace(currentUser))
                return 0;

            long maxRemainingMs = 0;
            long now = Environment.TickCount64;

            lock (StateLock)
            {
                var expired = new List<string>();

                foreach (var pair in Grants)
                {
                    if (pair.Value.ExpiresAt <= now ||
                        !string.Equals(pair.Value.UserName, currentUser, StringComparison.OrdinalIgnoreCase))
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
            }

            return maxRemainingMs <= 0 ? 0 : (int)Math.Ceiling(maxRemainingMs / 1000.0);
        }

        private static bool HasActiveGrant(string actionId)
        {
            string? currentUser = UserManager.CurrentUser;
            if (string.IsNullOrWhiteSpace(currentUser))
                return false;

            long now = Environment.TickCount64;

            lock (StateLock)
            {
                if (!Grants.TryGetValue(actionId, out AuthorizationGrant grant))
                    return false;

                if (grant.ExpiresAt <= now ||
                    !string.Equals(grant.UserName, currentUser, StringComparison.OrdinalIgnoreCase))
                {
                    Grants.Remove(actionId);
                    return false;
                }

                return true;
            }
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
            if (onCompleted == null)
            {
                LogManager.Warning(LogSource, "RequestAuthorization null callback ile cagrildi.");
                return;
            }

            if (!IsValidActionId(actionId))
            {
                LogManager.Warning(LogSource, $"Gecersiz actionId reddedildi: '{actionId}'");
                onCompleted(false);
                return;
            }

            if (IsAuthorized(actionId))
            {
                onCompleted(true);
                return;
            }

            string? currentUser = UserManager.CurrentUser;
            Action<PolkitAuthorizationRequest>? handler;
            PolkitAuthorizationRequest request;

            lock (StateLock)
            {
                handler = AuthorizationRequested;
                if (!UserManager.IsLoggedIn || string.IsNullOrWhiteSpace(currentUser) || handler == null)
                {
                    onCompleted(false);
                    return;
                }

                long id = ++_nextRequestId;
                string cleanReason = string.IsNullOrWhiteSpace(reason)
                    ? "Bu islem yonetici yetkisi gerektiriyor."
                    : reason.Trim();

                request = new PolkitAuthorizationRequest(id, actionId, cleanReason, currentUser);
                Pending[id] = (request, onCompleted);
            }

            handler.Invoke(request);
        }

        public static void RequestAuthorization(string actionId, string reason, Action onAuthorized, Action? onDenied = null)
        {
            if (onAuthorized == null)
            {
                LogManager.Warning(LogSource, "RequestAuthorization null onAuthorized ile cagrildi.");
                onDenied?.Invoke();
                return;
            }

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
            (PolkitAuthorizationRequest request, Action<bool> callback) pending;

            lock (StateLock)
            {
                if (!Pending.TryGetValue(requestId, out pending))
                    return;

                Pending.Remove(requestId);
            }

            string? currentUser = UserManager.CurrentUser;
            bool granted = authenticated &&
                UserManager.IsLoggedIn &&
                !string.IsNullOrWhiteSpace(currentUser) &&
                string.Equals(currentUser, pending.request.UserName, StringComparison.OrdinalIgnoreCase);

            if (granted && !UserManager.IsRoot)
            {
                long expiresAt = Environment.TickCount64 + GrantLifetimeMs;
                var grant = new AuthorizationGrant(pending.request.UserName, expiresAt);

                lock (StateLock)
                {
                    Grants[pending.request.ActionId] = grant;
                    if (string.Equals(pending.request.ActionId, PolkitActions.Administrator, StringComparison.Ordinal))
                        Grants[PolkitActions.Administrator] = grant;
                }
            }

            pending.callback(granted);
        }

        public static void ClearAuthorizations()
        {
            lock (StateLock)
                Grants.Clear();
        }

        private static bool IsValidActionId(string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId) || actionId.Length > 128)
                return false;

            for (int i = 0; i < actionId.Length; i++)
            {
                char character = actionId[i];
                bool valid = (character >= 'a' && character <= 'z') ||
                             (character >= 'A' && character <= 'Z') ||
                             (character >= '0' && character <= '9') ||
                             character == '.' || character == '-' || character == '_';
                if (!valid)
                    return false;
            }

            return true;
        }
    }
}