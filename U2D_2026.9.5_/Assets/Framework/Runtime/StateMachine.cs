using System;

namespace LittleWitch.Framework
{
    public interface IState
    {
        void Enter();
        void Tick(float deltaTime, float unscaledDeltaTime);
        void Exit();
    }

    public sealed class StateMachine : IDisposable
    {
        public IState Current { get; private set; }
        internal bool IsDisposed => disposed;
        IState pending;
        bool updating, switching, disposed;

        // Tick 中只接收一次切换请求，回调返回后才退出旧状态。
        public bool Change(IState next)
        {
            if (disposed) throw new ObjectDisposedException(nameof(StateMachine));
            if (next == null) throw new ArgumentNullException(nameof(next));
            if (switching || pending != null || ReferenceEquals(Current, next)) return false;
            if (updating)
            {
                pending = next;
                return true;
            }

            switching = true;
            try
            {
                var old = Current;
                Current = null;
                old?.Exit();
                Current = next;
                try { next.Enter(); }
                catch (Exception error)
                {
                    Current = null;
                    try { next.Exit(); }
                    catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
                    throw;
                }
                return true;
            }
            finally { switching = false; }
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            if (disposed) throw new ObjectDisposedException(nameof(StateMachine));
            if (switching || updating) throw new InvalidOperationException("Recursive state update.");
            updating = true;
            IState next;
            try
            {
                Current?.Tick(deltaTime, unscaledDeltaTime);
                next = pending;
            }
            finally
            {
                updating = false;
                pending = null;
            }
            if (next != null) Change(next);
        }

        public void Dispose()
        {
            if (disposed) return;
            if (switching || updating) throw new InvalidOperationException("State callback is active.");
            disposed = true;
            var old = Current;
            Current = null;
            old?.Exit();
        }
    }
}
