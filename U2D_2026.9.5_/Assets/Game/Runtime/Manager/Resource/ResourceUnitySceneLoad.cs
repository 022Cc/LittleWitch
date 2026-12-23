using System;
using LittleWitch.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Manager.Resource
{
    internal sealed class ResourceUnitySceneLoad : ISceneLoad
    {
        readonly AsyncOperation operation;
        readonly string scene;

        ResourceUnitySceneLoad(string scene, AsyncOperation operation)
        {
            this.scene = scene;
            this.operation = operation;
        }

        public static ISceneLoad Begin(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) return null;
            var load = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            return load == null ? null : new ResourceUnitySceneLoad(scene, load);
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
