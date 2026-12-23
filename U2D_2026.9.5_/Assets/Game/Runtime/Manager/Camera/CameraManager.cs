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

        public void Tick(bool snap = false)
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
                // LateUpdate 跟随角色插值位置，出生和重生时直接采用刚体位置。
                Vector2 center = snap ? player.Position : (Vector2)player.transform.position;
                var input = player.Input;
                var direction = new Vector2Int(input?.Move ?? 0,input?.LookY ?? 0);
                bool canLook = direction.y != 0 && !player.OnWall && !player.Dodging &&
                    !player.Slamming && player.CameraGrounded;
                position = follow.Position(center,direction,canLook,camera.orthographicSize*camera.aspect,dt,snap);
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
