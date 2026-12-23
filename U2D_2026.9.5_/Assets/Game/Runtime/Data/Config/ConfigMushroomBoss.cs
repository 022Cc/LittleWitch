using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigMushroomBoss : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("战斗 · 场景中原有非默认值优先")]
            [Tooltip("蘑菇 Boss 生命（点）")] public int MaxHealth;
            [Tooltip("疯狂阶段血量比例")] public float FrenzyThreshold;
            [Tooltip("眩晕受伤倍率")] public int DizzyMultiplier;
            [Tooltip("玩家受击保护（秒）")] public float Invulnerability;
            [Header("攻击范围 · 世界单位")]
            [Tooltip("旋转半径（U）")] public float SpinRadius;
            [Tooltip("飞扑半径（U）")] public float DiveRadius;
            [Tooltip("单侧地刺范围（U）")] public float WaveRange;
            [Header("优雅阶段")]
            [Tooltip("走路速度（U/秒）")] public float ElegantWalkSpeed;
            [Tooltip("调整间隔（秒）")] public float ElegantInterval;
            [Tooltip("突进速度（U/秒）")] public float ElegantSpinSpeed;
            [Tooltip("突进最大圈数")] public int ElegantSpinLoops;
            [Tooltip("眩晕圈数")] public int ElegantDizzyLoops;
            [Header("疯狂阶段")]
            [Tooltip("走路速度（U/秒）")] public float FranticWalkSpeed;
            [Tooltip("调整间隔（秒）")] public float FranticInterval;
            [Tooltip("突进速度（U/秒）")] public float FranticSpinSpeed;
            [Tooltip("突进最大圈数")] public int FranticSpinLoops;
            [Tooltip("眩晕圈数")] public int FranticDizzyLoops;

            public static Values Defaults => new()
            {
                MaxHealth = 172,
                FrenzyThreshold = 0.5f,
                DizzyMultiplier = 2,
                Invulnerability = 1.05f,
                SpinRadius = 1.12f,
                DiveRadius = 1.52f,
                WaveRange = 5.6f,
                ElegantWalkSpeed = 0.75f,
                ElegantInterval = 1.4f,
                ElegantSpinSpeed = 5f,
                ElegantSpinLoops = 4,
                ElegantDizzyLoops = 2,
                FranticWalkSpeed = 1.25f,
                FranticInterval = 0.8f,
                FranticSpinSpeed = 5f,
                FranticSpinLoops = 4,
                FranticDizzyLoops = 2,
            };

            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.MaxHealth = Math.Clamp(v.MaxHealth, 1, 99999);
                v.FrenzyThreshold = Limit(v.FrenzyThreshold, 0.1f, 0.9f, d.FrenzyThreshold);
                v.DizzyMultiplier = Math.Clamp(v.DizzyMultiplier, 1, 10);
                v.Invulnerability = Limit(v.Invulnerability, 0.1f, 10f, d.Invulnerability);
                v.SpinRadius = Limit(v.SpinRadius, 0.1f, 10f, d.SpinRadius);
                v.DiveRadius = Limit(v.DiveRadius, 0.1f, 10f, d.DiveRadius);
                v.WaveRange = Limit(v.WaveRange, 1f, 20f, d.WaveRange);
                v.ElegantWalkSpeed = Limit(v.ElegantWalkSpeed, 0.2f, 10f, d.ElegantWalkSpeed);
                v.ElegantInterval = Limit(v.ElegantInterval, 0.1f, 10f, d.ElegantInterval);
                v.ElegantSpinSpeed = Limit(v.ElegantSpinSpeed, 0.1f, 30f, d.ElegantSpinSpeed);
                v.ElegantSpinLoops = Math.Clamp(v.ElegantSpinLoops, 1, 6);
                v.ElegantDizzyLoops = Math.Clamp(v.ElegantDizzyLoops, 1, 10);
                v.FranticWalkSpeed = Limit(v.FranticWalkSpeed, 0.2f, 10f, d.FranticWalkSpeed);
                v.FranticInterval = Limit(v.FranticInterval, 0.1f, 10f, d.FranticInterval);
                v.FranticSpinSpeed = Limit(v.FranticSpinSpeed, 0.1f, 30f, d.FranticSpinSpeed);
                v.FranticSpinLoops = Math.Clamp(v.FranticSpinLoops, 1, 6);
                v.FranticDizzyLoops = Math.Clamp(v.FranticDizzyLoops, 1, 10);
                return v;
            }

            static float Limit(float value, float min, float max, float fallback) =>
                Math.Clamp(float.IsNaN(value) || float.IsInfinity(value) ? fallback : value, min, max);
        }

        [SerializeField] Values values = Values.Defaults;

#if UNITY_EDITOR
        void OnValidate() => values = Values.Validate(values);
#endif

        internal static Values Load()
        {
            const string path = "Config/MushroomQueen/MushroomQueen";
            var asset = Resources.Load<ConfigMushroomBoss>(path);
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning($"未找到蘑菇 Boss 配置 {path}，使用默认数值。");
            return Values.Defaults;
        }
    }
}
