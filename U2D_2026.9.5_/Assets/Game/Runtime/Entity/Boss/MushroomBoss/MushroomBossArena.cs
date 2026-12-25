using LittleWitch.Game.Entity.Player;
using UnityEngine;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    // 女王动作的 Y 始终从脚下算起。画面和伤害框共用实际地面高度。
    internal readonly struct MushroomBossArena
    {
        readonly bool wide;
        internal readonly float Ground;
        internal float Wall => wide ? 8f * PlayerController.H : 7.35f;
        internal float Limit => Wall - .8f;
        internal float Start => wide ? 4f * PlayerController.H : 3.25f;
        internal float ClampX(float x) => Mathf.Clamp(x, -Limit, Limit);

        internal MushroomBossArena(float ground)
        {
            wide = true;
            Ground = ground;
        }
    }
}
