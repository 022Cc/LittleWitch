using System;
using UnityEngine;

namespace LittleWitch.Game.Config
{
    public sealed class ConfigScene : ScriptableObject
    {
        internal const string DefaultPath = "Assets/Scenes/ForestF01ToR20.unity";

        [SerializeField, Tooltip("已加入构建列表且带 ForestRoute 的地图路径，包含 .unity")]
        string areaPath = DefaultPath;

        internal static string Load()
        {
            var asset = Resources.Load<ConfigScene>("Config/Scene/Scene");
            return asset ? Validate(asset.areaPath) : DefaultPath;
        }

        // 拒绝把入口自己作为区域载入。无效配置让加载走已有失败路径。
        internal static string Validate(string path)
        {
            path = path?.Trim().Replace('\\', '/');
            return path != null && path.StartsWith("Assets/", StringComparison.Ordinal) &&
                path.EndsWith(".unity", StringComparison.Ordinal) &&
                !path.Contains("/.") && !path.Contains("//") &&
                !path.Equals("Assets/Scenes/Main.unity", StringComparison.OrdinalIgnoreCase) ? path : null;
        }
    }
}
