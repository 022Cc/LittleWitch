using LittleWitch.Game.Data.Config;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerDash
    {
        readonly float speed, runSpeed, protection, cooldown;
        readonly int totalSteps, brakeSteps;

        public PlayerDash(in ConfigPlayer.Values settings)
        {
            speed = settings.DodgeSpeed * H;
            runSpeed = settings.RunSpeed * H;
            brakeSteps = settings.DodgeBrakeSteps;
            totalSteps = settings.DodgeCruiseSteps + brakeSteps;
            protection = settings.DodgeProtection;
            cooldown = settings.DodgeCooldown;
        }
        int dodgeSteps;
        float nextDodgeAt, invulnerableUntil;
        public bool Active => dodgeSteps > 0;
        public bool Invulnerable => Time.time < invulnerableUntil;
        public float Ready => Mathf.Clamp01(1f - (nextDodgeAt - Time.time) / cooldown);

        public bool TryStart()
        {
            if (Active || Time.time < nextDodgeAt) return false;
            dodgeSteps = totalSteps;
            invulnerableUntil = Time.time + protection;
            nextDodgeAt = Time.time + cooldown;
            return true;
        }

        public Vector2 Step(int facing)
        {
            float brake = 1f - (dodgeSteps - 1f) / brakeSteps;
            dodgeSteps--;
            return new Vector2(facing * Mathf.Lerp(speed, runSpeed, brake), 0f);
        }

        public void Reset()
        {
            dodgeSteps = 0;
            invulnerableUntil = nextDodgeAt = 0;
        }
    }
}
