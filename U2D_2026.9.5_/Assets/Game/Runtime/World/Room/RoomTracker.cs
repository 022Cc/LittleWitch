using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using UnityEngine;

namespace LittleWitch.Game.World.Room
{
    internal sealed class RoomTracker
    {
        public const float H = PlayerController.H;
        const float Origin = 36f;
        readonly Vector2 worldShift;
        readonly Rect[] bounds;
        readonly bool branches;
        readonly PlayerController player;
        readonly string[] ids;
        readonly ModelWorld world;
        public int Room { get; private set; }
        public int Count => bounds.Length;
        internal ModelWorld World => world;
        internal System.Func<int, bool> Ready;
        public Rect Bounds(int i) => bounds[i];

        // 返回全图左右外沿的 Unity 世界坐标，区域装卸不改变范围。
        public (float left, float right) WorldEdges()
        {
            float left = bounds[0].xMin, right = bounds[0].xMax;
            for (int i=1;i<bounds.Length;i++)
            {
                left = Mathf.Min(left,bounds[i].xMin);
                right = Mathf.Max(right,bounds[i].xMax);
            }
            return (Point(left,0).x,Point(right,0).x);
        }

        public RoomTracker(Vector2 shift, Rect[] bounds, bool branches, PlayerController player, ModelWorld world, RoomLayout layout = null)
        {
            this.bounds = bounds;
            this.branches = branches;
            this.player = player;
            this.world = world;
            ids = new string[bounds.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = layout?.SceneRooms[i].Id ?? RoomId(i + 1);
            Layout = layout;
            worldShift = shift;
        }

        internal RoomLayout Layout { get; }
        public string Id(int room) => ids[room - 1];
        public bool Contains(string id) => System.Array.IndexOf(ids, id) >= 0;
        public bool Visited(int room) => room > 0 && room <= Count && world.Visited(ids[room - 1]);
        public int VisitCount
        {
            get
            {
                int count = 0;
                foreach (var id in ids) if (world.Visited(id)) count++;
                return count;
            }
        }

        public static string RoomId(int id) => id >= DesertRoute.First ? DesertRoute.Rooms[id-DesertRoute.First].id :
            id >= RockRoute.First ? RockRoute.Rooms[id-RockRoute.First].id :
            id <= 16 ? $"F{id:00}" : $"C{id - 16:00}";
        public Vector2 Point(float x, float y) => new Vector2(x * H, (Origin - y) * H) + worldShift;
        public Vector2 Feet(float x, float y) => Point(x, y) + Vector2.up * (PlayerController.FootOffset + 0.024f);
        public Vector2 ToMap(Vector2 point) => new((point.x - worldShift.x) / H, Origin - (point.y - worldShift.y) / H);
        public Vector2 PlayerFeet => player.Position - Vector2.up * PlayerController.FootOffset;
        public Vector2 MapPosition => ToMap(PlayerFeet);

        public int RoomAt(Vector2 p)
        {
            // C04 begins underneath the two thinned floor blocks at the east end of C02.
            if (branches && p.x >= 139.6f && p.x < 146 && p.y >= (p.x < 141.5f ? 19.82f : 18.80f) && p.y < 21.94f)
                return 20;
            for (int i = 0; i < bounds.Length; i++)
                if (bounds[i].Contains(p)) return i + 1;
            return 0;
        }

        public void UpdateRoom()
        {
            int room = RoomAt(MapPosition);
            if (room <= 0 || (room == Room && Visited(room)) || Ready?.Invoke(room) == false) return;
            Room = room;
            world.Visit(ids[room - 1]);
        }
    }
}
