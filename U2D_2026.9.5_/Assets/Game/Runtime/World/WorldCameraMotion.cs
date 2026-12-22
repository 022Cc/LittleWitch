using LittleWitch.Game.Config;
using UnityEngine;

namespace SpellPractice
{
    // 和 ForestRooms 一样用 H 表示脚底位置，地图 y 向下，刚体速度 y 向上。
    internal sealed class WorldCameraMotion
    {
        readonly ConfigCamera.Values tuning;
        readonly float runSpeed;
        Vector2 anchor, guide, position, velocity;
        float drive, takeoff, climb, fall;

        public WorldCameraMotion(in ConfigCamera.Values tuning,float runSpeed)
        {
            this.tuning = tuning;
            this.runSpeed = Mathf.Max(.01f,runSpeed);
        }

        // 由渲染帧的实际位置确定死区，速度只决定取景偏移。
        public Vector2 Aim(Vector2 feet, Vector2 speed, bool grounded, bool onWall, bool fromWall,
            float? shaft, float dt, bool snap)
        {
            if (snap)
            {
                anchor = feet;
                takeoff = feet.y;
                drive = climb = 0;
            }

            float run = shaft.HasValue || onWall ? 0 : Mathf.Clamp(speed.x / runSpeed,-1,1);
            drive = Mathf.Lerp(drive,run,Response(dt,tuning.TurnTime));
            float lead = Mathf.Sign(drive) * Ramp(.12f,.94f,Mathf.Abs(drive)) * tuning.RunLead;
            anchor.x = shaft ?? Mathf.Clamp(anchor.x,feet.x-tuning.DeadWidth,feet.x+tuning.DeadWidth);
            float x = shaft ?? anchor.x + lead;

            if (grounded || onWall) takeoff = feet.y;
            float climbing = !grounded && (onWall || fromWall) ? Ramp(-3f,1f,speed.y) : 0f;
            climb = Mathf.Lerp(climb,climbing,Response(dt,.11f));
            if (grounded)
            {
                if (Mathf.Abs(feet.y-anchor.y) > .025f) anchor.y = feet.y;
            }
            else
            {
                // 短跳留在死区内，长跳越过死区的部分才带动镜头。
                anchor.y = Mathf.Clamp(anchor.y,feet.y-tuning.FallDead,feet.y+tuning.RiseDead);
            }
            float y = anchor.y - tuning.GroundHeight;
            y = Mathf.Lerp(y,feet.y-tuning.ClimbHeight,climb);
            // 越过起跳平面并积累下落速度才向下看，短跳后半程不点头。
            // 下降一层约 1.05 H。到下一层前只给少量前瞻，避免落地后再大幅回弹。
            fall = Ramp(.68f,1.95f,feet.y-takeoff) * Ramp(1f,6.5f,-speed.y);
            return new Vector2(x,Mathf.Lerp(y,feet.y+tuning.FallLead,fall));
        }

        public Vector2 Follow(Vector2 aim,Vector2 guided,float dt,bool snap,bool looking)
        {
            if (snap)
            {
                position = guided;
                guide = guided - aim;
                velocity = Vector2.zero;
                return position;
            }
            if (dt <= 0f) return position;
            // 机关的额外偏移单独淡入淡出，保留角色持续移动的跟随速度。
            guide = Vector2.Lerp(guide,guided-aim,Response(dt,.085f));
            float horizontal = looking ? Mathf.Max(.21f,tuning.FollowTime) : tuning.FollowTime;
            float vertical = Mathf.Lerp(horizontal,tuning.FallTime,fall);
            position.x = Mathf.SmoothDamp(position.x,aim.x+guide.x,ref velocity.x,horizontal,Mathf.Infinity,dt);
            position.y = Mathf.SmoothDamp(position.y,aim.y+guide.y,ref velocity.y,vertical,Mathf.Infinity,dt);
            return position;
        }

        static float Ramp(float start,float end,float x) =>
            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(start,end,x));

        static float Response(float dt,float time) => 1f-Mathf.Exp(-dt/time);
    }
}
