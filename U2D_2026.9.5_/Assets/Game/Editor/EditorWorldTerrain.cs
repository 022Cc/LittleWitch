using System;
using System.IO;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.World.WorldTerrain;

namespace LittleWitch.Game.Editor
{
    internal static class EditorWorldTerrain
    {
        [MenuItem("Little Witch/Rebuild World Map Terrain")]
        internal static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play");
            var data = new WorldTerrain();
            foreach (var region in ConfigScene.Read().regions) Read(data, region.path);
            const string path = "Assets/Resources/Config/Scene/Terrain.json";
            File.WriteAllText(path, JsonUtility.ToJson(data));
            AssetDatabase.ImportAsset(path);
        }

        static void Read(WorldTerrain data, string path)
        {
            // 只读取磁盘上已保存的场景。预览场景单独释放，不改变用户的层级或活动场景。
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var area = (WorldArea)WorldAreaData.InScene(scene);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var box in root.GetComponentsInChildren<BoxCollider2D>(true))
                {
                    if (box.isTrigger || box.attachedRigidbody) continue;
                    var go = box.gameObject;
                    var t = go.transform;
                    var shape = new Shape { kind = box.usedByEffector ? Kind.Platform : Kind.Wall };
                    if (area.desert?.IsGate(go) == true || go.name.StartsWith("break ", StringComparison.Ordinal))
                    {
                        shape.kind = Kind.Gate;
                        shape.flag = go.name switch
                        {
                            "Lid" => Flag.D08Ladder, "bottomPlate" => Flag.D21Bottom,
                            "sidePlate" => Flag.D21Side, _ => Flag.D04Shortcut
                        };
                    }
                    else if (area.desert != null && area.desert.IsStep(t, out var step))
                    {
                        shape.flag = step;
                        shape.whenSet = true;
                    }
                    else if (go == area.ForestGates.bridge)
                    {
                        shape.kind = Kind.Platform;
                        shape.flag = Flag.F14Bridge;
                        shape.whenSet = true;
                    }
                    else if (t == area.prisonDoor) shape.kind = Kind.Prison;
                    else if (go == area.RockObjects.cover) shape.kind = Kind.Cover;
                    else if (area.RockObjects.east?.IsStep(t) == true)
                    {
                        shape.flag = Flag.C03EastChain;
                        shape.whenSet = true;
                    }
                    else if (go == area.ForestGates.shortcut || go == area.ForestGates.folded || go == area.rewardDoor || go == area.hatch ||
                        area.RockObjects.east?.IsGate(go) == true)
                    {
                        shape.kind = Kind.Gate;
                        shape.flag = go == area.ForestGates.shortcut ? Flag.F16Shortcut : go == area.ForestGates.folded ? Flag.F14Bridge :
                            go == area.hatch ? Flag.F13Queen : go == area.rewardDoor ? Flag.C06Door : Flag.C03EastChain;
                    }
                    else if (!box.enabled || !go.activeInHierarchy) continue;
                    else if (area.RockObjects.walls != null && Array.IndexOf(area.RockObjects.walls, box) >= 0) shape.kind = Kind.Climb;

                    var center = ((Vector2)t.TransformPoint(box.offset) - area.worldShift) / RoomTracker.H;
                    var size = Vector2.Scale(box.size, t.lossyScale) / RoomTracker.H;
                    size = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
                    shape.rect = new Rect(new Vector2(center.x, 36 - center.y) - size * .5f, size);
                    data.shapes.Add(shape);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
