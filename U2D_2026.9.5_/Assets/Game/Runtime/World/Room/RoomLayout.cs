using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LittleWitch.Game.World.Room
{
    // WorldRooms.csv uses room numbers, not the order in which rooms were built.
    internal sealed class RoomLayout
    {
        internal sealed class Cell
        {
            internal string Id, Region, Name;
            internal Rect Area;
            internal int SceneIndex = -1;
            internal bool Built => SceneIndex >= 0;
            internal Color Color;
            internal readonly List<Exit> Exits = new();
        }

        internal sealed class Exit
        {
            internal Cell From, To;
            internal int Side;
            internal string Requirement;
            internal Vector2 Center;
        }

        internal readonly List<Cell> Rooms = new();
        internal readonly List<Exit> Doors = new();
        internal readonly List<Cell> Regions = new();
        internal readonly Cell[] SceneRooms;
        internal Vector2 Size { get; private set; }

        static Color ColorFor(char region) => region switch
        {
            'F' => new Color32(96, 219, 166, 255),
            'C' => new Color32(114, 183, 255, 255),
            'D' => new Color32(244, 192, 104, 255),
            'R' => new Color32(194, 164, 237, 255),
            'A' => new Color32(105, 215, 229, 255),
            'W' => new Color32(123, 144, 254, 255),
            'L' => new Color32(253, 132, 105, 255),
            _ => new Color32(237, 131, 185, 255)
        };

        internal RoomLayout(string csv, string[] sceneIds)
        {
            var lookup = new Dictionary<string, Cell>();
            var regions = new HashSet<string>();
            var records = new List<string[]>();
            using var reader = new StringReader(csv);
            reader.ReadLine();
            while (reader.ReadLine() is string line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                // The design export is a fixed 13-column sheet without embedded commas.
                var cols = line.Split(',');
                if (cols.Length != 13) throw new FormatException("WorldRooms.csv  " + cols[0]);
                var cell = new Cell
                {
                    Id = cols[0], Region = cols[1], Name = cols[2], Color = ColorFor(cols[0][0]),
                    Area = new Rect(int.Parse(cols[4]), int.Parse(cols[5]), int.Parse(cols[6]), int.Parse(cols[7]))
                };
                Rooms.Add(cell);
                lookup.Add(cell.Id, cell);
                if (regions.Add(cell.Region)) Regions.Add(cell);
                Size = Vector2.Max(Size, cell.Area.max);
                records.Add(cols);
            }

            SceneRooms = new Cell[sceneIds.Length];
            for (int i = 0; i < sceneIds.Length; i++)
            {
                if (!lookup.TryGetValue(sceneIds[i], out var room) || room.Built)
                    throw new FormatException("实装房号缺失或重复：" + sceneIds[i]);
                SceneRooms[i] = room;
                SceneRooms[i].SceneIndex = i;
            }
            foreach (var cols in records)
            {
                var cell = lookup[cols[0]];
                for (int side = 0; side < 4; side++)
                {
                    foreach (var part in cols[9 + side].Split('/', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var spec = part.Trim().TrimEnd('〕').Split('〔');
                        var other = lookup[spec[0]];
                        string condition = spec.Length > 1 ? spec[1] : "";
                        if (condition.StartsWith("跨区")) condition = condition.Substring(condition.IndexOf(' ') + 1);
                        if (condition == "普通通路") condition = "";
                        // A long room can have two doors on the same side. Center each on its own shared edge.
                        var a = cell.Area;
                        var b = other.Area;
                        var center = (Vector2.Max(a.min, b.min) + Vector2.Min(a.max, b.max)) * .5f;
                        var exit = new Exit { From = cell, To = other, Side = side, Requirement = condition, Center = center };
                        cell.Exits.Add(exit);
                        if (side == 1 || side == 3) Doors.Add(exit);
                    }
                }
            }
        }
    }
}
