using System;
using static LittleWitch.Game.Data.Config.ConfigCompanion;

namespace LittleWitch.Game.Entity.Companion
{
    // 连续弹道与八向姿势分开。所有逻辑时间均使用同一条游戏时钟。
    internal static class CompanionRules
    {
        internal static int Octant(float degrees) => (int)Math.Floor((degrees + 22.5f) / 45f) & 7;
        internal static bool WithinAssist(float forwardDot, float halfAngle) =>
            halfAngle > 0 && forwardDot + .000001f >= (float)Math.Cos(halfAngle * Math.PI / 180);

        internal static bool InRange(float distanceSquared, float h, in Values settings)
        {
            float limit = settings.CancelDistance * h;
            return distanceSquared <= limit * limit;
        }

        internal static bool Perfect(float seconds, in Values settings) => seconds >= settings.ChargeDelay &&
            Math.Abs(seconds % settings.Period - settings.PerfectAt) <= settings.Tolerance + .00001f;

        internal static float RingScale(float seconds, in Values settings)
        {
            float delta = settings.PerfectAt - seconds % settings.Period;
            float width = delta > 0 ? settings.PerfectAt : settings.Period - settings.PerfectAt;
            return 1 + .85f * delta / width;
        }

        internal static int HoldFrame(float seconds, in Values settings)
        {
            if (seconds >= settings.PerfectAt)
                return 36 + (int)(72 * ((seconds - settings.PerfectAt) % settings.Period) / settings.Period + .0001f) % 72;
            if (seconds < settings.ChargeDelay) return Math.Min(10, (int)(seconds * 60));
            return 12 + (int)(24 * (seconds - settings.ChargeDelay) / (settings.PerfectAt - settings.ChargeDelay));
        }

        // 图集先放 108 帧出场与循环，然后各放 30 帧蓄力拳和普通拳（F11–40）。
        internal static int HeavyFrame(int pose, bool charged) =>
            pose <= 10 ? pose : (charged ? 108 : 138) + pose - 11;

        internal static float StrikeAt(float held, in Values settings) =>
            held < settings.ChargeDelay && held < .2f ? Windup : held + 5f / 60f;

        internal static int Damage(int first, bool perfect, in Values settings) =>
            Math.Max(1, (int)Math.Round(first * (perfect ? settings.PerfectDamage : settings.NormalDamage)));

        internal static bool HitsEnemy(float forward, float height, float halfWidth, float halfHeight,
            float reach, bool blocked, float strikeHeight) =>
            forward >= 0 && forward - halfWidth <= reach && (!blocked || forward < reach) &&
            height + halfHeight >= 0 && height - halfHeight <= strikeHeight;

        internal static bool HitsSide(float distance, float halfWidth, float bottom, float top, float height) =>
            distance >= halfWidth && bottom < height && top > .025f;
        internal static bool SamplesStrike(float previous, float now, float contact) =>
            now >= contact && previous < contact + Active;
        internal static float HeavyDelay(bool rock, bool perfect, bool fought, in Values settings) =>
            rock && !perfect && !fought ? settings.FailedRockCooldown : settings.HeavyCooldown;

        internal static float Travel(float elapsed, int index, in Values settings) =>
            Math.Min(settings.ShotRange, Math.Max(0, elapsed - index * settings.ShotInterval) * settings.BulletSpeed);

        // 射线与扩张后的目标圆首次相交处。起点已在圆内时立即命中。
        internal static float Entry(float along, float perpendicularSquared, float radius)
        {
            float d = radius * radius - perpendicularSquared;
            if (d < 0) return float.PositiveInfinity;
            float chord = (float)Math.Sqrt(d);
            return along + chord < 0 ? float.PositiveInfinity : Math.Max(0, along - chord);
        }
    }
}
