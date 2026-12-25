using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;
using System.Collections.Generic;
using static LittleWitch.Game.World.Region.Forest.ForestUpper;
using static LittleWitch.Game.World.Region.City.CityController;

namespace LittleWitch.Game.UI.Map
{
    internal sealed class MapTerrainSource
    {
        readonly RoomTracker rooms;
        readonly WorldAreas areas;
        readonly Rect[] bounds;
        WorldAreaData forest, town;
        WorldTerrain atlas;
        public Rigidbody2D Lift => forest ? forest.lift : null;
        public Rigidbody2D PathCar => forest ? forest.pathCar : null;
        public Rigidbody2D QueenCar => forest ? forest.queenCar : null;
        public float QueenTop => areas.Upper?.StageFloor ?? QueenFloor;
        public Rigidbody2D TownCar => town ? town.townCar : null;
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

        public MapTerrainSource(RoomTracker rooms, WorldAreas areas, Rect[] bounds)
        {
            this.rooms = rooms;
            this.areas = areas;
            this.bounds = bounds;
        }

        internal void Attach(WorldAreaData area)
        {
            if (area.pickup) forest = area;
            if (area.townCar) town = area;
        }

        internal void Detach(WorldArea area)
        {
            if (forest == area) forest = null;
            if (town == area) town = null;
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
                var start = i >= DesertRoute.Bottom ? bounds[i].center : i < 8 ? WorldController.Starts[i] : i < 13 ? UpperStarts[i-8] :
                    i < RockRoute.First-1 ? CityStarts[i-13] : i >= DesertRoute.First-1 ?
                    DesertRoute.Rooms[i+1-DesertRoute.First].start : RockRoute.Rooms[i+1-RockRoute.First].start;
                if (i == 12) start.y = QueenTop;
                seeds.Add(start - Vector2.up * .4f);
            }
            platforms.Clear();
            gates.Clear();
            climbWalls.Clear();
            if (areas.Desert != null)
            {
                atlas ??= JsonUtility.FromJson<WorldTerrain>(Resources.Load<TextAsset>("Config/Scene/Terrain").text);
                atlas.Capture(rooms.World, LittleWitch.Game.Core.CoreEntry.Current.Session.Player.WallJump,
                    walls, climbWalls, platforms, gates);
            }
            else CaptureLegacy(walls);
            terrain = new MapTerrain(bounds, walls, seeds, rooms.RoomAt);
        }

        void CaptureLegacy(List<Rect> walls)
        {
            var center = rooms.Point(terrainBounds.center.x,terrainBounds.center.y);
            var origin = rooms.Point(0,0);
            // The simulation pauses while the map is visible. Sample once per open,
            // so switches, bridges and the lift are always in their actual positions.
            foreach (var box in Physics2D.OverlapBoxAll(center, terrainBounds.size * H, 0))
            {
                if (box.gameObject.scene != forest.gameObject.scene || box.isTrigger || box is not BoxCollider2D ||
                    box.TryGetComponent<PlayerController>(out _)) continue;
                if (box.attachedRigidbody && (box.attachedRigidbody == Lift || box.attachedRigidbody == PathCar ||
                    box.attachedRigidbody == QueenCar || box.attachedRigidbody == TownCar)) continue;
                var world = box.bounds;
                var rect = new Rect((world.min.x - origin.x) / H, (origin.y - world.max.y) / H,
                    world.size.x / H, world.size.y / H);
                if (areas.Rock != null && System.Array.IndexOf(areas.Rock.Walls,box) >= 0) climbWalls.Add(rect);
                var go = box.gameObject;
                if (areas.Desert?.IsGate(go) == true || go == areas.Rock?.Cover || areas.Rock?.East?.IsGate(go) == true ||
                    go == forest.ForestGates.shortcut || go == forest.ForestGates.folded || go == forest.rewardDoor || go == forest.hatch ||
                    box.transform == forest.prisonDoor || go.name.StartsWith("break ", System.StringComparison.Ordinal))
                    gates.Add(rect);
                else if (box.usedByEffector || go == forest.ForestGates.bridge) platforms.Add(rect);
                else walls.Add(rect);
            }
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
