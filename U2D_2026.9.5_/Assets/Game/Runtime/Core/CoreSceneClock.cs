using System;
using LittleWitch.Framework;

namespace LittleWitch.Game.Core
{
    // 只记录当前活动场景这一次的停留时间。
    public sealed class CoreSceneClock : IModule
    {
        readonly EventChannel<string> sceneEntered;
        IDisposable subscription;

        public string SceneName { get; private set; }
        public int Visits { get; private set; }
        public double GameSeconds { get; private set; }
        public double UnscaledSeconds { get; private set; }

        public CoreSceneClock(EventChannel<string> sceneEntered)
        {
            this.sceneEntered = sceneEntered;
        }

        void IModule.Initialize() => subscription = sceneEntered.Subscribe(Enter);

        void Enter(string name)
        {
            SceneName = name;
            ++Visits;
            GameSeconds = UnscaledSeconds = 0;
        }

        void IModule.Tick(float deltaTime, float unscaledDeltaTime)
        {
            GameSeconds += deltaTime;
            UnscaledSeconds += unscaledDeltaTime;
        }

        void IDisposable.Dispose() => subscription?.Dispose();
    }
}
