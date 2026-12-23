using System;
using System.Collections.Generic;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.World.Room;
using UnityEngine;

namespace LittleWitch.Game.World.Streaming
{
    // CSV 的格子坐标用于地图显示。运行时只取其归属、连接和条件，用实景矩形确定交界。
    internal sealed class StreamingRegions
    {
        internal sealed class Portal
        {
            internal int A, B;
            internal Rect Edge;
            internal ModelWorld.Flag Flag;
        }

        internal readonly RoomLayout Layout;
        internal readonly string[] Paths;
        internal readonly Dictionary<string, List<int>> Indices = new();
        internal readonly List<Portal> Portals = new();
        readonly Rect[] bounds;

        internal StreamingRegions(RoomLayout layout, Rect[] bounds, string world,
            ConfigScene.Region[] regions, ConfigScene.Lock[] locks)
        {
            Layout = layout;
            this.bounds = bounds;
            if (layout.SceneRooms.Length != bounds.Length || bounds.Length == 0)
                throw new FormatException("World 实装房号与边界数量不符");
            var mapping = new Dictionary<string, string>();
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { world };
            foreach (var row in regions)
            {
                string path = ConfigScene.Validate(row.path);
                if (path == null || !unique.Add(path) || string.IsNullOrWhiteSpace(row.region) ||
                    !mapping.TryAdd(row.region, path)) throw new FormatException($"区域配置错误或重复：{row.region} {row.path}");
                Indices.Add(path, new List<int>());
            }
            var requirements = new Dictionary<string, ModelWorld.Flag>();
            foreach (var row in locks)
                if (string.IsNullOrWhiteSpace(row.requirement) || !Enum.IsDefined(typeof(ModelWorld.Flag), row.flag) ||
                    !requirements.TryAdd(row.requirement, row.flag)) throw new FormatException("无效通行条件：" + row.requirement);
            Paths = new string[bounds.Length];
            foreach (var room in layout.SceneRooms)
            {
                int i = room.SceneIndex;
                if (!mapping.TryGetValue(room.Region, out Paths[i]) || !(bounds[i].width > 0 && bounds[i].height > 0))
                    throw new FormatException("区域未配置或边界错误：" + room.Id);
                Indices[Paths[i]].Add(i);
            }
            foreach (var pair in Indices)
                if (pair.Value.Count == 0) throw new FormatException("区域没有实装房间：" + pair.Key);
            foreach (var room in layout.SceneRooms)
            foreach (var exit in room.Exits)
            {
                var target = exit.To;
                if (!target.Built || target.Region == room.Region) continue;
                if (target.Exits.FindAll(e => e.To == room && e.Side == (exit.Side ^ 1) &&
                    e.Requirement == exit.Requirement).Count != 1)
                    throw new FormatException($"跨区出口不对称：{room.Id} {target.Id}");
                if (exit.Side != 1 && exit.Side != 3) continue;
                var portal = new Portal { A = room.SceneIndex, B = target.SceneIndex };
                if (exit.Requirement != "" && !requirements.TryGetValue(exit.Requirement, out portal.Flag))
                    throw new FormatException("未配置通行条件：" + exit.Requirement);
                Rect a = bounds[portal.A], b = bounds[portal.B];
                bool right = exit.Side == 1;
                float edge = right ? a.xMax : a.yMax;
                float lo = right ? Math.Max(a.yMin,b.yMin) : Math.Max(a.xMin,b.xMin);
                float hi = right ? Math.Min(a.yMax,b.yMax) : Math.Min(a.xMax,b.xMax);
                if (hi <= lo || Math.Abs(edge - (right ? b.xMin : b.yMin)) > .01f)
                    throw new FormatException($"跨区边界不相接：{room.Id} {target.Id}");
                portal.Edge = right ? new Rect(edge - .07f, lo, .14f, hi-lo) : new Rect(lo, edge - .07f, hi-lo, .14f);
                Portals.Add(portal);
            }
        }

        internal int Index(string id)
        {
            foreach (var room in Layout.SceneRooms) if (room.Id == id) return room.SceneIndex;
            throw new FormatException("检查点房间未实装：" + id);
        }

        internal void Demand(int index, Vector2 p, Rect view, HashSet<string> result)
        {
            result.Clear();
            result.Add(Paths[index]);
            for (int i = 0; i < bounds.Length; i++)
                if (bounds[i].Overlaps(view)) result.Add(Paths[i]);
            // 视野以外保留冲刺、8H 射程和加载余量。锁未打开时也先准备另一侧。
            float reach = Math.Max(15, view.width * .5f + 7);
            foreach (var link in Portals)
            {
                if (Paths[index] != Paths[link.A] && Paths[index] != Paths[link.B]) continue;
                var edge = link.Edge;
                if (index != link.A && index != link.B &&
                    (p.x < edge.xMin - reach || p.x > edge.xMax + reach ||
                    p.y < edge.yMin - 10 || p.y > edge.yMax + 10)) continue;
                result.Add(Paths[link.A]);
                result.Add(Paths[link.B]);
            }
        }
    }
}
