namespace HolmiumOS.Terminal
{
    public static class TerminalService
    {
        private static readonly object _lock = new object();
        private static readonly Dictionary<Guid, TerminalSession> _sessions = new Dictionary<Guid, TerminalSession>();

        private static TerminalShellHost? _systemShellHost;
        private static int _systemTerminalAttachments;

        public static TerminalSession? SystemSession { get; private set; }
        public static TerminalConsole? SystemConsole { get; private set; }

        public static IReadOnlyCollection<TerminalSession> Sessions
        {
            get
            {
                lock (_lock)
                    return new List<TerminalSession>(_sessions.Values).ToArray();
            }
        }

        public static void Initialize(int width = 80, int height = 25)
        {
            lock (_lock)
                EnsureInitializedLocked(width, height);
        }

        private static void EnsureInitializedLocked(int width = 80, int height = 25)
        {
            if (SystemSession != null)
                return;

            SystemSession = new TerminalSession(width, height);
            SystemConsole = new TerminalConsole(SystemSession);
            _sessions.Add(SystemSession.Id, SystemSession);
        }

        public static TerminalSession AttachSystemTerminal()
        {
            lock (_lock)
            {
                EnsureInitializedLocked(80, 25);

                TerminalSession session = SystemSession!;

                if (_systemTerminalAttachments == 0)
                {
                    session.Clear();
                    _systemShellHost?.RedrawPromptIfWaiting();
                }

                _systemTerminalAttachments++;

                _systemShellHost ??= new TerminalShellHost(session);
                _systemShellHost.EnsureStarted();

                return session;
            }
        }

        public static void DetachSystemTerminal(TerminalSession session)
        {
            lock (_lock)
            {
                if (session != SystemSession)
                    return;

                if (_systemTerminalAttachments > 0)
                    _systemTerminalAttachments--;
            }
        }

        public static TerminalSession CreateSession(int width = 80, int height = 25)
        {
            TerminalSession session = new TerminalSession(width, height);

            lock (_lock)
                _sessions.Add(session.Id, session);

            return session;
        }

        public static TerminalConsole CreateConsole(TerminalSession session)
        {
            return new TerminalConsole(session);
        }

        public static bool CloseSession(Guid id)
        {
            lock (_lock)
            {
                if (!_sessions.TryGetValue(id, out TerminalSession? session))
                    return false;

                if (session == SystemSession)
                    return false;

                session.Close();
                return _sessions.Remove(id);
            }
        }

        public static TerminalSession? GetSession(Guid id)
        {
            lock (_lock)
                return _sessions.TryGetValue(id, out TerminalSession? session) ? session : null;
        }
    }
}