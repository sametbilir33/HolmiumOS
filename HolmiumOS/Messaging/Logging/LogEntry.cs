namespace HolmiumOS.Messaging.Logging
{
    public class LogEntry
    {
        public DateTime Timestamp { get; }
        public LogLevel Level { get; }
        public string Source { get; }
        public string Message { get; }

        public LogEntry(LogLevel level, string source, string message)
        {
            Timestamp = DateTime.UtcNow;
            Level = level;
            Source = source ?? "Unknown";
            Message = message ?? string.Empty;
        }
    }
}