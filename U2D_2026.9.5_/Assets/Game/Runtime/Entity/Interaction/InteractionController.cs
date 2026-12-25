using UnityEngine;

namespace LittleWitch.Game.Entity.Interaction
{
    internal sealed class InteractionController
    {
        InteractionOption previous, pending;
        internal InteractionOption Current { get; private set; }
        Vector2 feet;
        int room, usedFrame = -1;
        bool usedUp, usedDown;
        float distance;

        internal void Begin(int currentRoom, Vector2 playerFeet)
        {
            if (room != currentRoom) Clear();
            previous = Current;
            Current = default;
            room = currentRoom;
            feet = playerFeet;
            distance = float.PositiveInfinity;
        }

        internal void Offer(in InteractionOption option, bool available = true)
        {
            if (!available || room <= 0 || option.Room != room || option.Source == null) return;
            float d = Vector2.Distance(option.Point, feet);
            // 半个美术像素内沿用原目标，避免插值误差在分界线上反复切换。
            const float tie = .5f / 96f;
            if (d > distance + tie) return;
            if (Mathf.Abs(d - distance) <= tie)
            {
                if (Current.Same(previous)) return;
                if (!option.Same(previous) && d >= distance) return;
            }
            Current = option;
            distance = d;
        }

        internal void Clear()
        {
            Current = previous = pending = default;
            room = 0;
        }

        // 休息和场景事件只认按下边沿。升降机保留按住走上平台的操作，但一次乘坐后必须松开。
        internal bool TryUse(int frame, bool upPressed, bool downPressed, bool rideUp, bool rideDown)
        {
            if (frame == usedFrame) return false;
            if (!pending.Same(Current)) pending = default;
            if (!rideUp || upPressed) usedUp = false;
            if (!rideDown || downPressed) usedDown = false;
            if (Current.Source == null) return false;
            bool up = Current.Key == InteractionKey.Up;
            bool pressed = up ? upPressed : downPressed;
            bool board = up ? rideUp && !usedUp : rideDown && !usedDown;
            if (!(Current.Lift ? board : pressed)) return false;
            usedFrame = frame;
            if (up) usedUp = true;
            else usedDown = true;
            // 同一帧目标发生替换时，不把刚对原提示按下的键送给另一个目标。
            if (pressed && previous.Source != null && !previous.Same(Current)) return false;
            if (Current.Lift) pending = Current;
            return true;
        }

        // 只交给下一次物理步。到站、切房或目标改变时不能转交请求。
        internal InteractionOption TakeLift()
        {
            var request = pending;
            pending = default;
            return request;
        }
    }
}
