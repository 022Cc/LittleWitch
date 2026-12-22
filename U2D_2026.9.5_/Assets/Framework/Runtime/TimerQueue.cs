using System;
using System.Collections.Generic;

namespace LittleWitch.Framework
{
    public sealed class TimerQueue : IDisposable
    {
        public sealed class Handle : IDisposable
        {
            internal double Remaining;
            internal bool Unscaled;
            internal Action Callback;
            public bool Pending => Callback != null;
            public void Cancel() => Callback = null;
            public void Dispose() => Cancel();
        }

        readonly List<Handle> timers = new();
        bool ticking, disposed;

        public Handle After(double seconds, Action callback, bool unscaled = false)
        {
            if (disposed) throw new ObjectDisposedException(nameof(TimerQueue));
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            var timer = new Handle
            {
                Remaining = seconds, Unscaled = unscaled,
                Callback = callback ?? throw new ArgumentNullException(nameof(callback))
            };
            timers.Add(timer);
            return timer;
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
            => Tick(deltaTime, unscaledDeltaTime, null);

        public void Tick(float deltaTime, float unscaledDeltaTime, Action<Exception> reportError)
        {
            if (disposed) throw new ObjectDisposedException(nameof(TimerQueue));
            if (ticking) throw new InvalidOperationException("Recursive timer update.");
            ticking = true;
            try
            {
                // 回调中新建的定时器从下一帧开始，已取消的立即跳过。
                int count = timers.Count;
                for (int i = 0; i < count && !disposed; ++i)
                {
                    var timer = timers[i];
                    if (!timer.Pending) continue;
                    timer.Remaining -= timer.Unscaled ? unscaledDeltaTime : deltaTime;
                    if (timer.Remaining > 0) continue;
                    var callback = timer.Callback;
                    timer.Cancel();
                    // 只隔离业务回调，未传入记录器时仍向调用者抛出。
                    try { callback(); }
                    catch (Exception error) when (reportError != null) { reportError(error); }
                }
            }
            finally
            {
                timers.RemoveAll(timer => !timer.Pending);
                ticking = false;
            }
        }

        public void Dispose()
        {
            disposed = true;
            foreach (var timer in timers) timer.Cancel();
            timers.Clear();
        }
    }
}
