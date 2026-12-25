using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigCamera : ScriptableObject
    {
        [Serializable]
        internal struct Values
        {
            [Header("移动镜头 · 1 H 为角色站立高度")]
            [InspectorName("垂直跟随时间（秒）"), Tooltip("常规纵向跟随及退出观察时的平滑时间。")] public float FollowTime;
            [InspectorName("水平死区半宽（H）"), Tooltip("脚底中心越过边缘后，跟随区只移动超出的距离。")] public float DeadWidth;
            [InspectorName("水平前瞻（H）"), Tooltip("角色推过死区边缘后向前看，停步后保留视野。")] public float RunLead;
            [InspectorName("转向响应时间（秒）"), Tooltip("数值越大，短促转身对前瞻的影响越小。")] public float TurnTime;
            [Header("地面观察 · 按住上或下")]
            [InspectorName("观察距离（H）"), Tooltip("设为 0 关闭上下观察。")] public float LookDistance;
            [InspectorName("观察平滑时间（秒）")] public float LookTime;
            [Header("跳跃与下落")]
            [InspectorName("地面上方取景高度（H）")] public float GroundHeight;
            [InspectorName("起跳死区（H）"), Tooltip("大于普通短跳高度时，短跳基本不带动镜头。")] public float RiseDead;
            [InspectorName("下降前瞻距离（H）"), Tooltip("比离地前低约一个身高时完整生效，设为 0 关闭。")] public float DescentLead;
            [InspectorName("落地保留视野（秒）"), Tooltip("连续下台阶时刷新，按住下方向时保持。")] public float DescentHold;

            // DeadCell 半高 8，本场景半高 5。距离乘 5 / 8 再除以 H（131 / 96）。
            // 死区半宽 (3 - .7) / 2，上方余量 5 - 1.5，取景高度 5 / 2 + 1，前瞻 4 和 2。
            public static Values Defaults => new()
            {
                FollowTime = .2f, DeadWidth = .53f, RunLead = 1.83f, TurnTime = .5f,
                LookDistance = .92f, LookTime = .5f,
                GroundHeight = 1.6f, RiseDead = 1.6f, DescentLead = 1.85f, DescentHold = 1.25f
            };

            public static Values Validate(Values v)
            {
                var d = Defaults;
                v.FollowTime = Limit(v.FollowTime,.025f,.45f,d.FollowTime);
                v.DeadWidth = Limit(v.DeadWidth,0,1,d.DeadWidth);
                v.RunLead = Limit(v.RunLead,0,3,d.RunLead);
                v.TurnTime = Limit(v.TurnTime,.03f,1,d.TurnTime);
                v.LookDistance = Limit(v.LookDistance,0,2,d.LookDistance);
                v.LookTime = Limit(v.LookTime,.03f,1,d.LookTime);
                v.GroundHeight = Limit(v.GroundHeight,0,1.8f,d.GroundHeight);
                v.RiseDead = Limit(v.RiseDead,0,2,d.RiseDead);
                v.DescentLead = Limit(v.DescentLead,0,2.5f,d.DescentLead);
                v.DescentHold = Limit(v.DescentHold,0,4,d.DescentHold);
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
