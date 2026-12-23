using LittleWitch.Game.World.Checkpoint;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    [CustomEditor(typeof(CheckpointSite))]
    internal sealed class CheckpointSiteEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var site = (CheckpointSite)target;
            if (!CheckpointSite.ValidId(site.stableId))
                EditorGUILayout.HelpBox("ID 需要 1–48 个文字、数字、下划线或短横线。", MessageType.Error);
            else if (site.gameObject.scene.IsValid())
            {
                foreach (var other in FindObjectsByType<CheckpointSite>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (other != site && other.gameObject.scene == site.gameObject.scene && other.stableId == site.stableId)
                    {
                        EditorGUILayout.HelpBox($"与 {other.name} 的 ID 重复，请为副本填写唯一的 Stable ID。", MessageType.Warning);
                        break;
                    }
            }
        }
    }
}
