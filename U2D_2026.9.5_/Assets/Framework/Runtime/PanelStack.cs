using System;
using System.Collections.Generic;

namespace LittleWitch.Framework
{
    // 面板归场景所有，栈只管理可见性。失效的面板在返回时自动跳过。
    public sealed class PanelStack<T> : IDisposable where T : class
    {
        readonly List<T> panels = new();
        readonly Action<T, bool> show;
        readonly Predicate<T> valid;
        bool changing, disposed;

        public PanelStack(Action<T, bool> show, Predicate<T> valid = null)
        {
            this.show = show ?? throw new ArgumentNullException(nameof(show));
            this.valid = valid ?? (item => item != null);
        }

        // 查询不改变栈。被外部销毁的顶层仍占用一次返回操作。
        public T Top => panels.FindLast(valid);

        T TrimTop()
        {
            while (panels.Count > 0 && !valid(panels[panels.Count - 1]))
                panels.RemoveAt(panels.Count - 1);
            return panels.Count == 0 ? null : panels[panels.Count - 1];
        }

        public bool Open(T panel)
        {
            if (disposed) throw new ObjectDisposedException(nameof(PanelStack<T>));
            if (changing || !valid(panel) || panels.Contains(panel)) return false;
            changing = true;
            try
            {
                var old = TrimTop();
                if (old != null) show(old, false);
                panels.Add(panel);
                show(panel, true);
                return true;
            }
            finally { changing = false; }
        }

        public bool Close(T panel)
        {
            if (disposed || changing || panel == null) return false;
            TrimTop();
            int index = panels.IndexOf(panel);
            if (index < 0) return false;
            if (index == panels.Count - 1) return Back();
            panels.RemoveAt(index);
            return true;
        }

        public bool Back()
        {
            if (disposed || changing || panels.Count == 0) return false;
            changing = true;
            try
            {
                var old = panels[panels.Count - 1];
                panels.RemoveAt(panels.Count - 1);
                bool wasValid = valid(old);
                if (wasValid) show(old, false);
                var previous = TrimTop();
                if (previous != null) show(previous, true);
                return wasValid || previous != null;
            }
            finally { changing = false; }
        }

        public void Clear()
        {
            if (changing) return;
            var old = Top;
            panels.Clear();
            if (old == null) return;
            changing = true;
            try { show(old, false); }
            finally { changing = false; }
        }

        public void Dispose()
        {
            disposed = true;
            Clear();
        }
    }
}
