using System;
using System.Collections.Generic;
using LittleWitch.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Streaming;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Manager.Resource
{
    internal sealed class ResourceSceneLoad : ISceneLoad, IDisposable
    {
        readonly IEnumerator<float> steps;
        readonly Action<WorldController> bind;
        WorldController route;
        internal string WorldPath { get; }
        internal StreamingRegions Regions => route.Regions;
        internal StreamingController Streaming => route.Streaming;
        internal string Target { get; set; }
        internal string Path { get; }
        internal string Stage { get; set; }
        public float Progress { get; private set; }
        public bool Done { get; private set; }
        public string Error { get; private set; }

        internal ResourceSceneLoad(string path, Action<WorldController> bind,
            Func<ResourceSceneLoad, IEnumerator<float>> load, string worldPath = null)
        {
            Path = path;
            WorldPath = worldPath;
            Target = worldPath ?? path;
            this.bind = bind;
            steps = load(this);
        }

        internal void Poll()
        {
            if (Done) return;
            try
            {
                if (steps.MoveNext())
                {
                    Progress = steps.Current;
                    return;
                }
                Progress = 1;
            }
            catch (Exception e) { Error = $"{Stage}失败：{Target} · {e.Message}"; }
            Dispose();
        }

        internal IEnumerable<float> EnterWorld(ResourceService service)
        {
            foreach (float progress in service.LoadScene(this, WorldPath, .25f, .45f)) yield return progress;
            Activate(service.LoadedScene(WorldPath));
            var regions = Regions;
            foreach (string path in regions.Indices.Keys)
                if (SceneManager.GetSceneByPath(path).IsValid()) throw new InvalidOperationException($"区域已打开：{path}");
            string spawn = regions.Paths[regions.Index(CoreEntry.Current.Session.Checkpoint.RoomId ?? "F01")];
            foreach (float progress in service.LoadScene(this, spawn, .45f, .85f)) yield return progress;
            Register(service.LoadedScene(spawn), service);
            foreach (string neighbor in Streaming.VisiblePaths())
            {
                foreach (float progress in service.LoadScene(this, neighbor, .85f, .98f)) yield return progress;
                Stage = "准备出生区视野";
                Streaming.Attach(WorldArea.Find(service.LoadedScene(neighbor)));
            }
        }

        void Activate(Scene world)
        {
            Stage = "激活 World";
            route = WorldArea.ActivateWorld(world);
        }

        void Register(Scene scene, ResourceService service)
        {
            Stage = "绑定地图";
            var area = WorldArea.Find(scene);
            bind(route);
            route.Enter(area, service);
        }

        internal void Unregister()
        {
            if (route) route.CloseWorld();
            route = null;
        }

        public void Dispose()
        {
            if (Done) return;
            Done = true;
            steps.Dispose();
        }
    }
}
