using System;
using LittleWitch.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game
{
    internal sealed class UnitySceneLoad : ISceneLoad
    {
        readonly AsyncOperation operation;
        readonly string scene;

        UnitySceneLoad(string scene, AsyncOperation operation)
        {
            this.scene = scene;
            this.operation = operation;
        }

        public static ISceneLoad Begin(string scene) => Begin(scene, LoadSceneMode.Single);
        public static ISceneLoad BeginArea(string scene) => Begin(scene, LoadSceneMode.Additive);

        static ISceneLoad Begin(string scene, LoadSceneMode mode)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) return null;
            var load = SceneManager.LoadSceneAsync(scene, mode);
            return load == null ? null : new UnitySceneLoad(scene, load);
        }

        public float Progress => operation.progress;
        public bool Done => operation.isDone;
        public string Error
        {
            get
            {
                if (!Done) return null;
                var active = SceneManager.GetActiveScene();
                var path = scene.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ? scene : scene + ".unity";
                if (string.Equals(active.name, scene, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(active.path, path, StringComparison.OrdinalIgnoreCase)) return null;
                return $"Scene did not activate: {scene}";
            }
        }
    }
}
