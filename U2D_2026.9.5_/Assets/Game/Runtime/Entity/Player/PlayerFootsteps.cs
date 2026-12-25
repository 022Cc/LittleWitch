using System;
using LittleWitch.Game.Manager.Audio;

namespace LittleWitch.Game.Entity.Player
{
    // 高度按身高计。步频跟随相对地面的速度，站在移动平台上不累加。
    internal struct PlayerFootsteps
    {
        float apex, stride;
        bool airborne;

        internal AudioCue? Sample(bool grounded, bool launch, float height, float runSeconds)
        {
            if (launch || !grounded)
            {
                apex = airborne && !launch ? Math.Max(apex, height) : height;
                airborne = true;
                stride = 0;
                return launch ? AudioCue.Jump : null;
            }
            bool land = airborne && apex - height >= .32f;
            airborne = false;
            if (land)
            {
                stride = -.1f;
                return AudioCue.Land;
            }
            if (runSeconds <= 0)
            {
                stride = 0;
                return null;
            }
            stride += runSeconds;
            if (stride < .12f) return null;
            stride -= .34f; // Run 的半个循环
            return AudioCue.Step;
        }
    }
}
