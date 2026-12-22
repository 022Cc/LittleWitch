using System;

namespace LittleWitch.Framework
{
    // 由调用方持有的同步事件。发布采用委托快照，订阅变更从下一次发布生效。
    public sealed class EventChannel<T>
    {
        Action<T> listeners;

        public IDisposable Subscribe(Action<T> listener)
        {
            if (listener == null) throw new ArgumentNullException(nameof(listener));
            var subscription = new Subscription(this, listener);
            listeners += subscription.Invoke;
            return subscription;
        }

        public void Publish(T message) => listeners?.Invoke(message);

        sealed class Subscription : IDisposable
        {
            EventChannel<T> owner;
            readonly Action<T> listener;

            public Subscription(EventChannel<T> owner, Action<T> listener)
            {
                this.owner = owner;
                this.listener = listener;
            }

            public void Invoke(T message) => listener(message);

            public void Dispose()
            {
                if (owner == null) return;
                owner.listeners -= Invoke;
                owner = null;
            }
        }
    }
}
