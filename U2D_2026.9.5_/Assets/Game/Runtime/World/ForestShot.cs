using UnityEngine;
using LittleWitch.Game.Model;
using static LittleWitch.Game.Model.ModelWorld;
using static SpellPractice.ForestRooms;
using static SpellPractice.ForestOverlay;
using System.Collections.Generic;
using LittleWitch.Game.Companions;
using LittleWitch.Game.Config;

namespace SpellPractice
{
    internal sealed class ForestShot
    {
        readonly Transform[] enemies;
        readonly Transform bridgeSwitch, shortcutSwitch;
        readonly GameObject folded, bridge, shortcut;
        readonly ForestBranches branches;
        readonly RockRoute rock;
        readonly DesertRoute desert;
        readonly System.Action releaseEast;
        readonly ForestHud hud;
        readonly ForestEnemies mobs;
        public CompanionsParty Companion { get; }
        readonly ModelWorld world;
        public bool BridgeOpen => world.Has(Flag.F14Bridge);
        public bool ShortcutOpen => world.Has(Flag.F16Shortcut);
        readonly List<(Transform target, float radius)> shotTargets = new();

        public ForestShot(SpellPracticePlayer player, Camera camera, ForestHud hud, Sprite blockSprite,
            Transform[] enemies, Transform bridgeSwitch, GameObject bridge, GameObject folded,
            Transform shortcutSwitch, GameObject shortcut, ForestBranches branches, RockRoute rock,
            System.Action releaseEast, ModelWorld world, DesertRoute desert, ForestEnemies mobs)
        {
            this.hud = hud;
            this.world = world;
            this.mobs = mobs;
            this.enemies = enemies;
            this.bridgeSwitch = bridgeSwitch;
            this.bridge = bridge;
            this.folded = folded;
            this.shortcutSwitch = shortcutSwitch;
            this.shortcut = shortcut;
            this.branches = branches;
            this.rock = rock;
            this.desert = desert;
            this.releaseEast = releaseEast;
            var settings = ConfigCompanion.Load(out var art);
            var view = CompanionsView.Create(bridgeSwitch.parent, art);
            var space = new CompanionsSpace(player);
            var wall = new CompanionsRock(view, world);
            var ranged = new RangedCompanion(player, camera, hud, ShotTargets, HitTarget, view, space, settings);
            var heavy = new CompanionsHeavy(player, hud, enemies, mobs, space, wall, view, settings);
            Companion = new CompanionsParty(player, hud, ranged, heavy, wall);
        }

        public void ApplyProgress()
        {
            ShowBridge(BridgeOpen);
            ShowShortcut(ShortcutOpen);
        }

        public void SetBridge(bool open)
        {
            world.Set(Flag.F14Bridge, open);
            ShowBridge(open);
        }

        void ShowBridge(bool open)
        {
            folded.SetActive(!open);
            bridge.SetActive(open);
            bridgeSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        void ShowShortcut(bool open)
        {
            shortcut.SetActive(!open);
            shortcutSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        // 每发子弹都重查机关状态，前一发可能已经开门。
        List<(Transform target, float radius)> ShotTargets()
        {
            shotTargets.Clear();
            if (!BridgeOpen) shotTargets.Add((bridgeSwitch, .35f * H));
            if (!ShortcutOpen) shotTargets.Add((shortcutSwitch, .35f * H));
            if (branches?.RewardTarget is Transform reward) shotTargets.Add((reward, .35f * H));
            if (rock?.Target is Transform latch) shotTargets.Add((latch, .35f * H));
            if (desert?.Target is Transform well) shotTargets.Add((well, .35f * H));
            foreach (var enemy in enemies) if (mobs.CanTarget(enemy)) shotTargets.Add((enemy, .30f * H));
            return shotTargets;
        }

        void HitTarget(Transform hit, int facing)
        {
            if (hit == bridgeSwitch)
            {
                SetBridge(true);
                hud.Tell("吊桥已放下    向右进入枯水城");
            }
            else if (hit == shortcutSwitch)
            {
                world.Set(Flag.F16Shortcut);
                ShowShortcut(true);
                hud.Tell("近路已打开    从下面走回 F04");
            }
            else if (hit == branches?.RewardTarget)
            {
                branches.SetRewardDoor(true);
                hud.Tell("左边的门打开了    进去拿奖励");
            }
            else if (hit == rock?.Target) releaseEast();
            else if (hit == desert?.Target) desert.OpenWell();
            else mobs.TryHit(hit, mobs.FirstDamage, facing);
        }
    }
}
