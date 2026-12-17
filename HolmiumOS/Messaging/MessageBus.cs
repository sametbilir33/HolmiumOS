namespace HolmiumOS.Messaging
{
    public static class MessageBus
    {
        private static readonly object sync = new object();
        private static readonly List<Subscription> subscribers = new List<Subscription>();
        private static readonly Dictionary<MessageType, List<Subscription>> typedSubscribers = new Dictionary<MessageType, List<Subscription>>();
        private static int nextId = 0;

        public static event Action<Exception, SystemMessage>? SubscriberError;

        private sealed class Subscription : IDisposable
        {
            public int Id;
            public MessageType? Type;
            public Action<SystemMessage> Handler;
            public bool Disposed;

            public Subscription(int id, MessageType? type, Action<SystemMessage> handler)
            {
                Id = id;
                Type = type;
                Handler = handler;
            }

            public void Dispose()
            {
                if (Disposed) return;
                Disposed = true;

                if (Type.HasValue)
                    Unsubscribe(Type.Value, Id);
                else
                    Unsubscribe(Id);
            }
        }

        public static IDisposable Subscribe(Action<SystemMessage> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            lock (sync)
            {
                foreach (Subscription item in subscribers)
                    if (item.Handler == handler && !item.Disposed)
                        return item;

                Subscription subscription = new Subscription(++nextId, null, handler);
                subscribers.Add(subscription);
                return subscription;
            }
        }

        public static IDisposable Subscribe(MessageType type, Action<SystemMessage> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            lock (sync)
            {
                if (!typedSubscribers.TryGetValue(type, out List<Subscription>? handlers))
                {
                    handlers = new List<Subscription>();
                    typedSubscribers.Add(type, handlers);
                }

                foreach (Subscription item in handlers)
                    if (item.Handler == handler && !item.Disposed)
                        return item;

                Subscription subscription = new Subscription(++nextId, type, handler);
                handlers.Add(subscription);
                return subscription;
            }
        }

        public static void Unsubscribe(Action<SystemMessage> handler)
        {
            if (handler == null) return;

            lock (sync)
            {
                for (int i = subscribers.Count - 1; i >= 0; i--)
                {
                    if (subscribers[i].Handler == handler)
                    {
                        subscribers[i].Disposed = true;
                        subscribers.RemoveAt(i);
                    }
                }

                foreach (List<Subscription> handlers in typedSubscribers.Values)
                {
                    for (int i = handlers.Count - 1; i >= 0; i--)
                    {
                        if (handlers[i].Handler == handler)
                        {
                            handlers[i].Disposed = true;
                            handlers.RemoveAt(i);
                        }
                    }
                }
            }
        }

        public static void Unsubscribe(MessageType type, Action<SystemMessage> handler)
        {
            if (handler == null) return;

            lock (sync)
            {
                if (!typedSubscribers.TryGetValue(type, out List<Subscription>? handlers))
                    return;

                for (int i = handlers.Count - 1; i >= 0; i--)
                {
                    if (handlers[i].Handler == handler)
                    {
                        handlers[i].Disposed = true;
                        handlers.RemoveAt(i);
                    }
                }

                if (handlers.Count == 0)
                    typedSubscribers.Remove(type);
            }
        }

        private static void Unsubscribe(int id)
        {
            lock (sync)
            {
                for (int i = subscribers.Count - 1; i >= 0; i--)
                {
                    if (subscribers[i].Id == id)
                    {
                        subscribers[i].Disposed = true;
                        subscribers.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private static void Unsubscribe(MessageType type, int id)
        {
            lock (sync)
            {
                if (!typedSubscribers.TryGetValue(type, out List<Subscription>? handlers))
                    return;

                for (int i = handlers.Count - 1; i >= 0; i--)
                {
                    if (handlers[i].Id == id)
                    {
                        handlers[i].Disposed = true;
                        handlers.RemoveAt(i);
                        break;
                    }
                }

                if (handlers.Count == 0)
                    typedSubscribers.Remove(type);
            }
        }

        public static void Publish(SystemMessage message)
        {
            if (message == null) return;

            MessageHistory.Add(message);

            Subscription[] globalHandlers;
            Subscription[] typeHandlers;

            lock (sync)
            {
                globalHandlers = subscribers.ToArray();

                if (typedSubscribers.TryGetValue(message.Type, out List<Subscription>? handlers))
                    typeHandlers = handlers.ToArray();
                else
                    typeHandlers = [];
            }

            foreach (Subscription subscription in globalHandlers)
                if (!subscription.Disposed)
                    InvokeSafely(subscription.Handler, message);

            foreach (Subscription subscription in typeHandlers)
                if (!subscription.Disposed)
                    InvokeSafely(subscription.Handler, message);
        }

        private static void InvokeSafely(Action<SystemMessage> handler, SystemMessage message)
        {
            try
            {
                handler(message);
            }
            catch (Exception exception)
            {
                Action<Exception, SystemMessage>? errorHandler = SubscriberError;

                if (errorHandler == null) return;

                foreach (Delegate subscriber in errorHandler.GetInvocationList())
                {
                    try
                    {
                        ((Action<Exception, SystemMessage>)subscriber)(exception, message);
                    }
                    catch {}
                }
            }
        }
    }
}