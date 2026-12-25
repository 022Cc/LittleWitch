using System;
using System.Collections.Generic;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using UnityEngine;
using UnityEngine.SceneManagement;
using YooAsset;

namespace LittleWitch.Game.Manager.Resource
{
    // 场景句柄仅由这里持有。各区域可以任意顺序退出，World 最后退出。
    internal sealed class ResourceService : IDisposable
    {
        const string PackageName = "LittleWitch";
        ResourcePackage package;
        bool ready;
        ResourceSceneLoad request;
        readonly Dictionary<string, SceneHandle> scenes = new();
        string releasing;
#if UNITY_EDITOR
        AsyncOperation previewLoad;
        EditorMapWarmup common, warmup;
        bool committed;
#endif
        bool leaving;
        UnloadSceneOperation unloading;
        AsyncOperation orphanUnload;

        internal ResourceSceneLoad Begin(string path, Action<WorldController> bind)
        {
            string key = ConfigScene.Validate(path);
            if (key == null) throw new InvalidOperationException($"地图配置无效：{path}");
            if (request != null)
            {
                if (request.Path == key && !leaving) return request;
                throw new InvalidOperationException($"请先退出地图：{request.Path}");
            }
            if (SceneManager.GetSceneByPath(key).IsValid()) throw new InvalidOperationException($"场景已打开：{key}");
            return request = new ResourceSceneLoad(key, bind, Load, key);
        }

        internal void PrepareEntry(string room, bool confirmed = false)
        {
#if UNITY_EDITOR
            if (request != null) return;
            committed = confirmed;
            try
            {
                if (common == null && ConfigScene.Validate(ConfigScene.Load()) is string world)
                    common = new EditorMapWarmup(world, null);
                if (warmup?.Room == room) return;
                warmup = null;
                if (room == null) return;
                // 与 World 入场使用同一份房间表。只按检查点查归属，不创建玩家或恢复存档。
                var layout = new RoomLayout(Resources.Load<TextAsset>("WorldRooms").text, Array.Empty<string>());
                string region = layout.Rooms.Find(cell => cell.Id == room)?.Region;
                foreach (var row in ConfigScene.Read().regions)
                    if (row.region == region && ConfigScene.Validate(row.path) is string path)
                    {
                        warmup = new EditorMapWarmup(path, room);
                        break;
                    }
            }
            catch (Exception e) { Debug.LogWarning("跳过地图预读：" + e.Message); }
#endif
        }

        internal void Poll()
        {
#if UNITY_EDITOR
            if (common != null && !common.Done) common.Tick(committed);
            else warmup?.Tick(committed);
#endif
            request?.Poll();
#if UNITY_EDITOR
            if (request?.Done == true) common = warmup = null;
#endif
        }

        IEnumerator<float> Load(ResourceSceneLoad load)
        {
            if (!ready)
            {
                load.Stage = "模拟清单";
#if UNITY_EDITOR
                var root = EditorMapWarmup.PackageRoot(PackageName);
                load.Stage = "初始化资源包";
                if (!YooAssets.IsInitialized) YooAssets.Initialize();
                package ??= YooAssets.CreatePackage(PackageName);
                var options = new EditorSimulateModeOptions
                {
                    AutoUnloadBundleWhenUnused = true,
                    EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(root)
                };
                var init = package.InitializePackageAsync(options);
                while (!init.IsDone) yield return init.Progress * .1f;
                Check(init);
                load.Stage = "读取版本";
                var version = package.RequestPackageVersionAsync();
                while (!version.IsDone) yield return .1f + version.Progress * .05f;
                Check(version);
                load.Stage = "加载清单";
                var manifest = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version.PackageVersion, 60));
                while (!manifest.IsDone) yield return .15f + manifest.Progress * .1f;
                Check(manifest);
                ready = true;
#else
                throw new NotSupportedException("当前仅支持编辑器模拟");
#endif
            }

            foreach (float progress in load.EnterWorld(this)) yield return progress;
        }

        internal Scene LoadedScene(string path) => scenes[path].SceneObject;

        internal IEnumerable<float> LoadScene(ResourceSceneLoad load, string path, float from, float to)
        {
            load.Target = path;
            load.Stage = "检查场景路径";
#if UNITY_EDITOR
            if (common?.Path == path) common = null;
            if (warmup?.Path == path) warmup = null;
#endif
            var handle = Acquire(path);
            load.Stage = "加载场景";
            while (!handle.IsDone) yield return Mathf.Lerp(from, to, handle.Progress);
            Validate(handle, path);
            yield return to;
        }

        SceneHandle Acquire(string path)
        {
            if (scenes.TryGetValue(path, out var handle)) return handle;
            if (!package.IsLocationValid(path))
                throw new InvalidOperationException($"LittleWitch 清单未收集此场景：{path}");
            handle = package.LoadSceneAsync(path, LoadSceneMode.Additive, LocalPhysicsMode.None);
            scenes.Add(path, handle);
            return handle;
        }

        static void Validate(SceneHandle handle, string path)
        {
            if (handle.Status != EOperationStatus.Succeeded) throw new InvalidOperationException(handle.Error);
            if (!handle.SceneObject.isLoaded || handle.SceneObject.path != path)
                throw new InvalidOperationException("场景句柄与请求不匹配");
        }

