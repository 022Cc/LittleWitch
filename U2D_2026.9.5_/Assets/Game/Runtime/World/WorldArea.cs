using System;
using LittleWitch.Game.Data.Config;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.World
{
    [DisallowMultipleComponent]
    public sealed class WorldArea : WorldAreaData
    {
        internal static WorldController ActivateWorld(Scene world)
        {
            if (InScene(world) is not WorldController route || !route.enabled || !route.SceneCamera ||
                route.SceneCamera.gameObject.scene != world)
                throw new InvalidOperationException("World 缺少唯一的玩家入口或游戏相机");
            if (!SceneManager.SetActiveScene(world))
                throw new InvalidOperationException("无法激活 World");
            route.ReadRegions();
            return route;
        }

        internal static WorldArea Find(Scene scene)
        {
            if (InScene(scene) is not WorldArea area || !area.isActiveAndEnabled)
                throw new InvalidOperationException($"区域入口不匹配：{scene.path}");
            return area;
        }

#if UNITY_EDITOR
        internal static Func<string, AsyncOperation> LoadPreviewWorld { private get; set; }

        internal static AsyncOperation LoadPreview(string path) =>
            LoadPreviewWorld?.Invoke(path) ?? throw new InvalidOperationException($"直开无法载入：{path}");

        // 单独从地图按 Play 时没有主菜单。只补入 World，不 Prepare 存档，也不再次加载本区。
        System.Collections.IEnumerator Start()
        {
            if (SceneManager.GetActiveScene() != gameObject.scene) yield break;
            if (InScene(gameObject.scene) != this) yield break;
            string path = ConfigScene.Validate(ConfigScene.Load());
            if (path != ConfigScene.DefaultWorld) throw new InvalidOperationException("直开地图需要正式 World 场景");
            yield return LoadPreview(path);
            var service = LittleWitch.Game.Core.CoreEntry.Current.Services.Maps;
            service.Preview();
            ActivateWorld(SceneManager.GetSceneByPath(path)).Enter(Find(gameObject.scene), service);
        }
#endif
    }
}
