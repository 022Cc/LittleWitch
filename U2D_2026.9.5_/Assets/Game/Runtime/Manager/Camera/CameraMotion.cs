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
        float groundY, descentTarget, descentOffset, holdRemaining;
        bool wasAirborne;
        bool lookAheadStopped, isLookAheadY, downConsumed;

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

        public Vector2 Follow(Vector2 feet, Vector2Int input, bool grounded, float dt, bool snap, bool dropping = false)
        {
            if (!snap && dt <= 0) return position;
            focusArea.Update(feet,tuning,snap);
            float focusY = focusArea.Bottom-tuning.GroundHeight;
            if (snap)
            {
                lookAhead = lookVelocity = Vector2.zero;
                targetLookAheadX = smoothVelocityY = 0;
                lookAheadStopped = isLookAheadY = downConsumed = false;
                groundY = feet.y;
                wasAirborne = false;
                descentTarget = descentOffset = holdRemaining = 0;
                position = new Vector2(focusArea.CenterX,focusY);
                return position;
            }
            UpdateHorizontal(input.x,dt);
            position.x = focusArea.CenterX+lookAhead.x;
            // 成功下穿后，同一次按住「下」不能在落地时再次触发观察。
            downConsumed = input.y < 0 && (dropping || downConsumed);
            int look = grounded && !downConsumed && !dropping ? input.y : 0;
            float drop = feet.y-groundY;
            bool descending = dropping || (!grounded && drop >= 0);
            UpdateDescent(feet.y,drop,grounded && !dropping,input.y,dt);
            // 下探和手动观察共用视野，落地时不再叠加第二次向下偏移。
            if (look > 0) descentTarget = descentOffset = holdRemaining = 0;
            if (descentOffset > 0 && look < 0) look = 0;
            focusY += descentOffset;
            position.y = FollowVertical(focusY,look,dt,descending,drop);
            return position;
        }

        void UpdateDescent(float feetY,float drop,bool grounded,int inputY,float dt)
        {
            // 起跳和落回原平台不触发。落地首帧先结算最后一段落差，再更新基准。
            if ((!grounded || wasAirborne) && drop > .12f)
            {
                float weight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,1f,drop));
                // 上一层可能还在死区内，扣掉画面中已经可见的下方空间。
                float available = Mathf.Max(0,tuning.DescentLead-(focusArea.Bottom-feetY));
                descentTarget = Mathf.Max(descentTarget,available*weight);
                holdRemaining = tuning.DescentHold;
            }
            else if (drop < -.2f) descentTarget = 0;
            else if (inputY < 0 && descentOffset > 0)
            {
                // 回位途中再次按下，也直接从当前前瞻量衔接。
                descentTarget = Mathf.Max(descentTarget,Mathf.Max(descentOffset,tuning.LookDistance));
                holdRemaining = tuning.DescentHold;
            }
            else if (descentTarget > 0)
            {
                holdRemaining -= dt;
                if (holdRemaining <= 0) descentTarget = 0;
            }
            if (grounded) groundY = feetY;
            wasAirborne = !grounded;

            // 只调整跟随目标，最终纵向位置仍走一次 SmoothDamp。回位比下探慢。
            float speed = descentTarget > descentOffset ? 4f : 1.6f;
            descentOffset = Mathf.MoveTowards(descentOffset,descentTarget,speed*dt);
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

        float FollowVertical(float focusY,int lookDirection,float dt,bool descending,float drop)
        {
            if (lookDirection != 0 && tuning.LookDistance > 0)
            {
                if (!isLookAheadY)
                {
                    lastY = position.y;
                    // 落地尚未跟稳时再次按下，从当前画面开始观察。
                    lookAhead.y = focusY-position.y;
                    lookVelocity.y = smoothVelocityY = 0;
                    isLookAheadY = true;
                }
                float targetLookAheadY = lookDirection*tuning.LookDistance;
                lookAhead.y = Mathf.SmoothDamp(lookAhead.y,targetLookAheadY,ref lookVelocity.y,
                    tuning.LookTime,Mathf.Infinity,dt);
                return focusY-lookAhead.y;
            }

            if (isLookAheadY)
            {
                if (!descending) focusY = lastY;
                lookAhead.y = 0;
                isLookAheadY = false;
            }
            // 已经向下看到的部分由下落吸收，脚底追上之前不往上拉回。
            if (descending && focusY <= position.y)
            {
                smoothVelocityY = 0;
                return position.y;
            }
            // 一层台阶内限制跟随和前瞻的合计速度。长落时放开限制，避免角色跑出画面。
            float maxSpeed = descentOffset > 0 ? 4f + 20f*Mathf.Max(0,drop-1.2f) : Mathf.Infinity;
            return Mathf.SmoothDamp(position.y,focusY,ref smoothVelocityY,tuning.FollowTime,maxSpeed,dt);
        }
    }
}
