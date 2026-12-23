using LittleWitch.Game.Data.Config;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    [CustomEditor(typeof(ConfigPlayer))]
    internal sealed class ConfigPlayerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("在编辑模式调整，下次进入 Play 时生效。H 为角色高度。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (var field = serializedObject.FindProperty("values"))
            using (var end = field.GetEndProperty())
            {
                // 数值字段的中文提示同时用作标签，保留原生分组、撤销和数值输入。
                if (field.NextVisible(true))
                {
                    do
                    {
                        if (SerializedProperty.EqualContents(field, end)) break;
                        EditorGUILayout.PropertyField(field, new GUIContent(field.tooltip));
                    } while (field.NextVisible(false));
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
