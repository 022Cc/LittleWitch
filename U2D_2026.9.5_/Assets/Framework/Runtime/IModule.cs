using System;

namespace LittleWitch.Framework
{
    // 在 Initialize 中获取资源。即使初始化只完成了一部分，也要能安全释放。
    public interface IModule : IDisposable
    {
        void Initialize();
        void Tick(float deltaTime, float unscaledDeltaTime);
    }
}
