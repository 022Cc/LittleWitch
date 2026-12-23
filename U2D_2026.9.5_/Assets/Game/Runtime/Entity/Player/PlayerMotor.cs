using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerMotor
    {
        readonly float runSpeed, startRate, stopRate, reverseRate;
        readonly BoxCollider2D hitbox;
        readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
        readonly Rigidbody2D body;
        readonly PlayerPlatformDrop drop;
        bool reversing;
        public bool Dropping => drop.Active;
        public readonly PlayerJump Jump;
        public float Movement { get; private set; }
        public int Facing { get; private set; } = 1;
        public Vector2 Feet => body.position - Vector2.up * FootOffset;
        public BoxCollider2D LeftWall { private get; set; }
        public BoxCollider2D RightWall { private get; set; }
        public BoxCollider2D[] ClimbWalls { private get; set; }

        public PlayerMotor(Rigidbody2D body, BoxCollider2D hitbox, in ConfigPlayer.Values settings)
        {
            this.body = body;
            this.hitbox = hitbox;
            drop = new PlayerPlatformDrop(hitbox);
            runSpeed = settings.RunSpeed * H;
            startRate = runSpeed / settings.StartTime;
            stopRate = runSpeed / settings.StopTime;
            reverseRate = 2f * runSpeed / settings.ReverseTime;
            Jump = new PlayerJump(settings);
        }

        public void Read(PlayerInputReader input, bool lockFacing, bool canDrop)
        {
            Movement = input.Move;
            if (!lockFacing) FaceMovement();
            if (drop.Active) return;
            if (input.JumpPressed && input.Down && canDrop && body.velocity.y <= 0f)
            {
                if (drop.Begin(ReadContacts().Support))
                {
                    // 按下时就消费这次跳跃。站在实体地面仍走原有起跳流程。
                    reversing = false;
                    Jump.End(true);
                    return;
                }
            }
            Jump.Read(input.JumpPressed,input.JumpReleased,Time.time,Time.fixedDeltaTime);
        }

        public void RefreshDrop() => drop.Refresh();

        public void FaceMovement()
        {
            if (Movement != 0) Facing = (int)Movement;
        }

        public void StopInput()
        {
            Movement = 0;
            Jump.ClearBuffer();
            drop.Restore();
        }

        public void ResetFacing() => Facing = 1;

        public void EndJump(bool landed = false)
        {
            reversing = false;
            Jump.End(landed);
        }

        public bool Grounded(float maxRise = 0) => body.velocity.y <= maxRise && ReadContacts().Grounded;

        public void StepDash(Vector2 velocity) => body.velocity = ReadContacts(includeSides: true).Limit(velocity);

        // 返回蹬墙方向，供表现和练习场提示使用。
        public int Step(bool recovering, bool held, float guardSpeed, float groundSpeed, MushroomBossBattle queenBattle)
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = body.velocity;
            var contact = ReadContacts(includeSides: true);
            bool grounded = contact.Grounded && velocity.y <= 0f;
            int kick = Jump.Prepare(velocity, Movement, grounded, recovering, contact.ClimbNormal, Time.fixedTime, out bool launch);
            if (kick != 0)
            {
                reversing = false;
                body.velocity = contact.Limit(Jump.Kick(kick, dt));
                return kick;
            }

            float horizontal = recovering ? 0f : HorizontalSpeed(velocity.x, grounded && !launch, dt, guardSpeed, groundSpeed);
            if (queenBattle != null && queenBattle.InFinale)
            {
                float gap = queenBattle.CurtainPosition - body.position.x;
                horizontal = Mathf.Clamp(gap / dt, -runSpeed, runSpeed);
                Facing = Mathf.Abs(gap) > 0.05f ? (gap > 0 ? 1 : -1)
                    : (queenBattle.queen.transform.position.x > body.position.x ? 1 : -1);
            }
            float vertical = Jump.Vertical(body.position.y, velocity.y, grounded, launch, held, dt);
            body.velocity = contact.Limit(new Vector2(horizontal, vertical));
            return 0;
        }

        private float HorizontalSpeed(float current, bool grounded, float dt, float guardSpeed, float groundSpeed)
        {
            float target = Movement * runSpeed * guardSpeed;
            if (!grounded)
            {
                reversing = false;
                return Jump.Steer(current, target, dt);
            }

            target *= groundSpeed;
            if (target == 0f) reversing = false;
            else if (current * target < 0f) reversing = true;
            float rate = target == 0f ? stopRate : reversing ? reverseRate : startRate;
            float speed = Mathf.MoveTowards(current, target, rate * dt);
            if (Mathf.Abs(speed - target) < 0.0001f)
            {
                reversing = false;
                return target;
            }
            return speed;
        }

        // 只排除上下两块黄墙之间完全重合的内边，错开的台阶仍能落脚。
        internal static bool Joined(Bounds lower, Bounds upper)
        {
            const float epsilon = .001f * H;
            return Mathf.Abs(lower.max.y-upper.min.y) <= epsilon &&
                Mathf.Abs(lower.min.x-upper.min.x) <= epsilon &&
                Mathf.Abs(lower.max.x-upper.max.x) <= epsilon;
        }

        bool CoveredTop(Collider2D block)
        {
            if (ClimbWalls == null || block is not BoxCollider2D lower ||
                System.Array.IndexOf(ClimbWalls,lower) < 0) return false;
            var bottom = lower.bounds;
            foreach (var upper in ClimbWalls)
                if (upper && upper != lower && upper.isActiveAndEnabled && Joined(bottom,upper.bounds)) return true;
            return false;
        }

        // 两侧分别记录实体阻挡。只有已授权的墙面能让角色抓墙、蹬墙。
        internal struct Contacts
        {
            public bool Grounded;
            public Collider2D Support;
            public int ClimbNormal { get; private set; }
            bool left, right;

            public void AddSide(float normalX, Bounds player, Bounds wall, bool climbable)
            {
                // 刚越过墙顶或刚从墙底离开时，残留的角点接触不能挡住横移。
                if (player.min.y >= wall.max.y || player.max.y <= wall.min.y) return;
                if (normalX > .85f) left = true;
                else if (normalX < -.85f) right = true;
                else return;
                if (climbable) ClimbNormal = normalX > 0f ? 1 : -1;
            }

            public Vector2 Limit(Vector2 velocity)
            {
                if ((left && velocity.x < 0f) || (right && velocity.x > 0f)) velocity.x = 0f;
                return velocity;
            }
        }

        Contacts ReadContacts(bool includeSides = false)
        {
            Contacts result = default;
            int count = hitbox.GetContacts(contacts);
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = contacts[i];
                if (!contact.enabled) continue;
                Collider2D other = contact.collider == hitbox ? contact.otherCollider :
                    contact.otherCollider == hitbox ? contact.collider : null;
                if (!other || other == hitbox || !other.isActiveAndEnabled || other.isTrigger) continue;
                if (contact.normal.y > .5f && !CoveredTop(other))
                {
                    // 同时站在实体地面和平台边缘时，不忽略任一支撑面。
                    result.Support = result.Grounded && other != result.Support ? null : other;
                    result.Grounded = true;
                }
                if (!includeSides || Mathf.Abs(contact.normal.y) > .5f) continue;
                if (other.usedByEffector && other.TryGetComponent<PlatformEffector2D>(out var platform) &&
                    platform.isActiveAndEnabled && platform.useOneWay) continue;
                bool climbable = other == LeftWall || other == RightWall ||
                    (ClimbWalls != null && other is BoxCollider2D box && System.Array.IndexOf(ClimbWalls,box) >= 0);
                result.AddSide(contact.normal.x, hitbox.bounds, other.bounds, climbable);
            }
            return result;
        }
    }
}
