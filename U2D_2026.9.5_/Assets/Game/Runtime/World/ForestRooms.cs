using UnityEngine;
using LittleWitch.Game.Model;

namespace SpellPractice
{
    internal sealed class ForestRooms
    {
        public const float H = SpellPracticePlayer.H;
        const float Origin = 36f;
        readonly Vector2 worldShift;
        readonly Rect[] bounds;
        readonly bool branches;
        readonly SpellPracticePlayer player;
        readonly string[] ids;
        readonly ModelWorld world;
        public int Room { get; private set; }
        public int Count => bounds.Length;
        public RockRoute Rock { get; set; }
        public DesertRoute Desert { get; set; }
        public Rect Bounds(int i) => bounds[i];

        public ForestRooms(Vector2 shift, Rect[] bounds, bool branches, SpellPracticePlayer player, ModelWorld world)
        {
            this.bounds = bounds;
            this.branches = branches;
            this.player = player;
            this.world = world;
            ids = new string[bounds.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = RoomId(i + 1);
            worldShift = shift;
        }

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
        public Vector2 Feet(float x, float y) => Point(x, y) + Vector2.up * (SpellPracticePlayer.FootOffset + 0.024f);
        public Vector2 MapPosition => new Vector2((player.Position.x - worldShift.x) / H, Origin - (player.Position.y - worldShift.y - SpellPracticePlayer.FootOffset) / H);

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
            if (room <= 0 || (room == Room && Visited(room))) return;
            Room = room;
            world.Visit(ids[room - 1]);
        }

        public static float GapLead(float x, float start, float full, float landing)
        {
            float approaching = Mathf.InverseLerp(start, full, x);
            float leaving = Mathf.InverseLerp(landing, landing + 3f, x);
            return 1.7f * approaching * (1f - leaving);
        }
    }
}
