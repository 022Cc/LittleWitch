using System;
using UnityEngine;

namespace LittleWitch.Game.Config
{
    public sealed class ConfigCamera : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("移动镜头 · 1 H 为角色站立高度")]
            [InspectorName("跟随时间（秒）"), Tooltip("数值越大，跟随越缓。")] public float FollowTime;
            [InspectorName("水平死区半宽（H）")] public float DeadWidth;
            [InspectorName("持续跑动前瞻（H）")] public float RunLead;
            [InspectorName("转向响应时间（秒）"), Tooltip("数值越大，短促转身对前瞻的影响越小。")] public float TurnTime;
            [Header("跳跃与下落")]
            [InspectorName("地面上方取景高度（H）")] public float GroundHeight;
            [InspectorName("起跳死区（H）"), Tooltip("大于普通短跳高度时，短跳基本不带动镜头。")] public float RiseDead;
            [InspectorName("下落死区（H）")] public float FallDead;
            [InspectorName("长落时向脚下看（H）")] public float FallLead;
            [InspectorName("长落跟随时间（秒）"), Tooltip("只加快纵向跟随，数值不超过普通跟随时间。")] public float FallTime;
            [Header("蹬墙")]
            [InspectorName("双墙井最大净宽（H）"), Tooltip("两面可蹬墙之间的净宽不超过此值时，镜头对准井心。")] public float ShaftWidth;
            [InspectorName("上蹬时向上看（H）")] public float ClimbHeight;

            public static Values Defaults => new()
            {
                FollowTime = .12f, DeadWidth = .20f, RunLead = 1.42f, TurnTime = .17f,
                GroundHeight = .82f, RiseDead = .72f, FallDead = .35f, FallLead = 1.15f, FallTime = .064f,
                ShaftWidth = 3.5f, ClimbHeight = 1.55f
            };

            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.FollowTime = Limit(v.FollowTime,.025f,.45f,d.FollowTime);
                v.DeadWidth = Limit(v.DeadWidth,0,1,d.DeadWidth);
                v.RunLead = Limit(v.RunLead,0,3,d.RunLead);
                v.TurnTime = Limit(v.TurnTime,.03f,1,d.TurnTime);
                v.GroundHeight = Limit(v.GroundHeight,0,1.8f,d.GroundHeight);
                v.RiseDead = Limit(v.RiseDead,0,1.4f,d.RiseDead);
                v.FallDead = Limit(v.FallDead,0,1,d.FallDead);
                v.FallLead = Limit(v.FallLead,0,1.6f,d.FallLead);
                v.FallTime = Math.Min(v.FollowTime,Limit(v.FallTime,.025f,.45f,d.FallTime));
                v.ShaftWidth = Limit(v.ShaftWidth,0,6,d.ShaftWidth);
                v.ClimbHeight = Limit(v.ClimbHeight,0,2.1f,d.ClimbHeight);
                return v;
            }

            static float Limit(float v,float low,float high,float fallback) =>
                float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Clamp(v,low,high);
        }

        [SerializeField, InspectorName("关卡镜头")] Values values = Values.Defaults;
        void OnValidate() => values = Values.Validate(values);

        internal static Values Load()
        {
            var asset = Resources.Load<ConfigCamera>("Config/Camera/Camera");
            if (asset) return Values.Validate(asset.values);
            Debug.LogWarning("未找到关卡镜头配置 Config/Camera/Camera，使用默认参数。");
            return Values.Defaults;
        }
    }
}
