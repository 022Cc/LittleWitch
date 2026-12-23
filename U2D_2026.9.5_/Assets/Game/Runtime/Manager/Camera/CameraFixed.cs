using UnityEngine;

namespace LittleWitch.Game.Manager.Camera
{
    internal sealed class CameraFixed
    {
        readonly Vector3 home;
        public readonly Vector2 DesignSize;
        float shake, hitAt, hitDuration, kick;

        public CameraFixed(Vector3 home, Vector2 designSize)
        {
            this.home = home;
            DesignSize = designSize;
        }

        public void Reset() => shake = kick = 0;
        public void Impact() => shake = .13f;

        public void Hit(bool heavy, float unscaledTime)
        {
            hitAt = unscaledTime;
            hitDuration = heavy ? .08f : .05f;
            kick = (heavy ? -2.6f : 1.6f)/80f;
        }

        public Vector3 Position(float dt, float unscaledTime)
        {
            // 落地震动随游戏时间推进，命中冲击在打击停顿期间也会衰减。
            shake = Mathf.Max(0,shake-dt);
            float offset = shake*.36f*Mathf.Sin(shake*103);
            if (kick != 0)
                offset += kick*Mathf.Clamp01(1-(unscaledTime-hitAt)/hitDuration);
            return home+Vector3.up*offset;
        }
    }
}
