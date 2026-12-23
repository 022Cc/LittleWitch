using System;
using System.Collections.Generic;
using LittleWitch.Game.Data.Model;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;

namespace LittleWitch.Game.World
{
    // 小地图只需要矩形数据。机关按存档标记筛选，绝不为查看地图加载物理场景。
    [Serializable]
    internal sealed class WorldTerrain
    {
        internal enum Kind { Wall, Platform, Climb, Gate, Prison, Cover }

        [Serializable]
        internal struct Shape
        {
            public Rect rect;
            public Kind kind;
            public Flag flag;
            public bool whenSet;
        }

        public List<Shape> shapes = new();

        internal void Capture(ModelWorld progress, bool learned, List<Rect> walls, List<Rect> climb,
            List<Rect> platforms, List<Rect> gates)
        {
            foreach (var s in shapes)
            {
                if (s.flag != 0 && progress.Has(s.flag) != s.whenSet) continue;
                switch (s.kind)
                {
                    case Kind.Prison:
                        bool east = progress.Has(Flag.C03EastChain), west = progress.Has(Flag.C03WestChain);
                        if (east && west) continue;
                        var door = s.rect;
                        if (east || west) door.y -= .46f;
                        gates.Add(door);
                        break;
                    case Kind.Cover: if (!learned) gates.Add(s.rect); break;
                    case Kind.Gate: gates.Add(s.rect); break;
                    case Kind.Platform: platforms.Add(s.rect); break;
                    case Kind.Climb: climb.Add(s.rect); walls.Add(s.rect); break;
                    default: walls.Add(s.rect); break;
                }
            }
        }
    }
}
