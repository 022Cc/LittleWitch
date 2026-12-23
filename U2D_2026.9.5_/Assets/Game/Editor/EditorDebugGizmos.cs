using System.Collections.Generic;
using System.Reflection;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Practice;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    internal static class EditorDebugGizmos
    {
        static readonly List<Collider2D> nearby = new();
        static PlayerController owner;
        static WorldController world;
        static MushroomBossBattle boss;
        static IMeleeTarget[] targets;
        static MushroomBossAttacks attacks;
        static MushroomBossChoreography motion;
        static bool battleBound;

        internal static bool Visible => owner;

        // 只在打开显示时取一次未公开的判定对象。绘制直接读取战斗本身使用的范围。
        static T Read<T>(object source, string field) where T : class =>
            source.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(source) as T;

        internal static void Show(PlayerController player, WorldController route, MushroomBossBattle queen)
        {
            owner = player;
            world = route;
            boss = queen;
            if (route) targets = Read<EnemyGroup>(route, "mobs")?.Targets;
            else if (!queen) targets = new IMeleeTarget[] { Object.FindFirstObjectByType<PracticeArena>() };
            BindBattle();
            SceneView.RepaintAll();
        }

        internal static void Hide()
        {
            owner = null;
            world = null;
            boss = null;
            targets = null;
            attacks = null;
            motion = null;
            battleBound = false;
            nearby.Clear();
            SceneView.RepaintAll();
        }

        // 蘑菇 Boss 首次入场才执行 Start，之后重开沿用同一套对象。
        internal static void BindBattle()
        {
            if (!owner || !boss || !boss.didStart || battleBound) return;
            battleBound = true;
            attacks = Read<MushroomBossAttacks>(boss, "attacks");
            motion = Read<MushroomBossChoreography>(boss, "sequence");
            if (attacks == null || motion == null) Debug.LogWarning("未取得蘑菇 Boss 的攻击判定，暂时只显示碰撞和挥杖。");
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        static void Draw(PlayerController player, GizmoType type)
        {
            if (!Application.isPlaying || !owner || player != owner || player.ReadingMap) return;
            var previous = Gizmos.color;
            try
            {
                Physics2D.OverlapBox(player.Position, new Vector2(32, 20), 0, new ContactFilter2D(), nearby);
                foreach (var collider in nearby)
                    if (collider && (world ? world.Owns(collider.gameObject.scene) : collider.gameObject.scene == player.gameObject.scene))
                        Box(collider.bounds, Color.green);

                if (boss && boss.isActiveAndEnabled)
                {
                    if (attacks != null && motion != null) DrawBattle();
                }
                else
                {
                    Box(player.HitBounds, Color.cyan);
                    if (targets != null)
                        foreach (var target in targets)
                            if (target != null && target.TryGetHurtbox(out _, out var area)) Box(area, Color.yellow);
                }
                if (player.Combo.Active && !player.Dodging) Box(player.Swing, Color.magenta);
            }
            finally { Gizmos.color = previous; }
        }

        static void DrawBattle()
        {
            Box(attacks.Witch, Color.cyan);
            if (((IMeleeTarget)boss).TryGetHurtbox(out _, out var area)) Box(area, Color.yellow);
            if (motion.Ended || boss.DebugFrozen) return;
            if (attacks.SpinActive(motion)) Box(attacks.SpinBox(motion.X), Color.red);
            if (attacks.DiveWarning(motion) && attacks.Locked) Box(attacks.DiveBox, Color.red);
            if (!attacks.WaveActive) return;
            Box(attacks.Crest(-1), Color.red);
            Box(attacks.Crest(1), Color.red);
        }

        static void Box(Bounds bounds, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
