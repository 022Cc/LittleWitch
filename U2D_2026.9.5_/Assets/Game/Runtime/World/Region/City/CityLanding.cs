using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.World.Room;
using UnityEngine;

namespace LittleWitch.Game.World.Region.City
{
    // 上下站、乘坐方向和操作键是三件事。非城镇梯刚到站时两端都按上返程。
    internal readonly struct CityLanding
    {
        internal readonly float X, Top, Bottom;
        internal readonly bool Queen, Town, Path;
        internal enum Entry { None, Automatic, Up, Down }

        internal CityLanding(int room, float queenFloor = Forest.ForestUpper.QueenFloor)
        {
            Queen = room == 13 || room == 14;
            Town = room >= 25 && room <= 27;
            Path = room == 15;
            X = Town ? CityLift.TownCarX : Queen ? 108.13168f : 86.80f;
            Top = Town ? CityLift.TownTop : Queen ? queenFloor : 18.10f;
            Bottom = Town ? CityLift.TownBottom : Queen ? 16f : 24.10f;
        }

        internal bool Left(Vector2 p) => Mathf.Abs(p.x - X) > 1.46f;

        internal Entry Check(Vector2 p, float vertical, bool dodging, bool topEnabled,
            bool returning, bool selectShaft, out bool onTop)
        {
            onTop = Mathf.Abs(p.y - Top) < .066f;
            if (!(Town || Queen || Path) || Mathf.Abs(p.x - X) > (Queen ? .78f : .94f) || Mathf.Abs(vertical) > .07f || dodging ||
                (onTop ? !topEnabled : Mathf.Abs(p.y - Bottom) > .066f)) return Entry.None;
            if (Town)
            {
                if (!onTop) return Entry.Up;
                return selectShaft ? Entry.Automatic : Entry.Down;
            }
            return returning || (Queen && !onTop) ? Entry.Up : Entry.Automatic;
        }

        internal static InteractionOption Offer(object car, int room, Vector2 point, Entry entry, bool onTop)
        {
            if (entry != Entry.Up && entry != Entry.Down) return default;
            return new InteractionOption(car, room, point, point + Vector2.up * (1.5f * RoomTracker.H),
                onTop ? "乘梯下行" : "乘梯上行", entry == Entry.Up ? InteractionKey.Up : InteractionKey.Down, true);
        }
    }
}
