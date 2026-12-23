using System;
using System.Collections.Generic;
using LittleWitch.Game.Manager.Resource;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.World.Streaming
{
    internal sealed class StreamingController
    {
        readonly ResourceService service;
        readonly WorldController route;
        readonly RoomTracker rooms;
        readonly HUDController hud;
        readonly Camera camera;
        readonly StreamingRegions regions;
        readonly List<BoxCollider2D> gates = new();
        readonly Dictionary<string, WorldArea> loaded = new();
        readonly HashSet<string> needed = new();
        readonly Dictionary<string, float> releaseAt = new(), retryAt = new();
        string loading, releasing;
        float retryReleaseAt;
        bool stopped;
        internal int? Destination { get; set; }
        internal bool Ready(int room) => loaded.ContainsKey(regions.Paths[room - 1]);
        internal bool Owns(UnityEngine.SceneManagement.Scene scene) =>
            loaded.TryGetValue(scene.path, out var area) && area && area.gameObject.scene == scene;
        const float Hold = 2.5f;

        internal StreamingController(ResourceService service, WorldController route, RoomTracker rooms, HUDController hud)
        {
            this.service = service;
            this.route = route;
            this.rooms = rooms;
            this.hud = hud;
            camera = route.SceneCamera;
            regions = route.Regions;
            foreach (var portal in regions.Portals)
            {
                var go = new GameObject(rooms.Id(portal.A + 1) + " " + rooms.Id(portal.B + 1));
                var p = portal.Edge.center;
                go.transform.position = rooms.Point(p.x, p.y);
                var box = go.AddComponent<BoxCollider2D>();
                box.size = portal.Edge.size * H;
                gates.Add(box);
            }
        }

        void UpdateGates()
        {
            for (int i = 0; i < gates.Count; i++)
            {
                var link = regions.Portals[i];
                gates[i].enabled = !Ready(link.A + 1) || !Ready(link.B + 1) ||
                    link.Flag != 0 && !rooms.World.Has(link.Flag);
            }
        }

        internal void Attach(WorldArea area)
        {
            string path = area.gameObject.scene.path;
            if (!loaded.TryAdd(path, area)) throw new InvalidOperationException("区域重复注册：" + path);
            try
            {
                route.Attach(area);
                UpdateGates();
                Physics2D.SyncTransforms();
            }
            catch
            {
                Detach(path);
                throw;
            }
        }

        void Detach(string path)
        {
            var area = loaded[path];
            loaded.Remove(path);
            releaseAt.Remove(path);
            UpdateGates();
            if (area) route.Detach(area);
        }

        Rect View()
        {
            var p = (Vector2)camera.transform.position - rooms.Point(0,0);
            float half = camera.orthographicSize / H + .6f;
            var view = new Rect(Vector2.zero, new Vector2(2 * half * camera.aspect, 2 * half));
            view.center = new Vector2(p.x,-p.y) / H;
            return view;
        }

        internal IEnumerable<string> VisiblePaths()
        {
            var view = View();
            var seen = new HashSet<string>();
            for (int i = 0; i < rooms.Count; i++)
                if (!Ready(i + 1) && rooms.Bounds(i).Overlaps(view) && seen.Add(regions.Paths[i]))
                    yield return regions.Paths[i];
        }

        bool CanLoad(string path) => !loaded.ContainsKey(path) &&
            (!retryAt.TryGetValue(path, out float when) || Time.unscaledTime >= when);

        internal void Tick(bool busy)
        {
            if (stopped) return;
            UpdateGates();
            regions.Demand(rooms.Room - 1, rooms.MapPosition, View(), needed);
            string target = Destination.HasValue ? regions.Paths[Destination.Value - 1] : null;
            if (target != null) needed.Add(target);
            string expired = null;
            foreach (var path in loaded.Keys)
            {
                if (needed.Contains(path) || busy || target != null) releaseAt.Remove(path);
                else if (!releaseAt.TryGetValue(path, out float when)) releaseAt[path] = Time.time + Hold;
                else if (Time.time >= when) expired = path;
            }
            try
            {
                if (releasing != null)
                {
                    if (Time.unscaledTime < retryReleaseAt || !service.ReleaseArea(releasing)) return;
                    releasing = null;
                }
                if (loading == null)
                {
                    if (target != null && CanLoad(target)) loading = target;
                    else foreach (var path in needed)
                        if (CanLoad(path)) { loading = path; break; }
                }
                if (loading != null)
                {
                    var scene = service.PollArea(loading);
                    if (!scene.isLoaded) return;
                    if (needed.Contains(loading)) Attach(WorldArea.Find(scene));
                    else releasing = loading;
                    loading = null;
                }
                else if (expired != null)
                {
                    releasing = expired;
                    Detach(expired);
                    if (service.ReleaseArea(expired)) releasing = null;
                }
            }
            catch (Exception e)
            {
                if (loading != null)
                {
                    releasing = loading;
                    retryAt[loading] = Time.unscaledTime + 1;
                    loading = null;
                }
                else retryReleaseAt = Time.unscaledTime + 1;
                Debug.LogWarning($"区域切换失败，将重试：{releasing} · {e.Message}");
                hud.Tell("邻区暂未就绪，正在重试");
            }
        }

        internal void Stop()
        {
            stopped = true;
            foreach (var path in new List<string>(loaded.Keys)) Detach(path);
        }
    }
}
