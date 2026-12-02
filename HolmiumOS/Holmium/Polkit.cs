using System;
using System.Collections.Generic;
using HolmiumOS.Shell;

namespace Holmium
{
    public static class PolkitActions
    {
        public const string ReadProtectedFiles = "org.holmiumos.filesystem.read-protected";
        public const string ModifyProtectedFiles = "org.holmiumos.filesystem.modify-protected";
        public const string ManageUsers = "org.holmiumos.users.manage";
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

        private const long GrantLifetimeMs = 60_000;
        private static readonly Dictionary<string, AuthorizationGrant> Grants =
            new Dictionary<string, AuthorizationGrant>(StringComparer.Ordinal);
        private static readonly Dictionary<long, (PolkitAuthorizationRequest request, Action<bool> callback)> Pending =
            new Dictionary<long, (PolkitAuthorizationRequest, Action<bool>)>();
        private static long _nextRequestId;

        internal static event Action<PolkitAuthorizationRequest>? AuthorizationRequested;

        public static bool IsAuthorized(string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId) || !UserManager.IsLoggedIn)
                return false;

            if (UserManager.IsRoot)
                return true;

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
                string.IsNullOrWhiteSpace(reason) ? "Bu islem yetki gerektiriyor." : reason.Trim(),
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
                Grants[pending.request.ActionId] = new AuthorizationGrant(
                    pending.request.UserName,
                    Environment.TickCount64 + GrantLifetimeMs);
            }

            pending.callback(granted);
        }

        internal static void ClearAuthorizations()
        {
            Grants.Clear();
        }
    }
}
