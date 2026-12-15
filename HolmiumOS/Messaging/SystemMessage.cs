namespace HolmiumOS.Messaging
{
    public class SystemMessage
    {
        public DateTime Timestamp { get; }
        public MessageType Type { get; }
        public string Source { get; }
        public string Content { get; }

        public SystemMessage(MessageType type, string source, string content)
        {
            Timestamp = DateTime.UtcNow;
            Type = type;
            Source = source ?? "Unknown";
            Content = content ?? string.Empty;
        }
    }
}