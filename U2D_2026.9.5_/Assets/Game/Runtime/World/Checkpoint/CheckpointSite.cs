using UnityEngine;

namespace LittleWitch.Game.World.Checkpoint
{
    [DisallowMultipleComponent]
    public sealed class CheckpointSite : MonoBehaviour
    {
        [InspectorName("Stable ID"), Tooltip("原 F02.Rest 保留 Rest。复制后填写唯一 ID，限 1–48 个文字、数字、下划线或短横线。已发布的 ID 请勿更改。")]
        [SerializeField] internal string stableId = "Rest";
        [SerializeField] internal BoxCollider2D trigger;
        [SerializeField] internal Transform restPoint, respawnPoint;
        [SerializeField, Tooltip("锚点在镜头内时才显示顶部提示。留空时取藤蔓拱门上方。")]
        Transform promptAnchor;
        [SerializeField] internal MeshRenderer moon, reflection;

        internal Vector2 PromptAnchor => promptAnchor ? (Vector2)promptAnchor.position :
            new Vector2(moon.bounds.center.x, moon.bounds.max.y + .10f);

        // 存档校验也会调用 ValidId。仅在渲染巫阵时初始化 Unity 着色器属性。
        static class ShaderIds
        {
            internal static readonly int Clock = Shader.PropertyToID("_Clock");
            internal static readonly int Since = Shader.PropertyToID("_Since");
        }
        MaterialPropertyBlock properties;
        float litAt = -1f;

        internal static bool ValidId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 48) return false;
            foreach (char c in value)
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') return false;
            return true;
        }

        internal const string Prefix = "Moon.";
        internal string PointId(string room) => room == "F02" && stableId == "Rest" ? "Rest" : Prefix + stableId;

        internal bool Contains(Vector2 feet) =>
            isActiveAndEnabled && trigger.isActiveAndEnabled && trigger.OverlapPoint(feet);

        internal void Light() => litAt = Time.time;

        void LateUpdate()
        {
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat(ShaderIds.Clock, Time.time);
            properties.SetFloat(ShaderIds.Since, litAt < 0 ? -1f : Time.time - litAt);
            moon.SetPropertyBlock(properties);
            reflection.SetPropertyBlock(properties);
        }
    }
}
