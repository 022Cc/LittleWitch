using UnityEngine;

namespace LittleWitch.Game.Data.Model
{
    internal sealed class ModelCheckpoint
    {
        // 同一房间可能有试玩落点、存档点或技能拾取点。位置沿用地图单位。
        public string RoomId { get; private set; }
        string pointId;
        public string Id { get; private set; }
        public Vector2 Position { get; private set; }

        public void Set(string room, string point, Vector2 position)
        {
            if (RoomId != room || pointId != point)
            {
                RoomId = room;
                pointId = point;
                Id = room == null ? null : room + "." + point;
            }
            Position = position;
        }

        public void Clear()
        {
            Id = RoomId = pointId = null;
            Position = default;
        }
    }
}
