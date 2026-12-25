using System;
using LittleWitch.Framework;

namespace LittleWitch.Game.Manager.Event
{
    internal enum AbilityId { Dash }

    internal readonly struct AbilityAcquired
    {
        public AbilityId Id { get; }
        public AbilityAcquired(AbilityId id) => Id = id;
    }

    // 一次 Play 一份。仅分发已发生的事实，不负责解锁、读档或打开界面。
    internal sealed class EventManager : IDisposable
    {
        EventChannel<AbilityAcquired> acquired = new();

        public IDisposable Subscribe(Action<AbilityAcquired> listener) =>
            (acquired ?? throw new ObjectDisposedException(nameof(EventManager))).Subscribe(listener);

        public void Publish(AbilityAcquired message) => acquired?.Publish(message);

        public void Dispose() => acquired = null;
    }
}
