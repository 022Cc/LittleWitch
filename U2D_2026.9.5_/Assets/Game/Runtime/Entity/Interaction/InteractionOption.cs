using UnityEngine;

namespace LittleWitch.Game.Entity.Interaction
{
    public enum InteractionKey { Up, Down }

    // Point 决定距离排序，Anchor 用于检查目标是否在相机画面内。
    internal readonly struct InteractionOption
    {
        internal readonly object Source;
        internal readonly int Room;
        internal readonly Vector2 Point, Anchor;
        internal readonly string Text;
        internal readonly InteractionKey Key;
        internal readonly bool Lift;

        internal InteractionOption(object source, int room, Vector2 point, Vector2 anchor, string text,
            InteractionKey key = InteractionKey.Up, bool lift = false)
        {
            Source = source;
            Room = room;
            Point = point;
            Anchor = anchor;
            Text = text;
            Key = key;
            Lift = lift;
        }

        internal bool Same(in InteractionOption other) =>
            Source != null && ReferenceEquals(Source, other.Source) && Room == other.Room &&
            Key == other.Key && Text == other.Text && Lift == other.Lift;
    }
}
