using LittleWitch.Game.Entity.Player;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    // 游戏自己保存暂停前的倍率。退出面板时若正在停顿，等游戏恢复后再归还倍率。
    internal static class EditorDebugTime
    {
        static PlayerController owner;
        static float original, applied;

        internal static bool Blocked(PlayerController player) =>
            EditorApplication.isPaused || Time.timeScale <= 0 || player.GameplayBlocked ||
            player.ReadingMap || player.Combo.Stopped;

        internal static void Set(PlayerController player, float scale)
        {
            if (Blocked(player) || !(scale >= .1f && scale <= 2f)) return;
            // 关窗后立即重新启用时，原先排队的归还不能覆盖这次调节。
            CancelWait();
            float current = Time.timeScale;
            if (owner != player || current != applied) original = current;
            owner = player;
            applied = scale;
            Time.timeScale = scale;
        }

        internal static void Release(bool exitingPlay = false)
        {
            if (ReferenceEquals(owner, null)) return;
            if (Application.isPlaying && owner && Blocked(owner) && !exitingPlay)
            {
                CancelWait();
                EditorApplication.update += Restore;
                EditorApplication.playModeStateChanged += PlayChanged;
                return;
            }
            if (Application.isPlaying && owner && !Blocked(owner) && Time.timeScale == applied)
                Time.timeScale = original;
            CancelWait();
            owner = null;
        }

        static void Restore()
        {
            if (!Application.isPlaying || !owner || !Blocked(owner)) Release();
        }

        static void PlayChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
                Release(true);
        }

        static void CancelWait()
        {
            EditorApplication.update -= Restore;
            EditorApplication.playModeStateChanged -= PlayChanged;
        }
    }
}
