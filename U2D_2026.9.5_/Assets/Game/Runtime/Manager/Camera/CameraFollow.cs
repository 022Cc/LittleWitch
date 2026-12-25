using LittleWitch.Game.Data.Config;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Manager.Camera
{
    internal sealed class CameraFollow
    {
        readonly CameraMotion motion;
        readonly float left, right, depth;

        public CameraFollow(in ConfigCamera.Values settings, (float left, float right) bounds, float depth)
        {
            motion = new CameraMotion(settings);
            left = bounds.left;
            right = bounds.right;
            this.depth = depth;
        }

        public Vector3 Position(Vector2 center, Vector2Int direction, bool grounded, float halfView,
            float dt, bool snap, bool dropping = false)
        {
            // 场景只提供 Unity 世界坐标。跟随区以脚底为基准，按角色身高计量，向下为正。
            var feet = new Vector2(center.x,FootOffset-center.y)/H;
            var focus = motion.Follow(feet,direction,grounded,dt,snap,dropping);
            float x = CameraManager.BoundX(focus.x*H,left+halfView,right-halfView);
            return new Vector3(x,-focus.y*H,depth);
        }
    }
}
