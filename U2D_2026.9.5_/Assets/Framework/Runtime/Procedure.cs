using System;
using System.Collections.Generic;

namespace LittleWitch.Framework
{
    // 同一个流程节点只创建一次。首个 Go 由项目显式发起。
    public sealed class Procedure : IDisposable
    {
        readonly Dictionary<string, IState> steps = new(StringComparer.Ordinal);
        readonly StateMachine machine = new();

        public IState Current => machine.Current;

        public void Add(string name, IState step)
        {
            if (machine.IsDisposed) throw new ObjectDisposedException(nameof(Procedure));
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException(nameof(name));
            steps.Add(name, step ?? throw new ArgumentNullException(nameof(step)));
        }

        public bool Go(string name)
        {
            if (machine.IsDisposed) throw new ObjectDisposedException(nameof(Procedure));
            return steps.TryGetValue(name, out var step) && machine.Change(step);
        }

        public void Tick(float deltaTime, float unscaledDeltaTime) => machine.Tick(deltaTime, unscaledDeltaTime);

        public void Dispose()
        {
            try { machine.Dispose(); }
            finally
            {
                // Tick/Enter 内的递归释放被拒绝时，保留仍在运行的流程。
                if (machine.IsDisposed) steps.Clear();
            }
        }
    }
}
