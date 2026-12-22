using UnityEngine;
using static SpellPractice.ForestRooms;
using System.Collections.Generic;
using static SpellPractice.ForestUpper;
using static SpellPractice.ForestCity;

namespace SpellPractice
{
    internal sealed class ForestMapTerrain
    {
        readonly ForestRooms rooms;
        readonly Rect[] bounds;
        readonly Rigidbody2D body;
        readonly GameObject bridge, shortcut, folded, rewardDoor, hatch;
        readonly Transform prisonDoor;
        public readonly Rigidbody2D Lift, PathCar, QueenCar, TownCar;
        public Rect Area => terrainBounds;
        public MapTerrain Geometry => terrain;
        public IReadOnlyList<Rect> Platforms => platforms;
        public IReadOnlyList<Rect> Gates => gates;
        readonly List<Rect> climbWalls = new();
        public IReadOnlyList<Rect> ClimbWalls => climbWalls;
        public float OriginY => rooms.Point(0, 0).y;
        MapTerrain terrain;
        Rect terrainBounds;
        readonly List<Rect> platforms = new(), gates = new();

        public ForestMapTerrain(ForestRooms rooms, Rect[] bounds, Rigidbody2D body,
            Rigidbody2D lift, Rigidbody2D pathCar, Rigidbody2D queenCar, Rigidbody2D townCar,
            GameObject bridge, GameObject shortcut, GameObject folded, GameObject rewardDoor,
            GameObject hatch, Transform prisonDoor)
        {
            this.rooms = rooms;
            this.bounds = bounds;
            this.body = body;
            Lift = lift;
            PathCar = pathCar;
            QueenCar = queenCar;
            TownCar = townCar;
            this.bridge = bridge;
            this.shortcut = shortcut;
            this.folded = folded;
            this.rewardDoor = rewardDoor;
            this.hatch = hatch;
            this.prisonDoor = prisonDoor;
        }

        public void Capture(Vector2 playerPoint)
        {
            terrainBounds = bounds[0];
            foreach (var r in bounds)
            {
                terrainBounds.min = Vector2.Min(terrainBounds.min, r.min);
                terrainBounds.max = Vector2.Max(terrainBounds.max, r.max);
            }
            var walls = new List<Rect>();
            var seeds = new List<Vector2> { playerPoint };
            for (int i = 0; i < bounds.Length; i++)
            {
                var start = i < 8 ? ForestRoute.Starts[i] : i < 13 ? UpperStarts[i-8] :
                    i < RockRoute.First-1 ? CityStarts[i-13] : i >= DesertRoute.First-1 ?
                    DesertRoute.Rooms[i+1-DesertRoute.First].start : RockRoute.Rooms[i+1-RockRoute.First].start;
                seeds.Add(start - Vector2.up * .4f);
            }
            platforms.Clear();
            gates.Clear();
            climbWalls.Clear();
            var center = rooms.Point(terrainBounds.center.x,terrainBounds.center.y);
            var origin = rooms.Point(0,0);
            // The simulation pauses while the map is visible. Sample once per open,
            // so switches, bridges and the lift are always in their actual positions.
            foreach (var box in Physics2D.OverlapBoxAll(center, terrainBounds.size * H, 0))
            {
                if (box.isTrigger || box is not BoxCollider2D || box.attachedRigidbody == body) continue;
                if (box.attachedRigidbody && (box.attachedRigidbody == Lift || box.attachedRigidbody == PathCar ||
                    box.attachedRigidbody == QueenCar || box.attachedRigidbody == TownCar)) continue;
                var world = box.bounds;
                var rect = new Rect((world.min.x - origin.x) / H, (origin.y - world.max.y) / H,
                    world.size.x / H, world.size.y / H);
                if (rooms.Rock != null && System.Array.IndexOf(rooms.Rock.Walls,box) >= 0) climbWalls.Add(rect);
                var go = box.gameObject;
                if (rooms.Desert?.IsGate(go) == true || go == rooms.Rock?.Cover || rooms.Rock?.East?.IsGate(go) == true ||
                    go == shortcut || go == folded || go == rewardDoor || go == hatch ||
                    box.transform == prisonDoor || go.name.StartsWith("break ", System.StringComparison.Ordinal))
                    gates.Add(rect);
                else if (box.usedByEffector || go == bridge) platforms.Add(rect);
                else walls.Add(rect);
            }
            terrain = new MapTerrain(bounds, walls, seeds, rooms.RoomAt);
        }

        public static Rect LocatorArea(float w, float h) => new(w - 326,178,280,Mathf.Clamp(h - 566,148,257));

        public Rect LocatorFrame(Rect area)
        {
            float factor = (area.width - 26) / terrainBounds.width;
            return new Rect(area.center - terrainBounds.size * factor * .5f, terrainBounds.size * factor);
        }

        public Vector2 LocatorPosition(Vector2 cursor, float w, float h) =>
            Rect.NormalizedToPoint(terrainBounds,Rect.PointToNormalized(LocatorFrame(LocatorArea(w,h)),cursor));
    }
}
