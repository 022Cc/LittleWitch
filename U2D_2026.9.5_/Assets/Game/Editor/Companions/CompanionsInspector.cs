using LittleWitch.Game.Data.Config;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    [CustomEditor(typeof(ConfigCompanion))]
    internal sealed class CompanionsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("在编辑模式调整，下次进入 Play 时生效。完美窗口由重合时刻向前、向后各延伸一次宽容时间。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using var field = serializedObject.FindProperty("values");
                using var end = field.GetEndProperty();
                if (field.NextVisible(true))
                {
                    do
                    {
                        if (SerializedProperty.EqualContents(field, end)) break;
                        EditorGUILayout.PropertyField(field, new GUIContent(field.tooltip));
                    } while (field.NextVisible(false));
                }
                EditorGUILayout.PropertyField(serializedObject.FindProperty("Swallow"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("Heavy"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("Gauntlet"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("Feedback"));
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
