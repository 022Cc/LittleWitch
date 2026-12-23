using System;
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

        public PlayerPlatformDrop(BoxCollider2D player) => this.player = player;

        internal static bool Ordinary(string name, bool stationary, bool oneWay) =>
            stationary && oneWay && (name == "Platform" || name == "thin" ||
                name.StartsWith("thin ",StringComparison.Ordinal));

        public bool Begin(Collider2D support)
        {
            if (Active || support is not BoxCollider2D box || box.isTrigger || !box.usedByEffector) return false;
            var effector = box.GetComponent<PlatformEffector2D>();
            if (!Ordinary(box.name, !box.attachedRigidbody, effector && effector.isActiveAndEnabled && effector.useOneWay))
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
            if (platform && (!platform.isActiveAndEnabled || Cleared(player.bounds,platform.bounds))) Restore();
        }

        public void Restore()
        {
            if (platform && player && platform.isActiveAndEnabled && player.isActiveAndEnabled)
                Physics2D.IgnoreCollision(player,platform,false);
            platform = null;
        }
    }
}
