namespace HolmiumOS.Messaging
{
    public static class MessageHistory
    {
        public const int MaxMessages = 500;
        private static readonly List<SystemMessage> messages = new List<SystemMessage>();

        public static SystemMessage[] GetMessages() => messages.ToArray();

        public static SystemMessage[] GetMessages(MessageType type)
        {
            List<SystemMessage> result = new List<SystemMessage>();
            foreach (SystemMessage message in messages)
                if (message.Type == type)
                    result.Add(message);
            return result.ToArray();
        }

        public static void Clear() => messages.Clear();

        internal static void Add(SystemMessage message)
        {
            if (messages.Count >= MaxMessages)
                messages.RemoveAt(0);

            messages.Add(message);
        }
    }
}