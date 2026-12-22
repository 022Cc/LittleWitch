using System;
using System.Collections.Generic;

namespace LittleWitch.Framework
{
    // 缓存持有强引用。Release 只解除本缓存的持有，不销毁外部仍在使用的对象。
    public sealed class ResourceCache<TBase> : IDisposable where TBase : class
    {
        readonly Dictionary<(string, Type), TBase> cache = new();
        readonly Func<string, Type, TBase> load;
        readonly Predicate<TBase> valid;
        bool disposed;

        public ResourceCache(Func<string, Type, TBase> load, Predicate<TBase> valid = null)
        {
            this.load = load ?? throw new ArgumentNullException(nameof(load));
            this.valid = valid ?? (item => item != null);
        }

        public T Load<T>(string path) where T : class, TBase
        {
            if (disposed) throw new ObjectDisposedException(nameof(ResourceCache<TBase>));
            if (string.IsNullOrWhiteSpace(path)) return null;
            var key = (path, typeof(T));
            if (cache.TryGetValue(key, out var item) && valid(item)) return (T)item;
            cache.Remove(key);
            var asset = load(path, typeof(T)) as T;
            if (asset == null || !valid(asset)) return null;
            cache.Add(key, asset);
            return asset;
        }

        public bool Release<T>(string path) where T : class, TBase => cache.Remove((path, typeof(T)));

        public void Dispose()
        {
            disposed = true;
            cache.Clear();
        }
    }
}
