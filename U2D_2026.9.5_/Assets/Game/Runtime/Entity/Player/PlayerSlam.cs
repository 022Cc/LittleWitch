using System.Collections.Generic;
using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Data.Config;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Entity.Player
{
    internal interface ISlamSurface
    {
        bool IsCrackedFloor(Collider2D surface);
        bool ResolveSlam(Vector2 point, Collider2D surface);
    }

    internal sealed class PlayerSlam
    {
        readonly float speed, recovery;

        public PlayerSlam(in ConfigPlayer.Values settings)
        {
            speed = settings.SlamSpeed * H;
            recovery = settings.SlamRecovery;
        }
        readonly List<(Collider2D surface, float normalY, float y)> floors = new(8);
        float recoverUntil;
        public bool Active { get; private set; }
        public bool Recovering => Time.time < recoverUntil;
        public bool LockedStep => Time.fixedTime + .00001f < recoverUntil;

        public void Reset()
        {
            Active = false;
            recoverUntil = 0;
        }

        public void Start(PlayerMotor motor)
        {
            Active = true;
            motor.Move(Vector2.down * speed);
        }

        internal static bool IsImpact(float normalY, float distanceFromFeet) =>
            normalY >= .75f && Mathf.Abs(distanceFromFeet) <= .12f;

        public void Step(ISlamSurface terrain, PlayerMotor motor, PlayerVisual visual, PlayerCombat combat)
        {
            var feet = motor.Feet;
            var contact = motor.ReadContacts(resolveMotion: true, floors: floors);
            Collider2D surface = null;
            float surfaceY = feet.y;
            // 同时落在裂纹板和普通地面时，优先结算裂纹板。
            foreach (var floor in floors)
            {
                if (!IsImpact(floor.normalY, floor.y - feet.y)) continue;
                surface = floor.surface;
                surfaceY = floor.y;
                if (terrain.IsCrackedFloor(surface))
                    break;
            }

            if (surface == null)
            {
                motor.Apply(contact, Vector2.down * speed);
                return;
            }

            Active = false;
            motor.EndJump(true);
            recoverUntil = Time.fixedTime + recovery;
            motor.Apply(contact, Vector2.zero);
            visual.Impact(recovery);
            CoreEntry.Audio?.Play(AudioCue.Slam);
            if (terrain.ResolveSlam(new Vector2(feet.x, surfaceY), surface))
                combat.MarkCombat();
        }
    }
}
