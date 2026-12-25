using LittleWitch.Game.Core;
using System;
using System.IO;
using LittleWitch.Framework;

namespace LittleWitch.Game.Data.Save
{
    // 一次准备只对原会话本轮有效。加载过程中或跳房 Reset 后，不具备写入资格。
    internal sealed class SaveSlot
    {
        const int Version = 1;
        readonly SlotStorage storage;
        readonly string directory;
        CoreSession owner;
        int generation;
        bool entered, saveFailed;
        SlotStatus expected;
        string previous;
        (string checkpoint, int world, int abilities, int health, float mana) saved;
        internal bool Testing { get; }

        static string DirectoryFor(string root, bool testing) =>
            Path.Combine(root, "LittleWitch", testing ? "Verification" : "Progress");

        internal SaveSlot(string root, bool testing)
        {
            Testing = testing;
            directory = DirectoryFor(root, testing);
            storage = new SlotStorage(directory, Version);
        }

        internal static void ClearTest(string root)
        {
            if (string.IsNullOrEmpty(root)) return;
            var folder = DirectoryFor(root, true);
            if (!Directory.Exists(folder)) return;
            File.Delete(Path.Combine(folder, "slot-0.sav"));
            File.Delete(Path.Combine(folder, "slot-1.sav"));
            foreach (var path in Directory.EnumerateFiles(folder, "slot-0.sav.*.damaged"))
            {
                var parts = Path.GetFileName(path).Split('.');
                if (parts.Length == 4 && parts[0] == "slot-0" && parts[1] == "sav" &&
                    Guid.TryParseExact(parts[2], "N", out _) && parts[3] == "damaged")
                    File.Delete(path);
            }
        }

        SlotStatus Read(out SaveRecord record, out string raw, out string error)
        {
            record = null;
            var status = storage.Read(0, out raw);
            if (status == SlotStatus.Ok && !SaveRecord.TryParse(raw, out record)) status = SlotStatus.Corrupt;
            error = status switch
            {
                SlotStatus.VersionMismatch => "存档版本不兼容，已保留原档。",
                SlotStatus.Corrupt => "存档损坏，无法继续。确认新游戏后将保留损坏文件。",
                SlotStatus.IoError => "无法读取存档，请检查目录权限。",
                _ => null
            };
            return status;
        }

        internal bool Inspect(out string error) => Read(out _, out _, out error) == SlotStatus.Ok;

        internal bool Prepare(CoreSession session, bool resume, out string error)
        {
            var status = Read(out var data, out var raw, out error);
            if (status == SlotStatus.IoError || status == SlotStatus.VersionMismatch) return false;
            if (resume && status != SlotStatus.Ok)
            {
                error ??= "未找到可继续的存档。";
                return false;
            }

            // UI 已完成覆盖确认。此处不写盘，即使区域加载失败也可继续原档。
            session.Reset();
            session.Vitals.DebugHealth = session.Vitals.DebugMana = false;
            if (resume) data.Restore(session);
            owner = session;
            generation = session.Generation;
            entered = saveFailed = false;
            previous = raw;
            expected = status;
            saved = default;
            error = null;
            return true;
        }

        internal bool Owns(CoreSession session) =>
            owner != null && session == owner && generation == session.Generation;

        internal bool Save(CoreSession session, bool playableFrame, out string error, bool manualRest = false)
        {
            error = null;
            if (!Owns(session)) return true;
            if (playableFrame) entered = true;
            if (!entered) return true;

            var p = session.Player;
            var stamp = (session.Checkpoint.Id, session.World.Revision, SaveRecord.Abilities(p), p.MaxHealth, p.MaxMana);
            // 失败后只允许主动休息或暂停菜单重试。同一休息点重复存档也要核对磁盘。
            if (playableFrame && !manualRest && (saveFailed || stamp == saved)) return true;
            var raw = SaveRecord.Encode(session);
            saveFailed = true;
            if (!SaveRecord.TryParse(raw, out _))
            {
                error = "检查点或进度无效，已保留原档。";
                return false;
            }

            var status = Read(out _, out var current, out var issue);
            if (status != expected || current != previous)
            {
                error = issue ?? "存档已在外部变更，为保护进度已停止写入。";
                return false;
            }
            try
            {
                if (status == SlotStatus.Corrupt)
                {
                    var damaged = Path.Combine(directory, "slot-0.sav");
                    File.Copy(damaged, damaged + "." + Guid.NewGuid().ToString("N") + ".damaged");
                }
                if (status != SlotStatus.Ok || raw != previous)
                {
                    if (status == SlotStatus.Ok) storage.Write(1, previous);
                    storage.Write(0, raw);
                }
                expected = SlotStatus.Ok;
                previous = raw;
                saved = stamp;
                saveFailed = false;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                error = "存档写入失败，请检查空间和权限后重试。";
                return false;
            }
        }
    }
}
