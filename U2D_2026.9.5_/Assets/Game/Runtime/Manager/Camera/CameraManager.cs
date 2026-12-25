using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Data.Config;
using UnityEngine;

namespace LittleWitch.Game.Manager.Camera
{
    // 每个场景相机只绑定一种模式。区域装卸和房间事件不改变所有权。
    internal sealed class CameraManager
    {
        readonly UnityEngine.Camera camera;
        readonly CameraFollow follow;
        readonly CameraFixed fixedView;
        readonly PlayerController player;
        bool followingDrop;
        float followingSize, arenaWeight;
        Vector3 arenaCenter;

        public CameraManager(UnityEngine.Camera camera, PlayerController player, (float left, float right) bounds)
        {
            this.camera = camera;
            this.player = player;
            follow = new CameraFollow(ConfigCamera.Load(),bounds,camera.transform.position.z);
        }

        public CameraManager(UnityEngine.Camera camera, Vector2 designSize)
        {
            this.camera = camera;
            fixedView = new CameraFixed(camera.transform.position,designSize);
        }

        public void Impact() => fixedView?.Impact();
        public void Hit(bool heavy) => fixedView?.Hit(heavy,Time.unscaledTime);

        public void Tick(bool snap = false, Transform queenRoom = null)
        {
            float dt = Time.deltaTime;
            if (fixedView == null && !snap && dt <= 0) return;
            Vector3 position;
            if (fixedView != null)
            {
                if (snap) fixedView.Reset();
                camera.pixelRect = Fit(Screen.width,Screen.height,fixedView.DesignSize);
                position = fixedView.Position(dt,Time.unscaledTime);
            }
            else
            {
                // 战斗取景只作用于森林。切换时保留正常跟随镜头的尺寸和插值。
                if (arenaWeight == 0) followingSize = camera.orthographicSize;
                if (queenRoom) arenaCenter = queenRoom.position;
                arenaWeight = snap ? (queenRoom ? 1 : 0) :
                    Mathf.MoveTowards(arenaWeight, queenRoom ? 1 : 0, dt / .36f);
                float mix = Mathf.SmoothStep(0, 1, arenaWeight);
                float halfHeight = Mathf.Max(5.056f, 8.99f / Mathf.Max(camera.aspect, .01f));
                camera.orthographicSize = Mathf.Lerp(followingSize, halfHeight * PlayerController.H, mix);

                // LateUpdate 跟随角色插值位置，出生和重生时直接采用刚体位置。
                Vector2 center = snap ? player.Position : (Vector2)player.transform.position;
                var input = player.Input;
                // 乘梯按键只决定行程，不在移动中触发观察或转向前瞻。
                var direction = player.Lift.Active ? Vector2Int.zero : new Vector2Int(input?.Move ?? 0,input?.LookY ?? 0);
                // 身体离开薄平台时碰撞就恢复了，镜头要等到真正落地才结束下穿。
                bool grounded = !snap && (player.OnWall || player.Standing);
                followingDrop = !snap && (player.DroppingThroughPlatform || (followingDrop && !grounded));
                if (player.OnWall || player.Dodging || player.Slamming) direction.y = 0;
                position = follow.Position(center,direction,grounded,followingSize*camera.aspect,
                    dt,snap,followingDrop);
                if (mix > 0)
                {
                    var centerOfFight = new Vector3(arenaCenter.x, arenaCenter.y + 2.104f * PlayerController.H, position.z);
                    position = Vector3.Lerp(position, centerOfFight, mix);
                }
            }
            camera.transform.position = position;
        }

        internal static float BoundX(float x,float left,float right) =>
            right <= left ? (left+right)*.5f : Mathf.Clamp(x,left,right);

        // 固定镜头和战斗 HUD 共享相同的等比居中区域。
        internal static Rect Fit(float width, float height, Vector2 design)
        {
            float scale = Mathf.Min(width/design.x,height/design.y);
            Vector2 size = design*scale;
            return new Rect((width-size.x)*.5f,(height-size.y)*.5f,size.x,size.y);
        }
    }
}
