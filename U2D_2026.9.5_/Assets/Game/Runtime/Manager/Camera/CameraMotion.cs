using LittleWitch.Game.Data.Config;
using UnityEngine;

namespace LittleWitch.Game.Manager.Camera
{
    // 沿用 DeadCell 的跟随区和前瞻。RoomTracker 以 H 为单位，地图 y 向下。
    internal sealed class CameraMotion
    {
        readonly ConfigCamera.Values tuning;
        readonly FocusArea focusArea = new();
        Vector2 position, lookAhead, lookVelocity;
        float targetLookAheadX;
        float lastY, smoothVelocityY;
        bool lookAheadStopped, isLookAheadY;

        public CameraMotion(in ConfigCamera.Values tuning) => this.tuning = tuning;

        // 固定碰撞盒的尺寸已从跟随区扣除，直接比较脚底中心与剩余的四条边。
        sealed class FocusArea
        {
            public float CenterX, Bottom, ShiftX;

            public void Update(Vector2 feet, in ConfigCamera.Values settings, bool snap)
            {
                if (snap)
                {
                    CenterX = feet.x;
                    Bottom = feet.y;
                    ShiftX = 0;
                    return;
                }
                float previousX = CenterX;
                CenterX = Mathf.Clamp(CenterX,feet.x-settings.DeadWidth,feet.x+settings.DeadWidth);
                ShiftX = CenterX-previousX;
                Bottom = Mathf.Clamp(Bottom,feet.y,feet.y+settings.RiseDead);
            }
        }

        public Vector2 Follow(Vector2 feet, Vector2Int input, bool canLook, float dt, bool snap)
        {
            if (!snap && dt <= 0) return position;
            focusArea.Update(feet,tuning,snap);
            float focusY = focusArea.Bottom-tuning.GroundHeight;
            if (snap)
            {
                lookAhead = lookVelocity = Vector2.zero;
                targetLookAheadX = smoothVelocityY = 0;
                lookAheadStopped = isLookAheadY = false;
                position = new Vector2(focusArea.CenterX,focusY);
                return position;
            }
            UpdateHorizontal(input.x,dt);
            position.x = focusArea.CenterX+lookAhead.x;
            position.y = FollowVertical(focusY,canLook ? input.y : 0,dt);
            return position;
        }

        void UpdateHorizontal(int move,float dt)
        {
            // 只有角色把跟随区推向输入方向才切换前瞻，区内转身不甩镜头。
            float shift = focusArea.ShiftX;
            if (shift != 0)
            {
                float end = Mathf.Sign(shift)*tuning.RunLead;
                if (shift*move > 0)
                {
                    lookAheadStopped = false;
                    targetLookAheadX = end;
                }
                else if (!lookAheadStopped)
                {
                    // 松键或反向后仍在推边时，只取一次剩余前瞻的四分之一。
                    targetLookAheadX = lookAhead.x+(end-lookAhead.x)/4;
                    lookAheadStopped = true;
                }
            }
            lookAhead.x = Mathf.SmoothDamp(lookAhead.x,targetLookAheadX,ref lookVelocity.x,
                tuning.TurnTime,Mathf.Infinity,dt);
        }

        float FollowVertical(float focusY,int lookDirection,float dt)
        {
            if (lookDirection != 0 && tuning.LookDistance > 0)
            {
                if (!isLookAheadY)
                {
                    lastY = position.y;
                    isLookAheadY = true;
                }
                float targetLookAheadY = lookDirection*tuning.LookDistance;
                lookAhead.y = Mathf.SmoothDamp(lookAhead.y,targetLookAheadY,ref lookVelocity.y,
                    tuning.LookTime,Mathf.Infinity,dt);
                return focusY-lookAhead.y;
            }

            if (isLookAheadY)
            {
                // 和参考包一样，仅松开首帧以观察前的镜头高度为目标。
                focusY = lastY;
                lookAhead.y = 0;
                isLookAheadY = false;
            }
            return Mathf.SmoothDamp(position.y,focusY,ref smoothVelocityY,tuning.FollowTime,Mathf.Infinity,dt);
        }
    }
}
