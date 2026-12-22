using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LittleWitch.Game.Model;
using SpellPractice;

namespace LittleWitch.Game.Save
{
    // SlotStorage 的版本 1。只保存稳定标识和进度，不序列化场景对象或临时战斗状态。
    internal sealed class SaveRecord
    {
        const int Dash = 1, Wall = 2, Slam = 4, Ranged = 8, Heavy = 16, Selected = 32;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static readonly HashSet<string> Rooms = new(Enumerable.Range(1, DesertRoute.Bottom).Select(ForestRooms.RoomId));

        string checkpoint;
        int health, abilities;
        float mana;
        string[] visits;
        readonly HashSet<ModelWorld.Flag> flags = new();

        internal static int Abilities(ModelPlayer p) =>
            (p.Dash ? Dash : 0) | (p.WallJump ? Wall : 0) | (p.Slam ? Slam : 0) |
            (p.RangedCompanion ? Ranged : 0) | (p.HeavyCompanion ? Heavy : 0) | (p.HeavySelected ? Selected : 0);

        internal static string Encode(CoreSession s)
        {
            var p = s.Player;
            string rooms = string.Join(",", s.World.VisitedRooms.OrderBy(x => x, StringComparer.Ordinal));
            string ids = string.Join(",", s.World.Flags.Select(f => (int)f).OrderBy(x => x));
            return FormattableString.Invariant($"{s.Checkpoint.Id}|{p.MaxHealth}|{p.MaxMana:R}|{Abilities(p)}|{rooms}|{ids}");
        }

        internal static bool TryParse(string data, out SaveRecord result)
        {
            result = null;
            if (string.IsNullOrEmpty(data) || data.Length > 4096) return false;
            string[] fields = data.Split('|');
            var record = new SaveRecord();
            if (fields.Length != 6 || !ForestCheckpoint.TryPosition(fields[0], out _) ||
                !int.TryParse(fields[1], NumberStyles.None, Invariant, out record.health) ||
                record.health < 1 || record.health > 99 ||
                !float.TryParse(fields[2], NumberStyles.AllowDecimalPoint, Invariant, out record.mana) ||
                !(record.mana >= 1 && record.mana <= 99) ||
                !int.TryParse(fields[3], NumberStyles.None, Invariant, out record.abilities) ||
                record.abilities > 63 || (record.abilities & (Heavy | Selected)) == Selected) return false;

            record.checkpoint = fields[0];
            record.visits = fields[4].Length == 0 ? Array.Empty<string>() : fields[4].Split(',');
            if (record.visits.Any(id => !Rooms.Contains(id)) ||
                record.visits.Distinct().Count() != record.visits.Length) return false;
            if (fields[5].Length != 0)
                foreach (var value in fields[5].Split(','))
                {
                    if (!int.TryParse(value, NumberStyles.None, Invariant, out var id) ||
                        !Enum.IsDefined(typeof(ModelWorld.Flag), id) || !record.flags.Add((ModelWorld.Flag)id))
                        return false;
                }
            result = record;
            return true;
        }

        internal void Restore(CoreSession session)
        {
            var p = session.Player;
            p.RestoreLimits(health, mana);
            if ((abilities & Dash) != 0) p.LearnDash();
            if ((abilities & Wall) != 0) p.LearnWallJump();
            if ((abilities & Slam) != 0) p.LearnSlam();
            if ((abilities & Ranged) != 0) p.RecruitCompanion();
            if ((abilities & Heavy) != 0) p.RecruitHeavy();
            p.SelectHeavy((abilities & Selected) != 0);
            foreach (var id in visits) session.World.Visit(id);
            foreach (var flag in flags) session.World.Set(flag);
            ForestCheckpoint.TryPosition(checkpoint, out var position);
            int dot = checkpoint.IndexOf('.');
            session.Checkpoint.Set(checkpoint.Substring(0, dot), checkpoint.Substring(dot + 1), position);
            session.Vitals.Restore();
        }
    }
}
