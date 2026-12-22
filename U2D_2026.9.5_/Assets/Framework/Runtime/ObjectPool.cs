using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace LittleWitch.Framework
{
    // 容量限制空闲对象。池拥有借出的对象，退出时一并回收。
    public sealed class ObjectPool<T> : IDisposable where T : class
    {
        sealed class Identity : IEqualityComparer<T>
        {
            public bool Equals(T x, T y) => ReferenceEquals(x, y);
            public int GetHashCode(T item) => RuntimeHelpers.GetHashCode(item);
        }

        public readonly struct Lease
        {
            readonly ObjectPool<T> pool;
            readonly long generation;
            public T Item { get; }

            internal Lease(ObjectPool<T> pool, T item, long generation)
            {
                this.pool = pool;
                Item = item;
                this.generation = generation;
            }

            public bool Return() => pool != null && pool.Return(Item, generation);
        }

        readonly Stack<T> free = new();
        readonly Dictionary<T, long> rented = new(new Identity());
        long lastGeneration;
        readonly Func<T> factory;
        readonly Action<T> reset, destroy;
        readonly int capacity;
        bool disposed;

        public ObjectPool(Func<T> factory, int capacity, Action<T> reset = null, Action<T> destroy = null)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.capacity = capacity;
            this.reset = reset;
            this.destroy = destroy;
        }

        // 代次 0 仅用于同步借还。延迟回调须捕获本次 Lease，不能只保存 Item。
        public T Rent() => Rent(0);
        public bool Return(T item) => Return(item, 0);

        public Lease RentLease()
        {
            long generation = checked(++lastGeneration);
            return new Lease(this, Rent(generation), generation);
        }

        T Rent(long generation)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ObjectPool<T>));
            var item = free.Count > 0 ? free.Pop() : factory();
            if (item == null || !rented.TryAdd(item, generation))
                throw new InvalidOperationException("Factory must return a new instance.");
            return item;
        }

        bool Return(T item, long generation)
        {
            if (disposed || item == null || !rented.TryGetValue(item, out var current) || current != generation)
                return false;
            rented.Remove(item);
            try { reset?.Invoke(item); }
            catch
            {
                destroy?.Invoke(item);
                throw;
            }
            if (!disposed && free.Count < capacity) free.Push(item);
            else destroy?.Invoke(item);
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            List<Exception> errors = null;
            void Release(T item)
            {
                try { destroy?.Invoke(item); }
                catch (Exception e) { (errors ??= new List<Exception>()).Add(e); }
            }
            foreach (var item in free) Release(item);
            foreach (var item in rented.Keys) Release(item);
            free.Clear();
            rented.Clear();
            if (errors != null) throw new AggregateException(errors);
        }
    }
}
