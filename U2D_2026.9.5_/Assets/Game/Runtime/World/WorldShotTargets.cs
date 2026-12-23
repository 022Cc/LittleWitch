using System.Collections.Generic;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.World
{
    internal sealed class WorldShotTargets
    {
        readonly ForestBridge bridge;
        readonly DesertRoute desert;
        readonly HUDController hud;
        readonly EnemyGroup mobs;
        readonly List<(Transform target, float radius)> shotTargets = new();
        CityBranches branches;
        RockRoute rock;

        internal WorldShotTargets(HUDController hud, EnemyGroup mobs, ForestBridge bridge, DesertRoute desert)
        {
            this.hud = hud;
            this.mobs = mobs;
            this.bridge = bridge;
            this.desert = desert;
        }

        internal void Bind(CityBranches branches, RockRoute rock)
        {
            this.branches = branches;
            this.rock = rock;
            shotTargets.Clear();
        }

        // 每发子弹都重查机关状态，前一发可能已经开门。
        internal List<(Transform target, float radius)> ShotTargets()
        {
            shotTargets.Clear();
            if (bridge.BridgeTarget is Transform lever) shotTargets.Add((lever, .35f * H));
            if (bridge.ShortcutTarget is Transform panel) shotTargets.Add((panel, .35f * H));
            if (branches?.RewardTarget is Transform reward) shotTargets.Add((reward, .35f * H));
            if (rock?.Target is Transform latch) shotTargets.Add((latch, .35f * H));
            if (desert?.Target is Transform well) shotTargets.Add((well, .35f * H));
            foreach (var enemy in mobs.Enemies) if (mobs.CanTarget(enemy)) shotTargets.Add((enemy, .30f * H));
            return shotTargets;
        }

        internal void HitTarget(Transform hit, int facing)
        {
            if (bridge.Hit(hit)) return;
            if (hit == branches?.RewardTarget)
            {
                branches.SetRewardDoor(true);
                hud.Tell("左边的门打开了    进去拿奖励");
            }
            else if (hit == rock?.Target) rock.ReleaseEast();
            else if (hit == desert?.Target) desert.OpenWell();
            else if (mobs != null) mobs.TryHit(hit, mobs.FirstDamage, facing);
        }
    }
}
