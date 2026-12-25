using System;
using System.IO;
using LittleWitch.Game.Core;
using UnityEngine;

namespace LittleWitch.Game.Data.Save
{
    internal static class SaveGame
    {
        static SaveSlot slot;
        internal static bool IsDebug { get; private set; }
        internal static string LoadError { get; private set; }
        internal static bool UsingTestSlot => slot?.Testing ?? TestRequested;

        static bool TestRequested
        {
            get
            {
#if UNITY_EDITOR
                return Environment.GetEnvironmentVariable("LITTLEWITCH_SAVE_TEST") == "1";
#else
                return false;
#endif
            }
        }

        static bool Open(out string error)
        {
            error = null;
            if (slot != null) return true;
            string root = Application.persistentDataPath;
            if (string.IsNullOrEmpty(root))
            {
                error = "存档目录不可用。";
                return false;
            }
            slot = new SaveSlot(root, TestRequested);
            return true;
        }

        internal static bool HasSave
        {
            get
            {
                bool found = Open(out var error) && slot.Inspect(out error);
                LoadError = error;
                return found;
            }
        }

        internal static bool TryPrepare(CoreSession session, bool resume, out string error)
        {
            if (!Open(out error) || !slot.Prepare(session, resume, out error))
            {
                LoadError = error;
                return false;
            }
            IsDebug = false;
            LoadError = null;
            return true;
        }

        internal static bool CanSave(CoreSession session) => !IsDebug && slot?.Owns(session) == true;

        static bool Save(CoreSession session, bool playableFrame, out string error, bool manualRest = false)
        {
            error = null;
            if (session.Vitals.DebugHealth || session.Vitals.DebugMana) MarkDebug();
            return !CanSave(session) || slot.Save(session, playableFrame, out error, manualRest);
        }

        internal static bool TrySave(CoreSession session, out string error) => Save(session, false, out error);

        // 仅正式地图在可操作帧调用。直接 Play 没有 Prepare，故不会创建文件。
        internal static bool AutoSave(CoreSession session, out string error, bool manualRest = false) =>
            Save(session, true, out error, manualRest);

        internal static void MarkDebug() => IsDebug = true;

        internal static void Reset()
        {
            slot = null;
            IsDebug = false;
            LoadError = null;
        }

        internal static void ClearTestSave()
        {
#if UNITY_EDITOR
            string root = Application.persistentDataPath;
            if (string.IsNullOrEmpty(root)) return;
            if (slot?.Testing == true) MarkDebug();
            try { SaveSlot.ClearTest(root); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("未能清除验证槽：" + e.Message);
            }
#endif
        }
    }
}
