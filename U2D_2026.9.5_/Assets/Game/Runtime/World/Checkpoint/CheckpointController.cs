using System.Collections.Generic;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Interaction;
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
                case "F06.Dash": position = new Vector2(9.65f, 18.7f); return true;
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
            }
            else if (point.Id.Contains("." + CheckpointSite.Prefix))
                throw new System.InvalidOperationException($"找不到存档中的巫阵：{point.Id}");
        }

        internal enum Interaction { None, Prompt, Rested }

        // 调试 HUD 继续报告在范围内；场景提示只接受玩家当前可以使用的点。
        internal bool Collect(InteractionController choices, RoomTracker rooms, int room, Vector2 p, bool canRest)
        {
            if (room <= 0) return false;
            bool nearby = false;
            foreach (var (name, site) in sites.Values)
            {
                if (name != rooms.Id(room) || !site || !site.Contains(rooms.PlayerFeet)) continue;
                nearby = true;
                if (canRest)
                    choices.Offer(new InteractionOption(site, room, site.restPoint.position, site.PromptAnchor, "休息"));
            }
            if (!Legacy(rooms, room, p, out var rest)) return nearby;
            var point = rooms.Point(rest.x, rest.y);
            choices.Offer(new InteractionOption(this, room, point, point + Vector2.up * (1.5f * RoomTracker.H), "休息"), canRest);
            return true;
        }

        static bool Legacy(RoomTracker rooms, int room, Vector2 p, out Vector2 rest)
        {
            // 沿用各区原有范围。正式地图的 F02 只认巫阵碰撞盒。
            switch (room)
            {
                case 2 when rooms.Layout == null && p.x >= 27.65f && p.x <= 29.6f:
                    rest = LegacyRest;
                    break;
                case 12 when Mathf.Abs(p.x - ForestUpper.Rest.x) < .76f && Mathf.Abs(p.y - ForestUpper.Rest.y) < .95f:
                    rest = ForestUpper.Rest;
                    break;
                case 19 when rooms.World.Has(ModelWorld.Flag.F13Queen) &&
                    Mathf.Abs(p.x - CityController.TownSave.x) < .8f && Mathf.Abs(p.y - CityController.TownSave.y) < .85f:
                    rest = CityController.TownSave;
                    break;
                case RockRoute.First when rooms.World.Has(ModelWorld.Flag.F13Queen) &&
                    Mathf.Abs(p.x - RockRoute.Save.x) < .82f && p.y > 11.25f:
                    rest = RockRoute.Save;
                    break;
                case DesertRoute.First when (p - DesertRoute.Save).sqrMagnitude < .64f:
                    rest = DesertRoute.Save;
                    break;
                default: rest = default; return false;
            }
            return true;
        }

        // 入座后只能向开始时选中的实例提交。已销毁的 Unity 对象不能回退到旧点。
        internal Interaction Interact(RoomTracker rooms, int room, Vector2 p, bool commit, CheckpointSite site = null)
        {
            if (!ReferenceEquals(site, null))
            {
                if (!site || room <= 0 || !site.Contains(rooms.PlayerFeet)) return Interaction.None;
                string name = rooms.Id(room);
                string id = site.PointId(name);
                if (!sites.TryGetValue(name + "." + id, out var registered) ||
                    !ReferenceEquals(registered.site, site)) return Interaction.None;
                if (!commit) return Interaction.Prompt;
                site.Light();
                Set(name, id, rooms.ToMap(site.respawnPoint.position), true);
                if (name == "F02") rooms.World.Set(ModelWorld.Flag.F02Saved);
                return Interaction.Rested;
            }
            if (!Legacy(rooms, room, p, out var rest)) return Interaction.None;
            if (!commit) return Interaction.Prompt;
            Set(rooms.Id(room), "Rest", rest, true);
            if (room == 2) rooms.World.Set(ModelWorld.Flag.F02Saved);
            if (room == 12) rooms.World.Set(ModelWorld.Flag.F12Rested);
            if (room == 19) rooms.World.Set(ModelWorld.Flag.C03Saved);
            return Interaction.Rested;
        }

        public void Set(string room, string id, Vector2 position, bool heal = false)
        {
            point.Set(room, id, position);
            if (heal) vitals.Heal();
        }

        public void Trial(int room, Vector2 position) => Set(RoomTracker.RoomId(room), "Trial", position);
    }
}
