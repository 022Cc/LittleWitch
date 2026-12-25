using System;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.World;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Entity.Player
{
    // 只临时忽略脚下这一对碰撞体。其他角色、下层平台和全局碰撞层都保持原样。
    internal sealed class PlayerPlatformDrop
    {
        const float Margin = .015f * H;
        readonly BoxCollider2D player;
        BoxCollider2D platform;
        public bool Active => platform != null;
        public bool Ignores(Collider2D other) => platform == other;

        public PlayerPlatformDrop(BoxCollider2D player) => this.player = player;

        internal static bool Ordinary(string name, bool stationary, bool oneWay) =>
            stationary && oneWay && (name == "Platform" || name == "thin" ||
                name.StartsWith("thin ",StringComparison.Ordinal));

        public bool Begin(Collider2D support)
        {
            if (Active || support is not BoxCollider2D box || box.isTrigger || !box.usedByEffector) return false;
            var effector = box.GetComponent<PlatformEffector2D>();
            bool oneWay = effector && effector.isActiveAndEnabled && effector.useOneWay;
            if (!Ordinary(box.name, !box.attachedRigidbody, oneWay) && !(oneWay && box.TryGetComponent<DandelionSeed>(out _)))
                return false;
            var a = player.bounds;
            var b = box.bounds;
            if (Mathf.Abs(a.min.y - b.max.y) > .05f * H || a.max.x <= b.min.x || a.min.x >= b.max.x ||
                Physics2D.GetIgnoreCollision(player,box)) return false;
            Physics2D.IgnoreCollision(player,box,true);
            platform = box;
            return true;
        }

        internal static bool Cleared(Bounds a, Bounds b) =>
            a.max.y <= b.min.y - Margin || a.min.x >= b.max.x + Margin || a.max.x <= b.min.x - Margin ||
            a.min.y >= b.max.y + Margin;

        public void Refresh()
        {
            if (!platform) return;
            if (!platform.isActiveAndEnabled)
            {
                Restore();
                return;
            }
            var a = player.bounds;
            var b = platform.bounds;
            // 仅脚底穿过时重开碰撞，求解器会把角色推回伞上。等身体中心越过，
            // 同时允许低悬的飞种下方落地后立即再跳。
            if (platform.TryGetComponent<DandelionSeed>(out _))
            {
                if (a.center.y < b.min.y - Margin || a.min.x >= b.max.x + Margin || a.max.x <= b.min.x - Margin)
                    Restore();
                return;
            }
            if (Cleared(a,b))
            {
                Restore();
                return;
            }
            // 矮壳下方站立时头仍穿过壳顶。脚回到家点地面即放开跳跃输入。
            var root = platform.transform.parent;
            if (root && root.TryGetComponent(out EnemySnail snail) && snail.platform == platform.transform &&
                player.bounds.min.y <= root.position.y + Margin) Restore();
        }

        public void Restore()
        {
            if (platform && player && platform.isActiveAndEnabled && player.isActiveAndEnabled)
                Physics2D.IgnoreCollision(player,platform,false);
            platform = null;
        }
    }
}
