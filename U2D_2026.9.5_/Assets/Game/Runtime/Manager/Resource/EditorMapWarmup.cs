#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using LittleWitch.Game.Data.Config;
using YooAsset;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Manager.Resource
{
    // YooAsset 的 VirtualAssetBundle 从 AssetDatabase 读取原文件。这里只预读资源，
    // 不打开场景、不实例化物件。实际的场景请求和卸载仍由 ResourceService 唯一持有。
    internal sealed class EditorMapWarmup
    {
        // 模拟模式按场景路径收集，实际美术依赖始终从当前 AssetDatabase 读取。
        // 只缓存清单位置。切换平台、修改场景/收集配置或替换模拟文件时重建。
        const string LastRoot = "LittleWitch.Simulate.Root";
        const string LastStamp = "LittleWitch.Simulate.Stamp";

        static string Stamp(string root, string package)
        {
            if (string.IsNullOrEmpty(root)) return null;
            var collector = AssetDatabase.GetAssetDependencyHash("Assets/Settings/BundleCollectorSetting.asset");
            if (!collector.isValid) return null;
            string stamp = EditorUserBuildSettings.activeBuildTarget + "/" + collector + "/" +
                AssetDatabase.GetAssetDependencyHash("Assets/Resources/Config/Scene/Scene.asset");
            var config = ConfigScene.Read();
            if (!config || config.regions == null) return null;
            string SceneStamp(string path) => "/" + path + "/" + AssetDatabase.AssetPathToGUID(path) + "/" +
                File.GetLastWriteTimeUtc(path).Ticks;
            stamp += SceneStamp(ConfigScene.Load());
            foreach (var row in config.regions) stamp += SceneStamp(row.path);
            foreach (var name in new[] {
                YooAssetConfiguration.GetPackageVersionFileName(package),
                YooAssetConfiguration.GetManifestBinaryFileName(package, "Simulate"),
                YooAssetConfiguration.GetPackageHashFileName(package, "Simulate") })
            {
                var file = new FileInfo(System.IO.Path.Combine(root, name));
                if (!file.Exists) return null;
                stamp += "/" + file.Length + "/" + file.LastWriteTimeUtc.Ticks;
            }
            return stamp;
        }

        internal static string PackageRoot(string package)
        {
            string root = SessionState.GetString(LastRoot, "");
            string stamp = Stamp(root, package);
            if (stamp != null && stamp == SessionState.GetString(LastStamp, "")) return root;
            root = EditorSimulateBuildInvoker.Build(package, (int)EBundleType.VirtualAssetBundle).PackageRootDirectory;
            SessionState.SetString(LastRoot, root);
            SessionState.SetString(LastStamp, Stamp(root, package) ?? "");
            return root;
        }

        internal static void Invalidate() => SessionState.EraseString(LastStamp);

        const long TextureFileId = 2800000;
        readonly HashSet<string> seen = new();
        readonly List<string> nodes = new();
        readonly Queue<string> frames = new(), terrain = new();
        readonly Queue<AssetDatabaseLoadOperation> pending = new();
        readonly List<UnityEngine.Object> retained = new();
        int scan, bind = -1;
        internal bool Done { get; private set; }
        internal string Path { get; }
        internal string Room { get; }

        internal EditorMapWarmup(string path, string room)
        {
            Room = room;
            Path = path;
            nodes.Add(path);
            seen.Add(path);
        }

        void Discover(string path)
        {
            // 递归查询会在同一帧扫描上千张图片。逐级展开引用，PNG 作为叶节点。
            foreach (string item in AssetDatabase.GetDependencies(path, false))
            {
                if (!item.StartsWith("Assets/", StringComparison.Ordinal) || !seen.Add(item)) continue;
                switch (System.IO.Path.GetExtension(item))
                {
                    case ".png":
                        (item.StartsWith("Assets/Characters/", StringComparison.Ordinal) ? frames : terrain).Enqueue(item);
                        break;
                    case ".asset":
                    case ".prefab":
                    case ".anim":
                    case ".mat":
                    case ".controller":
                        nodes.Add(item);
                        break;
                }
            }
        }

        internal void Tick(bool committed)
        {
            if (Done) return;
            try
            {
                // 菜单期让出输入和绘制时间。确认后加大每帧预算，不改变全局加载优先级。
                double end = Time.realtimeSinceStartupAsDouble + (committed ? .0045 : .0025);
                int batch = committed ? 24 : 10;
                while (pending.Count > 0 && pending.Peek().isDone)
                    retained.Add(pending.Dequeue().LoadedObject);

                // 先提交上一轮发现的图，再用剩余预算查下一批依赖，避免串行等待。
                // 限制在途请求，地形大图每帧最多两张，和角色小帧交错上传。
                for (int i = 0; i < batch && pending.Count < batch + 4 && Time.realtimeSinceStartupAsDouble < end; i++)
                {
                    var queue = i < (committed ? 2 : 1) && terrain.Count > 0 ? terrain : frames;
                    if (queue.Count == 0) break;
                    pending.Enqueue(AssetDatabase.LoadObjectAsync(queue.Dequeue(), TextureFileId));
                }
                while (scan < nodes.Count && Time.realtimeSinceStartupAsDouble < end)
                    Discover(nodes[scan++]);
                if (scan < nodes.Count || pending.Count + frames.Count + terrain.Count > 0) return;
                if (bind < 0) bind = nodes.Count - 1;

                // 纹理已就绪，再分帧读引用它们的资源。跳过第 0 项的场景本身。
                while (bind > 0 && Time.realtimeSinceStartupAsDouble < end)
                    retained.Add(AssetDatabase.LoadMainAssetAtPath(nodes[bind--]));
                Done = bind == 0;
            }
            catch (Exception e)
            {
                Done = true;
                Debug.LogWarning("跳过地图预读，按原流程加载：" + e.Message);
            }
        }
    }
}
#endif
