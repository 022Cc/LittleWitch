using UnityEngine;

namespace LittleWitch.Game.Combat
{
    // 命中时记住实际位置。再次击退从当前位置重新起算，归位时追随当前巡逻点。
    internal struct CombatKnockback
    {
        Vector3 start, end;
        double began;
        float outTime, returnTime;

        public bool Active => outTime > 0;
        public bool Recoiling(double now) => Active && now - began < outTime;

        public void Begin(Vector3 point, float offset, double now, float pushSeconds, float returnSeconds)
        {
            start = point;
            end = point + Vector3.right * offset;
            began = now;
            outTime = pushSeconds;
            returnTime = returnSeconds;
        }

        public Vector3 Sample(double now, Vector3 rest)
        {
            if (!Active) return rest;
            float elapsed = (float)(now - began);
            if (elapsed < outTime)
            {
                float left = 1 - elapsed / outTime;
                return Vector3.Lerp(start, end, 1 - left * left);
            }
            if (elapsed < outTime + returnTime)
                return Vector3.Lerp(end, rest, (elapsed - outTime) / returnTime);
            this = default;
            return rest;
        }
    }
}
