using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Entity.Enemy;
using UnityEngine;

namespace LittleWitch.Game.Entity.Companion
{
    // 所有检测使用物理世界坐标，只排除自身和触发器。碰到墙时以最先接触处为准。
    internal sealed class CompanionSpace
    {
        readonly Rigidbody2D owner;
        readonly RaycastHit2D[] hits = new RaycastHit2D[32];
        readonly ContactFilter2D solids = new() { useTriggers = false };

        internal CompanionSpace(PlayerController player) => owner = player.GetComponent<Rigidbody2D>();

        internal float Clear(Vector2 start, Vector2 dir, float length, float radius)
        {
            int n = Physics2D.CircleCast(start, radius, dir, solids, hits, length);
            float result = length;
            for (int i = 0; i < n; i++)
                if (hits[i].rigidbody != owner && !ShellTop(hits[i])) result = Mathf.Min(result, hits[i].distance);
            return result;
        }

        internal float Punch(Vector2 feet, int facing, float reach, float height, out Collider2D obstacle)
        {
            var size = new Vector2(.02f, height);
            // 底边略抬，避免贴地时把脚下地板判成墙。
            int n = Physics2D.BoxCast(feet + Vector2.up * (height * .5f + .025f), size, 0,
                facing * Vector2.right, solids, hits, reach);
            obstacle = null;
            float distance = reach;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].rigidbody == owner || hits[i].distance > distance || ShellTop(hits[i])) continue;
                float edge = hits[i].distance + size.x * .5f;
                if (edge > reach) continue;
                distance = edge;
                obstacle = hits[i].collider;
            }
            return distance;
        }

        static bool ShellTop(RaycastHit2D hit) =>
            hit.collider.usedByEffector && hit.collider.GetComponentInParent<EnemySnail>();
    }
}
