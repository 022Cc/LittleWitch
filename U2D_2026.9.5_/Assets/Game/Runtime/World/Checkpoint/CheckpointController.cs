using System.Collections.Generic;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.World.Checkpoint
{
    internal sealed class CheckpointController
    {
        readonly ModelCheckpoint point;
        readonly PlayerVitals vitals;
        public Vector2 Position => point.Position;

        readonly Dictionary<string, (string room, CheckpointSite site)> sites = new();

        // 菜单读档时还没有场景。旧短地图沿用原坐标，正式地图在区域装配后按 ID 校准。
        static readonly Vector2 LegacyRest = new(28.6f, 10.4f);

        internal static bool TryPosition(string id, out Vector2 position)
        {
            switch (id)
            {
                case "F01.Spawn": position = WorldController.Starts[0]; return true;
                case "F02.Rest": position = LegacyRest; return true;
                case "F06.Dash": position = new Vector2(8.35f, 18.7f); return true;
                case "F12.Rest": position = ForestUpper.Rest; return true;
                case "F14.Companion": position = CityController.CityStarts[0]; return true;
                case "C03.Rest": position = CityController.TownSave; return true;
                case "R01.Rest": position = RockRoute.Save; return true;
                case "R20.Skill": position = RockRoute.Skill; return true;
                case "D01.Rest": position = DesertRoute.Save; return true;
                case "D21.Slam": position = DesertRoute.Skill; return true;
                default: position = default; return false;
            }
        }

        public CheckpointController(ModelCheckpoint point, PlayerVitals vitals)
        {
            this.point = point;
            this.vitals = vitals;
        }

        internal void Attach(Scene scene, RoomTracker rooms)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var site in root.GetComponentsInChildren<CheckpointSite>())
            {
                if (!site.enabled) continue;
                int room = rooms.RoomAt(rooms.ToMap(site.restPoint.position));
                if (room == 0 || !CheckpointSite.ValidId(site.stableId) ||
                    rooms.RoomAt(rooms.ToMap(site.respawnPoint.position)) != room)
                {
                    Debug.LogWarning("巫阵 ID 无效或落点不在同一房间，已忽略。", site);
                    continue;
                }
                string name = rooms.Id(room);
                string id = name + "." + site.PointId(name);
                if (!sites.TryAdd(id, (name, site)))
                    Debug.LogWarning($"巫阵 ID 重复，已忽略副本：{id}", site);
            }
        }

        internal void Detach(Scene scene)
        {
            foreach (string id in new List<string>(sites.Keys))
                if (!sites[id].site || sites[id].site.gameObject.scene == scene) sites.Remove(id);
        }

        internal void Align(RoomTracker rooms)
        {
            if (sites.TryGetValue(point.Id, out var entry) && entry.site && entry.site.isActiveAndEnabled)
            {
                Set(entry.room, entry.site.PointId(entry.room), rooms.ToMap(entry.site.respawnPoint.position));
                entry.site.Arrive();
            }
            else if (point.Id.Contains("." + CheckpointSite.Prefix))
                throw new System.InvalidOperationException($"找不到存档中的巫阵：{point.Id}");
        }

        internal bool EnterSite(RoomTracker rooms, Vector2 feet)
        {
            foreach (var (room, site) in sites.Values)
            {
                if (!site || !site.Entered(feet)) continue;
                Set(room, site.PointId(room), rooms.ToMap(site.respawnPoint.position), true);
                if (room == "F02") rooms.World.Set(ModelWorld.Flag.F02Saved);
                return true;
            }
            return false;
        }

        // 未拆区的历史试玩场景没有巫阵实例。
        internal bool EnterLegacyRest(RoomTracker rooms, float x)
        {
            if (rooms.Room != 2 || rooms.World.Has(ModelWorld.Flag.F02Saved) || x < 27.65f || x > 29.6f) return false;
            rooms.World.Set(ModelWorld.Flag.F02Saved);
            Set("F02", "Rest", LegacyRest, true);
            return true;
        }

        public void Set(string room, string id, Vector2 position, bool heal = false)
        {
            point.Set(room, id, position);
            if (heal) vitals.Heal();
        }

        public void Trial(int room, Vector2 position) => Set(RoomTracker.RoomId(room), "Trial", position);
    }
}
