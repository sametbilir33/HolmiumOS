namespace HolmiumOS.Messaging
{
    public static class MessageBus
    {
        private static readonly List<Action<SystemMessage>> subscribers = new List<Action<SystemMessage>>();
        private static readonly Dictionary<MessageType, List<Action<SystemMessage>>> typedSubscribers = new Dictionary<MessageType, List<Action<SystemMessage>>>();

        public static void Subscribe(Action<SystemMessage> handler)
        {
            if (handler != null && !subscribers.Contains(handler))
                subscribers.Add(handler);
        }

        public static void Subscribe(MessageType type, Action<SystemMessage> handler)
        {
            if (handler == null)
                return;

            if (!typedSubscribers.TryGetValue(type, out List<Action<SystemMessage>>? handlers))
            {
                handlers = new List<Action<SystemMessage>>();
                typedSubscribers[type] = handlers;
            }

            if (!handlers.Contains(handler))
                handlers.Add(handler);
        }

        public static void Unsubscribe(Action<SystemMessage> handler)
        {
            if (handler == null)
                return;

            subscribers.Remove(handler);

            foreach (List<Action<SystemMessage>> handlers in typedSubscribers.Values)
                handlers.Remove(handler);
        }

        public static void Unsubscribe(MessageType type, Action<SystemMessage> handler)
        {
            if (handler != null && typedSubscribers.TryGetValue(type, out List<Action<SystemMessage>>? handlers))
                handlers.Remove(handler);
        }

        public static void Publish(SystemMessage message)
        {
            if (message == null)
                return;

            MessageHistory.Add(message);

            Action<SystemMessage>[] globalHandlers = subscribers.ToArray();
            foreach (Action<SystemMessage> handler in globalHandlers)
                handler(message);

            if (typedSubscribers.TryGetValue(message.Type, out List<Action<SystemMessage>>? handlers))
            {
                Action<SystemMessage>[] typeHandlers = handlers.ToArray();
                foreach (Action<SystemMessage> handler in typeHandlers)
                    handler(message);
            }
        }
    }
}