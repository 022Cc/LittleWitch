using System;
using System.Collections.Generic;

namespace LittleWitch.Framework
{
    // 单线程，一次运行对应一个宿主。注册顺序就是依赖顺序。
    public sealed class ModuleHost : IDisposable
    {
        enum Phase { Registering, Initializing, Running, Updating, Disposed }

        readonly List<IModule> modules = new();
        Phase phase;
        int started;

        public void Register(IModule module)
        {
            Require(Phase.Registering);
            if (module == null) throw new ArgumentNullException(nameof(module));
            foreach (var existing in modules)
            {
                if (existing.GetType() == module.GetType())
                    throw new InvalidOperationException($"Duplicate module: {module.GetType().FullName}");
            }
            modules.Add(module);
        }

        public void Initialize()
        {
            Require(Phase.Registering);
            phase = Phase.Initializing;
            try
            {
                foreach (var module in modules)
                {
                    ++started; // 失败的模块也可能已经订阅事件。
                    module.Initialize();
                }
                phase = Phase.Running;
            }
            catch (Exception error)
            {
                Release(error);
                throw;
            }
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            Require(Phase.Running);
            phase = Phase.Updating;
            try
            {
                foreach (var module in modules)
                    module.Tick(deltaTime, unscaledDeltaTime);
                phase = Phase.Running;
            }
            catch (Exception error)
            {
                Release(error);
                throw;
            }
        }

        public void Dispose()
        {
            if (phase == Phase.Disposed) return;
            if (phase == Phase.Initializing || phase == Phase.Updating)
                throw new InvalidOperationException("Cannot dispose during a module callback.");
            Release(null);
        }

        void Release(Exception cause)
        {
            phase = Phase.Disposed;
            List<Exception> errors = null;
            while (started > 0)
            {
                try { modules[--started].Dispose(); }
                catch (Exception error)
                {
                    errors ??= new List<Exception>();
                    errors.Add(error);
                }
            }
            modules.Clear();
            if (errors == null) return;
            if (cause != null) errors.Insert(0, cause);
            throw new AggregateException(errors);
        }

        void Require(Phase expected)
        {
            if (phase != expected)
                throw new InvalidOperationException($"Expected {expected}, got {phase}.");
        }
    }
}
