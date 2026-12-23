using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigCombat : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("星杖 · 基础伤害与水平击退")]
            [Tooltip("上挑伤害（点）")] public int FirstDamage;
            [Tooltip("下劈伤害（点）")] public int SecondDamage;
            [Tooltip("上挑击退（H）")] public float FirstPush;
            [Tooltip("下劈击退（H）")] public float SecondPush;
            [Header("命中停顿 · 0 关闭")]
            [Tooltip("上挑停顿（秒）")] public float FirstStop;
            [Tooltip("下劈停顿（秒）")] public float SecondStop;
            [Tooltip("蘑菇 Boss 致命停顿（秒）")] public float FinisherStop;
            [Header("地面移动 · 跑速倍率")]
            [Tooltip("上挑前摇倍率")] public float FirstWindupSpeed;
            [Tooltip("上挑挥击倍率")] public float FirstSwingSpeed;
            [Tooltip("下劈前摇倍率")] public float SecondWindupSpeed;
            [Tooltip("下劈挥击倍率")] public float SecondSwingSpeed;

            public static Values Defaults => new()
            {
                FirstDamage = 2,
                SecondDamage = 3,
                FirstPush = 0.18f,
                SecondPush = 0.32f,
                FirstStop = 0.035f,
                SecondStop = 0.045f,
                FinisherStop = 0.08f,
                FirstWindupSpeed = 0.85f,
                FirstSwingSpeed = 0.7f,
                SecondWindupSpeed = 0.75f,
                SecondSwingSpeed = 0.6f,
            };

            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.FirstDamage = Math.Clamp(v.FirstDamage, 1, 9999);
                v.SecondDamage = Math.Clamp(v.SecondDamage, 1, 9999);
                v.FirstPush = Limit(v.FirstPush, 0f, 3f, d.FirstPush);
                v.SecondPush = Limit(v.SecondPush, 0f, 3f, d.SecondPush);
                v.FirstStop = Limit(v.FirstStop, 0f, 0.5f, d.FirstStop);
                v.SecondStop = Limit(v.SecondStop, 0f, 0.5f, d.SecondStop);
                v.FinisherStop = Limit(v.FinisherStop, 0f, 0.5f, d.FinisherStop);
                v.FirstWindupSpeed = Limit(v.FirstWindupSpeed, 0f, 1f, d.FirstWindupSpeed);
                v.FirstSwingSpeed = Limit(v.FirstSwingSpeed, 0f, 1f, d.FirstSwingSpeed);
                v.SecondWindupSpeed = Limit(v.SecondWindupSpeed, 0f, 1f, d.SecondWindupSpeed);
                v.SecondSwingSpeed = Limit(v.SecondSwingSpeed, 0f, 1f, d.SecondSwingSpeed);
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
            const string path = "Config/Combat/Combat";
            var asset = Resources.Load<ConfigCombat>(path);
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning($"未找到战斗配置 {path}，使用默认数值。");
            return Values.Defaults;
        }
    }
}
