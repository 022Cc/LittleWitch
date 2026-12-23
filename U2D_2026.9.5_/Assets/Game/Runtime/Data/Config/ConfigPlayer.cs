using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigPlayer : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("生命与魔力")]
            [Tooltip("生命上限（点）")] public int MaxHealth;
            [Tooltip("魔力上限（点）")] public float MaxMana;
            [Header("移动 · H 为角色高度")]
            [Tooltip("跑速（H/秒）")] public float RunSpeed;
            [Tooltip("起步时间（秒）")] public float StartTime;
            [Tooltip("停止时间（秒）")] public float StopTime;
            [Tooltip("反向时间（秒）")] public float ReverseTime;
            [Header("跳跃")]
            [Tooltip("长跳高度（H）")] public float JumpHeight;
            [Tooltip("短跳高度（H）")] public float ShortHeight;
            [Tooltip("到顶时间（秒）")] public float ApexTime;
            [Tooltip("离地与离墙宽容（秒）")] public float CoyoteTime;
            [Tooltip("跳跃输入缓存（秒）")] public float JumpBuffer;
            [Header("滑墙与蹬墙")]
            [Tooltip("滑墙速度（H/秒）")] public float WallSlideSpeed;
            [Tooltip("蹬墙横速（H/秒）")] public float WallJumpPushSpeed;
            [Tooltip("蹬墙高度（H）")] public float WallJumpHeight;
            [Tooltip("反向刹车时间（秒）")] public float WallBrakeTime;
            [Header("闪避 · 步数按固定物理帧计")]
            [Tooltip("闪避速度（H/秒）")] public float DodgeSpeed;
            [Tooltip("匀速步数（步）")] public int DodgeCruiseSteps;
            [Tooltip("刹车步数（步）")] public int DodgeBrakeSteps;
            [Tooltip("保护时间（秒）")] public float DodgeProtection;
            [Tooltip("冷却时间（秒）")] public float DodgeCooldown;
            [Header("下砸")]
            [Tooltip("下砸速度（H/秒）")] public float SlamSpeed;
            [Tooltip("落地恢复与收招（秒）")] public float SlamRecovery;

            public static Values Defaults => new()
            {
                MaxHealth = 5,
                MaxMana = 3f,
                RunSpeed = 4.8f,
                StartTime = 0.06f,
                StopTime = 0.04f,
                ReverseTime = 0.06f,
                JumpHeight = 1.35f,
                ShortHeight = 0.6f,
                ApexTime = 0.35f,
                CoyoteTime = 0.08f,
                JumpBuffer = 0.1f,
                WallSlideSpeed = 0.8f,
                WallJumpPushSpeed = 5.5f,
                WallJumpHeight = 1.15f,
                WallBrakeTime = 0.12f,
                DodgeSpeed = 13.5f,
                DodgeCruiseSteps = 6,
                DodgeBrakeSteps = 5,
                DodgeProtection = 0.19f,
                DodgeCooldown = 0.48f,
                SlamSpeed = 13f,
                SlamRecovery = 0.12f,
            };

            // 按值校验。即使数据来自手改的 YAML，也不会在运行时修改资产。
            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.MaxHealth = Math.Clamp(v.MaxHealth, 1, 99);
                v.MaxMana = Limit(v.MaxMana, 1f, 99f, d.MaxMana);
                v.RunSpeed = Limit(v.RunSpeed, 0.01f, 100f, d.RunSpeed);
                v.StartTime = Limit(v.StartTime, 0.001f, 10f, d.StartTime);
                v.StopTime = Limit(v.StopTime, 0.001f, 10f, d.StopTime);
                v.ReverseTime = Limit(v.ReverseTime, 0.001f, 10f, d.ReverseTime);
                v.JumpHeight = Limit(v.JumpHeight, 0.01f, 100f, d.JumpHeight);
                v.ShortHeight = Limit(v.ShortHeight, 0.01f, v.JumpHeight, d.ShortHeight);
                v.ApexTime = Limit(v.ApexTime, 0.02f, 10f, d.ApexTime);
                v.CoyoteTime = Limit(v.CoyoteTime, 0f, 10f, d.CoyoteTime);
                v.JumpBuffer = Limit(v.JumpBuffer, 0f, 10f, d.JumpBuffer);
                v.WallSlideSpeed = Limit(v.WallSlideSpeed, 0f, 100f, d.WallSlideSpeed);
                v.WallJumpPushSpeed = Limit(v.WallJumpPushSpeed, 0.01f, 100f, d.WallJumpPushSpeed);
                v.WallJumpHeight = Limit(v.WallJumpHeight, 0.01f, 100f, d.WallJumpHeight);
                v.WallBrakeTime = Limit(v.WallBrakeTime, 0.001f, 10f, d.WallBrakeTime);
                v.DodgeSpeed = Limit(v.DodgeSpeed, 0.01f, 100f, d.DodgeSpeed);
                v.DodgeCruiseSteps = Math.Clamp(v.DodgeCruiseSteps, 1, 100);
                v.DodgeBrakeSteps = Math.Clamp(v.DodgeBrakeSteps, 1, 100);
                v.DodgeProtection = Limit(v.DodgeProtection, 0f, 10f, d.DodgeProtection);
                v.DodgeCooldown = Limit(v.DodgeCooldown, 0.001f, 30f, d.DodgeCooldown);
                v.SlamSpeed = Limit(v.SlamSpeed, 0.01f, 100f, d.SlamSpeed);
                v.SlamRecovery = Limit(v.SlamRecovery, 0.001f, 10f, d.SlamRecovery);
                return v;
            }

            static float Limit(float value, float min, float max, float fallback) =>
                Math.Clamp(float.IsNaN(value) || float.IsInfinity(value) ? fallback : value, min, max);
        }

        [SerializeField]
        Values values = Values.Defaults;

#if UNITY_EDITOR
        void OnValidate() => values = Values.Validate(values);
#endif

        internal static Values Load()
        {
            var asset = Resources.Load<ConfigPlayer>("Config/Player/Player");
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning("未找到主角配置 Config/Player/Player，本轮使用默认数值。");
            return Values.Defaults;
        }
    }
}
