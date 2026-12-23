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
        readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
        float recoverUntil;
        public bool Active { get; private set; }
        public bool Recovering => Time.time < recoverUntil;
        public bool LockedStep => Time.fixedTime + .00001f < recoverUntil;

        public void Reset()
        {
            Active = false;
            recoverUntil = 0;
        }

        public void Start(Rigidbody2D body)
        {
            Active = true;
            body.velocity = Vector2.down * speed;
        }

        public void Step(Rigidbody2D body, BoxCollider2D hitbox, ISlamSurface terrain,
            PlayerMotor motor, PlayerVisual visual, PlayerCombat combat)
        {
            float feet = body.position.y - FootOffset;
            Collider2D surface = null;
            float surfaceY = feet;
            int count = hitbox.GetContacts(contacts);
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = contacts[i];
                if (contact.normal.y < 0.75f || Mathf.Abs(contact.point.y - feet) > 0.12f)
                    continue;

                surface = contact.collider == hitbox ? contact.otherCollider : contact.collider;
                surfaceY = contact.point.y;
                if (terrain.IsCrackedFloor(surface))
                    break;
            }

            if (surface == null)
            {
                body.velocity = Vector2.down * speed;
                return;
            }

            Active = false;
            motor.EndJump(true);
            recoverUntil = Time.fixedTime + recovery;
            body.velocity = Vector2.zero;
            visual.Impact(recovery);
            if (terrain.ResolveSlam(new Vector2(body.position.x, surfaceY), surface))
                combat.MarkCombat();
        }
    }
}
