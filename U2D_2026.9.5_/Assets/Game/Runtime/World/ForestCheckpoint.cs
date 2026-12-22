using UnityEngine;
using LittleWitch.Game.Model;
using LittleWitch.Game.Player;

namespace SpellPractice
{
    internal sealed class ForestCheckpoint
    {
        readonly ModelCheckpoint point;
        readonly PlayerVitals vitals;
        public Vector2 Position => point.Position;

        // 继续游戏只接受正式检查点，落点随地图定义更新。F06 在场景装配时再对齐实际拾取物。
        internal static readonly Vector2 SecondRest = new(28.6f, 10.4f);

        internal static bool TryPosition(string id, out Vector2 position)
        {
            switch (id)
            {
                case "F01.Spawn": position = ForestRoute.Starts[0]; return true;
                case "F02.Rest": position = SecondRest; return true;
                case "F06.Dash": position = new Vector2(8.35f, 18.7f); return true;
                case "F12.Rest": position = ForestUpper.Rest; return true;
                case "F14.Companion": position = ForestCity.CityStarts[0]; return true;
                case "C03.Rest": position = ForestCity.TownSave; return true;
                case "R01.Rest": position = RockRoute.Save; return true;
                case "R20.Skill": position = RockRoute.Skill; return true;
                case "D01.Rest": position = DesertRoute.Save; return true;
                case "D21.Slam": position = DesertRoute.Skill; return true;
                default: position = default; return false;
            }
        }

        public ForestCheckpoint(ModelCheckpoint point, PlayerVitals vitals)
        {
            this.point = point;
            this.vitals = vitals;
        }

        public void Set(string room, string id, Vector2 position, bool heal = false)
        {
            point.Set(room, id, position);
            if (heal) vitals.Heal();
        }

        public void Trial(int room, Vector2 position) => Set(ForestRooms.RoomId(room), "Trial", position);
    }
}
