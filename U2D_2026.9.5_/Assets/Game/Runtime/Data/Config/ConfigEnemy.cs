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
            [Header("F05 钻地蜗牛")]
            public int SnailHealth, ShellHealth, EscapeHealth;
            [Tooltip("壳底地图坐标（H，向下为正）")] public Vector2 SnailHome;
            [Tooltip("F05 同层巡逻中心距壳底的最小距离（H）")] public float SnailPatrolGap;
            [Tooltip("失壳移动速度（H/秒）")] public float EscapeSpeed;
            [Tooltip("下砸冲击半径（H）")] public float SlamRadius;
            public bool ShellPlatform;
            [Header("F06 投灯萤 · 坐标与距离用 H，时间用秒")]
            public int FireflyHealth;
            public Vector2 FireflyHome, FireflyLane;
            public float FireflyAlert, FireflySpeed;
            [Tooltip("投灯萤巡逻角速度（弧度/秒）")] public float FireflyPatrolRate;
            public float PatrolHeight, CastHeight;
            public float LampCharge, LampRegrow, LampRadius, DeathLampDelay;
            [Header("伤害减免")]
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
                SnailHealth = 6, ShellHealth = 4, EscapeHealth = 2,
                SnailHome = new Vector2(28.14f, 28.45f), SnailPatrolGap = 4.35f, EscapeSpeed = .95f,
                SlamRadius = .84f, ShellPlatform = true,
                FireflyHealth = 4, FireflyHome = new Vector2(14.9f, 18.7f), FireflyLane = new Vector2(10.5f, 17.4f),
                FireflyAlert = 6, FireflySpeed = 4.2f, FireflyPatrolRate = 2.6f, PatrolHeight = 2.15f, CastHeight = 1.9f,
                LampCharge = 1, LampRegrow = 1.6f, LampRadius = .9f, DeathLampDelay = .7f,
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
                v.SnailHealth = v.SnailHealth <= 0 ? d.SnailHealth : Math.Min(9999, v.SnailHealth);
                v.ShellHealth = v.ShellHealth <= 0 ? d.ShellHealth : Math.Min(9999, v.ShellHealth);
                v.EscapeHealth = Math.Min(v.SnailHealth, v.EscapeHealth <= 0 ? d.EscapeHealth : v.EscapeHealth);
                if (!float.IsFinite(v.SnailHome.x) || !float.IsFinite(v.SnailHome.y) ||
                    (v.SnailHome.x == 0 && v.SnailHome.y == 0)) v.SnailHome = d.SnailHome;
                v.SnailPatrolGap = Limit(v.SnailPatrolGap, 0f, 4.55f, d.SnailPatrolGap);
                v.EscapeSpeed = Limit(v.EscapeSpeed, .1f, 5f, d.EscapeSpeed);
                v.SlamRadius = Limit(v.SlamRadius, .1f, 3f, d.SlamRadius);
                if (v.FireflyHealth <= 0 || !float.IsFinite(v.FireflyHome.sqrMagnitude) ||
                    !float.IsFinite(v.FireflyLane.sqrMagnitude) || v.FireflyHome.x <= v.FireflyLane.x ||
                    v.FireflyHome.x >= v.FireflyLane.y)
                {
                    v.FireflyHealth = d.FireflyHealth;
                    v.FireflyHome = d.FireflyHome;
                    v.FireflyLane = d.FireflyLane;
                }
                v.FireflyHealth = Math.Min(9999, v.FireflyHealth);
                v.FireflyAlert = Limit(v.FireflyAlert, 1, 12, d.FireflyAlert);
                v.FireflySpeed = Limit(v.FireflySpeed, .2f, 8, d.FireflySpeed);
                v.FireflyPatrolRate = v.FireflyPatrolRate > 0
                    ? Limit(v.FireflyPatrolRate, 0, 20, d.FireflyPatrolRate) : d.FireflyPatrolRate;
                v.PatrolHeight = Limit(v.PatrolHeight, 2, 2.5f, d.PatrolHeight);
                v.CastHeight = Limit(v.CastHeight, 1.8f, 2, d.CastHeight);
                v.LampCharge = Limit(v.LampCharge, .25f, 4, d.LampCharge);
                v.LampRegrow = Limit(v.LampRegrow, 1, 5, d.LampRegrow);
                v.LampRadius = Limit(v.LampRadius, .1f, 2, d.LampRadius);
                v.DeathLampDelay = Limit(v.DeathLampDelay, .7f, 5, d.DeathLampDelay);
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
