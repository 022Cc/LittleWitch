using System;

namespace LittleWitch.Framework
{
    public interface ISceneLoad
    {
        float Progress { get; }
        bool Done { get; }
        string Error { get; }
    }

    // 同时只跟踪一次加载。Unity 的 AsyncOperation 启动后无法取消。
    public sealed class SceneLoader : IDisposable
    {
        readonly Func<string, ISceneLoad> begin;
        ISceneLoad operation;
        bool disposed;
        public bool Loading { get; private set; }
        public float Progress { get; private set; }
        public string Error { get; private set; }

        public SceneLoader(Func<string, ISceneLoad> begin)
        {
            this.begin = begin ?? throw new ArgumentNullException(nameof(begin));
        }

        public bool TryLoad(string scene)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SceneLoader));
            if (Loading) return false;
            Loading = true;
            Progress = 0;
            Error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(scene) || (operation = begin(scene)) == null)
                    Fail($"Scene unavailable: {scene}");
            }
            catch (Exception e) { Fail(e.Message); }
            return Loading;
        }

        public void Poll()
        {
            if (operation == null) return;
            try
            {
                var error = operation.Error;
                if (error != null) { Fail(error); return; }
                if (!operation.Done)
                {
                    Progress = Math.Min(1f, Math.Max(0f, operation.Progress));
                    return;
                }
                Progress = 1;
                operation = null;
                Loading = false;
            }
            catch (Exception e) { Fail(e.Message); }
        }

        void Fail(string error)
        {
            Error = error;
            Progress = 0;
            operation = null;
            Loading = false;
        }

        public void Dispose()
        {
            disposed = true;
            operation = null;
            Loading = false;
        }
    }
}