#if UNITY_EDITOR
        internal void Preview()
        {
            if (request != null) throw new InvalidOperationException("菜单会话仍在运行");
        }
#endif

        internal Scene PollArea(string path)
        {
#if UNITY_EDITOR
            // 从地图直接 Play 时，首个区域和 World 都由编辑器载入，沿用同一套调度。
            if (request == null)
            {
                var existing = SceneManager.GetSceneByPath(path);
                if (previewLoad == null && existing.isLoaded) return existing;
                previewLoad ??= WorldArea.LoadPreview(path);
                if (!previewLoad.isDone) return default;
                previewLoad = null;
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded) throw new InvalidOperationException($"直开区域加载失败：{path}");
                return scene;
            }
#endif
            var handle = Acquire(path);
            if (!handle.IsDone) return default;
            Validate(handle, path);
            return handle.SceneObject;
        }

        static void Check(AsyncOperationBase operation)
        {
            if (operation.Status != EOperationStatus.Succeeded)
                throw new InvalidOperationException(operation.Error);
        }

        internal bool Unload(Scene main)
        {
#if UNITY_EDITOR
            common = warmup = null;
#endif
            if (request == null) return true;
            if (!request.Done) return false;
            if (!leaving)
            {
                ActivateMain(main);
                request.Unregister();
                leaving = true;
            }
            if (releasing != null && !ReleaseArea(releasing)) return false;
            if (scenes.Count > 1)
                foreach (string path in new List<string>(scenes.Keys))
                    if (path != request.WorldPath && !ReleaseArea(path)) return false;
            if (!ReleaseArea(request.WorldPath)) return false;
            leaving = false;
            request = null;
            if (!ready)
            {
#if UNITY_EDITOR
                EditorMapWarmup.Invalidate();
#endif
                ResetPackage();
            }
            return true;
        }

        internal bool ReleaseArea(string path)
        {
#if UNITY_EDITOR
            if (request == null)
            {
                if (previewLoad != null && !previewLoad.isDone) return false;
                previewLoad = null;
                return RecoverScene(path);
            }
#endif
            if (!scenes.TryGetValue(path, out var handle)) return true;
            if (unloading != null)
            {
                if (releasing != path || !unloading.IsDone) return false;
                var result = unloading;
                unloading = null;
                releasing = null;
                if (result.Status != EOperationStatus.Succeeded)
                    throw new InvalidOperationException($"卸载失败：{path} · {result.Error}");
            }
            else if (handle.IsValid)
            {
                if (!handle.IsDone) return false;
                if (handle.SceneObject.IsValid() && handle.SceneObject.isLoaded)
                {
                    unloading = handle.UnloadSceneAsync();
                    releasing = path;
                    return false;
                }
                handle.Release();
            }
            scenes.Remove(path);
            return true;
        }

        static void ActivateMain(Scene main)
        {
            if (SceneManager.GetActiveScene() != main && !SceneManager.SetActiveScene(main))
                throw new InvalidOperationException($"无法切回主菜单：{main.path}");
        }

        // 仅用于 Play 中脚本重载，旧托管域和原句柄已销毁，Unity 场景仍可能存在。
        internal bool Recover(Scene main, string path, string worldPath)
        {
            ActivateMain(main);
            foreach (var region in ConfigScene.Read().regions)
                if (!RecoverScene(region.path)) return false;
            return RecoverScene(worldPath ?? path);
        }

        bool RecoverScene(string path)
        {
            if (orphanUnload != null && !orphanUnload.isDone) return false;
            orphanUnload = null;
            var orphan = SceneManager.GetSceneByPath(path);
            if (!orphan.IsValid()) return true;
            if (!orphan.isLoaded) return false;
            orphanUnload = SceneManager.UnloadSceneAsync(orphan)
                ?? throw new InvalidOperationException($"回收旧地图失败：{path}");
            return false;
        }

        void ResetPackage()
        {
            if (package != null) YooAssets.Destroy();
            package = null;
            ready = false;
        }

        public void Dispose()
        {
#if UNITY_EDITOR
            common = warmup = null;
#endif
            request?.Dispose();
            request = null;
            scenes.Clear();
            unloading = null;
            ResetPackage();
        }
    }
}
