using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigCompanion : ScriptableObject
    {
        // 原画 60 帧每秒，普通拳第 15 帧接触，保持 9 帧后收势。
        internal const float Windup = .25f, Active = .15f, Recovery = .35f;

        [Serializable]
        internal struct Values
        {
            [Header("通用 · H 为主角身高")]
            [Tooltip("超距取消（H）")] public float CancelDistance;
            [Header("面具魔燕 · 从实际发射点计算")]
            [Tooltip("最大射程（H）")] public float ShotRange;
            [Tooltip("弹速（H/秒）")] public float BulletSpeed;
            [Tooltip("弹体半径（H）")] public float Radius;
            [Tooltip("三连射间隔（秒）")] public float ShotInterval;
            [Tooltip("远射冷却（秒）")] public float ShotCooldown;
            [Tooltip("长按瞄准门槛（秒）")] public float AimDelay;
            [Tooltip("辅助半角（度）")] public float AssistAngle;
            [Header("重拳 · 从按下起计时")]
            [Tooltip("蓄力门槛（秒）")] public float ChargeDelay;
            [Tooltip("判定周期（秒）")] public float Period;
            [Tooltip("首次重合时刻（秒）")] public float PerfectAt;
            [Tooltip("前后各宽容（秒）")] public float Tolerance;
            [Header("重拳 · 从召唤瞬间的主角中心计算")]
            [Tooltip("有效水平距离（H）")] public float Reach;
            [Tooltip("判定高度（H）")] public float StrikeHeight;
            [Tooltip("重拳冷却（秒）")] public float HeavyCooldown;
            [Tooltip("碎岩失败冷却（秒）")] public float FailedRockCooldown;
            [Header("重拳 · 以普攻首段伤害为基准")]
            [Tooltip("普通拳伤害倍率")] public float NormalDamage;
            [Tooltip("完美拳伤害倍率")] public float PerfectDamage;
            [Tooltip("普通拳击退（H）")] public float NormalPush;
            [Tooltip("完美拳击退（H）")] public float PerfectPush;
            [Tooltip("普通拳破甲（点）")] public int NormalBreak;
            [Tooltip("完美拳破甲（点）")] public int PerfectBreak;

            public static Values Defaults => new()
            {
                CancelDistance = 3.5f,
                ShotRange = 8f,
                BulletSpeed = 16f,
                Radius = 0.08f,
                ShotInterval = 0.08f,
                ShotCooldown = 1.5f,
                AimDelay = 0.19f,
                AssistAngle = 30f,
                ChargeDelay = 0.2f,
                Period = 1.2f,
                PerfectAt = 0.6f,
                Tolerance = 0.12f,
                Reach = 2.5f,
                StrikeHeight = 1.5f,
                HeavyCooldown = 4f,
                FailedRockCooldown = 0.5f,
                NormalDamage = 3f,
                PerfectDamage = 4.5f,
                NormalPush = 1.5f,
                PerfectPush = 2.25f,
                NormalBreak = 1,
                PerfectBreak = 2,
            };

            // 先校验周期，再把整个完美窗口约束在可蓄力的单轮时间内。
            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.CancelDistance = Limit(v.CancelDistance, 1f, 100f, d.CancelDistance);
                v.ShotRange = Limit(v.ShotRange, .1f, 100f, d.ShotRange);
                v.BulletSpeed = Limit(v.BulletSpeed, .1f, 200f, d.BulletSpeed);
                v.Radius = Limit(v.Radius, .01f, .2f, d.Radius);
                v.ShotInterval = Limit(v.ShotInterval, .01f, 3f, d.ShotInterval);
                v.ShotCooldown = Limit(v.ShotCooldown, 0f, 60f, d.ShotCooldown);
                v.AimDelay = Limit(v.AimDelay, 0f, 3f, d.AimDelay);
                v.AssistAngle = Limit(v.AssistAngle, 0f, 90f, d.AssistAngle);
                v.Period = Limit(v.Period, .1f, 60f, d.Period);
                v.ChargeDelay = Limit(v.ChargeDelay, 0f, v.Period - .02f, d.ChargeDelay);
                // 门槛触顶时，分两次加减的浮点舍入可能让下界略高于上界。
                float latest = v.Period - .01f;
                float earliest = Math.Min(v.ChargeDelay + .01f, latest);
                v.PerfectAt = Limit(v.PerfectAt, earliest, latest, d.PerfectAt);
                v.Tolerance = Limit(v.Tolerance, .001f, Math.Min(v.PerfectAt - v.ChargeDelay, v.Period - v.PerfectAt), d.Tolerance);
                v.Reach = Limit(v.Reach, .1f, 8f, d.Reach);
                v.StrikeHeight = Limit(v.StrikeHeight, .1f, 4f, d.StrikeHeight);
                v.HeavyCooldown = Limit(v.HeavyCooldown, 0f, 60f, d.HeavyCooldown);
                v.FailedRockCooldown = Limit(v.FailedRockCooldown, 0f, 60f, d.FailedRockCooldown);
                v.NormalDamage = Limit(v.NormalDamage, .01f, 100f, d.NormalDamage);
                v.PerfectDamage = Limit(v.PerfectDamage, .01f, 100f, d.PerfectDamage);
                v.NormalPush = Limit(v.NormalPush, 0f, 10f, d.NormalPush);
                v.PerfectPush = Limit(v.PerfectPush, 0f, 10f, d.PerfectPush);
                v.NormalBreak = Math.Clamp(v.NormalBreak, 0, 9999);
                v.PerfectBreak = Math.Clamp(v.PerfectBreak, 0, 9999);
                return v;
            }

            static float Limit(float value, float min, float max, float fallback) =>
                Math.Clamp(float.IsFinite(value) ? value : fallback, min, max);
        }

        [SerializeField] Values values = Values.Defaults;
        [Header("角色与特效图集")]
        [InspectorName("面具魔燕")] public Texture2D Swallow;
        [InspectorName("重拳魂体")] public Texture2D Heavy;
        [InspectorName("前景拳甲")] public Texture2D Gauntlet;
        [InspectorName("瞄准与碎岩")] public Texture2D Feedback;

        void OnValidate() => values = Values.Validate(values);

        internal static Values Load(out ConfigCompanion asset)
        {
            asset = Resources.Load<ConfigCompanion>("Config/Companions/Companions");
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning("未找到队友配置，本轮使用默认数值。");
            return Values.Defaults;
        }
    }
}
