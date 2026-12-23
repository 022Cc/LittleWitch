using System;
using UnityEngine;

namespace LittleWitch.Game.Data.Config
{
    public sealed class ConfigScene : ScriptableObject
    {
        internal const string DefaultPath = "Assets/Scenes/Forest.unity";
        internal const string DefaultWorld = "Assets/Scenes/World.unity";
        internal const string DefaultDesert = "Assets/Scenes/Desert.unity";

        [SerializeField, Tooltip("常驻玩家和相机所在的 World 场景")]
        string worldPath = DefaultWorld;

        [Serializable]
        internal struct Region
        {
            public string region, path;
        }

        [Serializable]
        internal struct Lock
        {
            public string requirement;
            public Model.ModelWorld.Flag flag;
        }

        [SerializeField] internal Region[] regions;
        [SerializeField] internal Lock[] locks;

        internal static ConfigScene Read() => Resources.Load<ConfigScene>("Config/Scene/Scene");
        internal static string Load() => Read().worldPath;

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
