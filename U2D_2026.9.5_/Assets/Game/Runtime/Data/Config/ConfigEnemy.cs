using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigEnemy : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("耐久 · 护甲每点减伤 1，最低受伤 1")]
            [Tooltip("巡逻生命（点）")] public int Health;
            [Tooltip("守卫生命（点）")] public int GuardHealth;
            [Tooltip("刺猬生命（点）")] public int HedgehogHealth;
            [Tooltip("巡逻护甲（点）")] public int Armor;
            [Tooltip("守卫护甲（点）")] public int GuardArmor;
            [Header("受击 · 残余护甲抵抗击退")]
            [Tooltip("敌人受击无敌（秒）")] public float Protection;
            [Tooltip("闪白时间（秒）")] public float Flash;
            [Tooltip("击退时间（秒）")] public float PushTime;
            [Tooltip("归位时间（秒）")] public float ReturnTime;
            [Header("巡逻与接触")]
            [Tooltip("巡逻半径（H）")] public float PatrolRange;
            [Tooltip("巡逻角速度（弧度/秒）")] public float PatrolRate;
            [Tooltip("玩家接触保护（秒）")] public float ContactProtection;
            [Tooltip("玩家重生保护（秒）")] public float RespawnProtection;

            public static Values Defaults => new()
            {
                Health = 1,
                GuardHealth = 1,
                HedgehogHealth = 4,
                Armor = 0,
                GuardArmor = 0,
                Protection = 0.04f,
                Flash = 0.1f,
                PushTime = 0.15f,
                ReturnTime = 0.32f,
                PatrolRange = 0.46f,
                PatrolRate = 1.65f,
                ContactProtection = 1.3f,
                RespawnProtection = 0.5f,
            };

            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.Health = Math.Clamp(v.Health, 1, 9999);
                v.GuardHealth = Math.Clamp(v.GuardHealth, 1, 9999);
                // 旧配置尚无这一项，反序列化为零时沿用刺猬默认生命。
                v.HedgehogHealth = v.HedgehogHealth <= 0 ? d.HedgehogHealth : Math.Min(v.HedgehogHealth, 9999);
                v.Armor = Math.Clamp(v.Armor, 0, 99);
                v.GuardArmor = Math.Clamp(v.GuardArmor, 0, 99);
                v.Protection = Limit(v.Protection, 0f, 5f, d.Protection);
                v.Flash = Limit(v.Flash, 0f, 1f, d.Flash);
                v.PushTime = Limit(v.PushTime, 0.01f, 2f, d.PushTime);
                v.ReturnTime = Limit(v.ReturnTime, 0.01f, 5f, d.ReturnTime);
                v.PatrolRange = Limit(v.PatrolRange, 0f, 3f, d.PatrolRange);
                v.PatrolRate = Limit(v.PatrolRate, 0f, 20f, d.PatrolRate);
                v.ContactProtection = Limit(v.ContactProtection, 0.1f, 10f, d.ContactProtection);
                v.RespawnProtection = Limit(v.RespawnProtection, 0f, 10f, d.RespawnProtection);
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
            const string path = "Config/Enemy/Enemy";
            var asset = Resources.Load<ConfigEnemy>(path);
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning($"未找到普通敌人配置 {path}，使用默认数值。");
            return Values.Defaults;
        }
    }
}
