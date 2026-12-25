using LittleWitch.Game.Entity.Player;
using UnityEngine;

namespace LittleWitch.Game.Entity.Interaction
{
    // 仅保留淡出所需的文字和方向，不持有可执行目标或乘梯请求。
    internal struct InteractionPrompt
    {
        int room;
        float visibility, arrival;
        internal string Text { get; private set; }
        internal InteractionKey Key { get; private set; }
        internal string Stick { get; private set; }
        internal float Alpha => visibility * visibility * (3 - 2 * visibility);
        internal float Offset => -6f * (1 - arrival) * (1 - arrival);

        internal void Tick(int currentRoom, in InteractionOption option, PromptDevice device, float dt)
        {
            if (currentRoom != room || currentRoom <= 0) this = default;
            if (currentRoom <= 0) return;
            if (option.Source != null && option.Room == currentRoom)
            {
                room = currentRoom;
                Text = option.Text;
                Key = option.Key;
                Stick = device switch
                {
                    PromptDevice.Gamepad => "LS",
                    PromptDevice.PlayStation => "L",
                    _ => ""
                };
                visibility = Mathf.Min(1, visibility + dt / .15f);
                arrival = Mathf.Min(1, arrival + dt / .15f);
            }
            else
            {
                visibility = Mathf.Max(0, visibility - dt / .12f);
                if (visibility <= .00001f) this = default;
            }
        }
    }
}
