using LittleWitch.Game.Data.Config;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    internal abstract class ConfigBattleEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("退出播放后调参，下次进入游戏生效。H 为主角高度，U 为世界单位。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (var field = serializedObject.FindProperty("values"))
            using (var end = field.GetEndProperty())
            {
                bool child = true;
                while (field.NextVisible(child) && !SerializedProperty.EqualContents(field, end))
                {
                    child = false;
                    EditorGUILayout.PropertyField(field, new GUIContent(field.tooltip));
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(ConfigCombat))]
    internal sealed class ConfigCombatEditor : ConfigBattleEditor { }

    [CustomEditor(typeof(ConfigEnemy))]
    internal sealed class ConfigEnemyEditor : ConfigBattleEditor { }

    [CustomEditor(typeof(ConfigMushroomBoss))]
    internal sealed class ConfigMushroomBossEditor : ConfigBattleEditor { }
}
