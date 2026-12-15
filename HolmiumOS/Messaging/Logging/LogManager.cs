namespace HolmiumOS.Messaging.Logging
{
    public static class LogManager
    {
        public const int MaxEntries = 1000;
        private static readonly List<LogEntry> entries = new List<LogEntry>();

        public static void Info(string source, string message) => Add(LogLevel.Info, source, message);
        public static void Warning(string source, string message) => Add(LogLevel.Warning, source, message);
        public static void Error(string source, string message) => Add(LogLevel.Error, source, message);
        public static void Debug(string source, string message) => Add(LogLevel.Debug, source, message);

        public static LogEntry[] GetLogs() => entries.ToArray();

        public static LogEntry[] GetLogs(LogLevel level)
        {
            List<LogEntry> result = new List<LogEntry>();
            foreach (LogEntry entry in entries)
                if (entry.Level == level)
                    result.Add(entry);
            return result.ToArray();
        }

        public static LogEntry[] GetLogs(string source)
        {
            List<LogEntry> result = new List<LogEntry>();
            foreach (LogEntry entry in entries)
                if (string.Equals(entry.Source, source, System.StringComparison.OrdinalIgnoreCase))
                    result.Add(entry);
            return result.ToArray();
        }

        public static void Clear() => entries.Clear();

        private static void Add(LogLevel level, string source, string message)
        {
            if (entries.Count >= MaxEntries)
                entries.RemoveAt(0);

            entries.Add(new LogEntry(level, source, message));
        }
    }
}