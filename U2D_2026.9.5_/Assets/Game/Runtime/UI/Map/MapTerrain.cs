using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittleWitch.Game.UI.Map
{
    // The map uses game coordinates (one standing height per unit, Y down).
    // Only split space where a wall or room starts or ends. No screen-sized bitmap.
    internal sealed class MapTerrain
    {
        internal readonly List<(Rect rect, int room)> Passages = new();
        internal readonly List<(Rect rect, int room, bool floor)> Edges = new();

        // Neighbouring prefabs can have slightly different floating-point boundaries.
        static float Snap(float value) => Mathf.Round(value * 100) / 100;

        internal MapTerrain(Rect[] rooms, List<Rect> walls, List<Vector2> seeds, Func<Vector2, int> roomAt)
        {
            var xs = new SortedSet<float>();
            var ys = new SortedSet<float>();
            void AddBounds(Rect r)
            {
                xs.Add(Snap(r.xMin));
                xs.Add(Snap(r.xMax));
                ys.Add(Snap(r.yMin));
                ys.Add(Snap(r.yMax));
            }
            foreach (var room in rooms) AddBounds(room);
            foreach (var wall in walls) AddBounds(wall);
            var x = new List<float>(xs);
            var y = new List<float>(ys);
            int w = x.Count - 1, h = y.Count - 1;
            var blocked = new bool[w,h];
            foreach (var wall in walls)
            {
                int right = x.BinarySearch(Snap(wall.xMax)), bottom = y.BinarySearch(Snap(wall.yMax));
                int top = y.BinarySearch(Snap(wall.yMin));
                for (int i = x.BinarySearch(Snap(wall.xMin)); i < right; i++)
                    for (int j = top; j < bottom; j++) blocked[i,j] = true;
            }

            // Exclude sealed pockets between solid colliders. A seed in each room also
            // keeps the other side of a closed route visible, without claiming reachability.
            var cells = new int[w,h];
            var pending = new Queue<(int, int)>();
            void Visit(int i, int j)
            {
                if (i < 0 || j < 0 || i >= w || j >= h || blocked[i,j]) return;
                blocked[i,j] = true;
                var p = new Vector2((x[i] + x[i+1]) / 2, (y[j] + y[j+1]) / 2);
                int room = roomAt(p);
                if (room <= 0) return;
                cells[i,j] = room;
                pending.Enqueue((i,j));
            }
            static int Interval(List<float> axis, float pos)
            {
                int i = axis.BinarySearch(pos);
                return i < 0 ? ~i - 1 : i;
            }
            foreach (var p in seeds) Visit(Interval(x, p.x), Interval(y, p.y));
            while (pending.Count != 0)
            {
                var (i,j) = pending.Dequeue();
                Visit(i-1,j);
                Visit(i+1,j);
                Visit(i,j-1);
                Visit(i,j+1);
            }

            // Join neighbouring runs. Only air/rock boundaries get outlines, never room seams.
            var previous = new int[w];
            void Fill(int from, int to, int row, int room)
            {
                int index = previous[from] - 1;
                if (index >= 0)
                {
                    var last = Passages[index];
                    if (last.room == room && last.rect.yMax == y[row] && last.rect.xMax == x[to])
                    {
                        last.rect.yMax = y[row+1];
                        Passages[index] = last;
                        return;
                    }
                }
                Passages.Add((Rect.MinMaxRect(x[from],y[row],x[to],y[row+1]),room));
                previous[from] = Passages.Count;
            }

            for (int j = 0; j <= h; j++)
            {
                int start = 0, fill = 0, edge = 0, edgeStart = 0;
                for (int i = 0; i <= w; i++)
                {
                    int below = j < h && i < w ? cells[i,j] : 0;
                    int above = j > 0 && i < w ? cells[i,j-1] : 0;
                    if (fill != below)
                    {
                        if (fill != 0) Fill(start,i,j,fill);
                        start = i;
                        fill = below;
                    }
                    int line = below == 0 ? above : above == 0 ? -below : 0;
                    if (edge == line) continue;
                    if (edge != 0) Edges.Add((Rect.MinMaxRect(x[edgeStart],y[j],x[i],y[j]), Math.Abs(edge), edge > 0));
                    edgeStart = i;
                    edge = line;
                }
            }
            for (int i = 0; i <= w; i++)
            {
                int start = 0, edge = 0;
                for (int j = 0; j <= h; j++)
                {
                    int left = i > 0 && j < h ? cells[i-1,j] : 0;
                    int right = i < w && j < h ? cells[i,j] : 0;
                    int line = left == 0 || right == 0 ? left + right : 0;
                    if (edge == line) continue;
                    if (edge != 0) Edges.Add((Rect.MinMaxRect(x[i],y[start],x[i],y[j]), edge, false));
                    start = j;
                    edge = line;
                }
            }
        }
    }
}
