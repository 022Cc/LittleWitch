using System.Collections.Generic;
using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.World;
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
        PlayerFootsteps footsteps;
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
            ReadDirection(input.Move, lockFacing);
            if (drop.Active) return;
            if (input.JumpPressed && input.Down && canDrop)
            {
                var contact = ReadContacts();
                if (Supported(contact, 0, out var seed) && drop.Begin(contact.Support))
                {
                    // 下穿立即脱离托升速度。
                    if (seed)
                        body.velocity = new Vector2(body.velocity.x, Mathf.Min(0, body.velocity.y));
                    // 按下时就消费这次跳跃。站在实体地面仍走原有起跳流程。
                    reversing = false;
                    Jump.End(true);
                    return;
                }
            }
            Jump.Read(input.JumpPressed,input.JumpReleased,Time.time,Time.fixedDeltaTime);
        }

        public void ReadDirection(int move, bool lockFacing = false)
        {
            Movement = move;
            if (!lockFacing) FaceMovement();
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
            if (landed) footsteps = default;
        }

        public bool Grounded(float maxRise = 0) => Supported(ReadContacts(), maxRise, out _);

        bool Supported(Contacts contact, float maxRise, out DandelionSeed seed)
        {
            seed = null;
            if (!contact.Grounded) return false;
            var surface = contact.Support;
            // 在物理步前后都可能查询着地，容许支撑面这两步间的速度变化。
            if (surface && surface.attachedRigidbody && surface.TryGetComponent(out seed))
                maxRise = Mathf.Max(maxRise, Mathf.Max(seed.Previous.y, seed.Velocity.y) + .08f);
            return body.velocity.y <= maxRise;
        }

        // 运动平台先报告本步速度。MovePosition 要等物理模拟才生效，不能读上一帧的速度代替。
        internal void Move(Vector2 relative, Collider2D carrier = null, Vector2 carrierVelocity = default)
        {
            var contact = ReadContacts(true, carrier, carrierVelocity);
            Apply(contact, relative, carrierVelocity);
        }

        internal void Apply(in Contacts contact, Vector2 relative, Vector2 carrierVelocity = default) =>
            body.velocity = contact.Limit(relative, carrierVelocity);

        // 返回蹬墙方向，供表现和练习场提示使用。
        public int Step(bool recovering, bool held, float guardSpeed, float groundSpeed, MushroomBossBattle queenBattle)
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = body.velocity;
            var contact = ReadContacts(resolveMotion: true);
            bool grounded = Supported(contact, 0, out var seed);
            if (grounded && seed) velocity.x -= seed.Previous.x;
            int kick = Jump.Prepare(velocity, Movement, grounded, recovering, contact.ClimbNormal, Time.fixedTime, out bool launch);
            if (kick != 0)
            {
                reversing = false;
                Apply(contact, Jump.Kick(kick, dt));
                CoreEntry.Audio?.Play(AudioCue.Jump);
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
            var next = new Vector2(horizontal, vertical);
            bool carried = grounded && seed && !launch;
            if (carried) seed.Stand();
            Vector2 carrier = carried ? seed.Velocity : Vector2.zero;
            Apply(contact, next, carrier);
            float relative = Movement == 0 ? 0 : Mathf.Abs(body.velocity.x - carrier.x);
            var cue = footsteps.Sample(grounded, launch, body.position.y / H, relative / runSpeed * dt);
            if (cue.HasValue) CoreEntry.Audio?.Play(cue.Value);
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

        // 每个轴上，正法线限制速度下界，负法线限制上界。静止表面的速度为零。
        struct Axis
        {
            float? min, max;

            public void Add(float normal, float speed)
            {
                if (normal > 0) min = Mathf.Max(min ?? speed, speed);
                else max = Mathf.Min(max ?? speed, speed);
            }

            public float Limit(float speed)
            {
                float lower = min ?? float.NegativeInfinity;
                float upper = max ?? float.PositiveInfinity;
                // 两个面相向挤压，没有可行速度时停止主动移动，交给物理求解。
                return lower > upper ? 0f : Mathf.Clamp(speed, lower, upper);
            }
        }

        internal struct Contacts
        {
            public bool Grounded;
            public Collider2D Support;
            public int ClimbNormal { get; private set; }
            Axis horizontal, vertical;

            public void AddSide(float normalX, Bounds player, Bounds wall, bool climbable, float speed = 0)
            {
                // 刚越过墙顶或刚从墙底离开时，残留的角点接触不能挡住横移。
                if (player.min.y >= wall.max.y || player.max.y <= wall.min.y) return;
                if (Mathf.Abs(normalX) <= .85f) return;
                horizontal.Add(normalX, speed);
                if (climbable) ClimbNormal = normalX > 0f ? 1 : -1;
            }

            public void AddVertical(float normalY, float speed)
            {
                if (Mathf.Abs(normalY) > .85f) vertical.Add(normalY, speed);
            }

            public Vector2 Limit(Vector2 relative, Vector2 carrier = default) =>
                new(horizontal.Limit(relative.x + carrier.x), vertical.Limit(relative.y + carrier.y));
        }

        static Vector2 SurfaceVelocity(Collider2D surface, Collider2D carrier, Vector2 carrierVelocity)
        {
            if (surface == carrier) return carrierVelocity;
            var motion = surface.attachedRigidbody;
            if (!motion || motion.bodyType != RigidbodyType2D.Kinematic) return Vector2.zero;
            return surface.TryGetComponent(out DandelionSeed seed) ? seed.Velocity : motion.velocity;
        }

        internal Contacts ReadContacts(bool resolveMotion = false, Collider2D carrier = null,
            Vector2 carrierVelocity = default, List<(Collider2D surface, float normalY, float y)> floors = null)
        {
            floors?.Clear();
            Contacts result = default;
            int count = hitbox.GetContacts(contacts);
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = contacts[i];
                if (!contact.enabled) continue;
                Collider2D other = contact.collider == hitbox ? contact.otherCollider :
                    contact.otherCollider == hitbox ? contact.collider : null;
                if (!other || other == hitbox || !other.isActiveAndEnabled || other.isTrigger) continue;
                // IgnoreCollision 之后旧接触可能仍在本步的缓存中。
                if (drop.Ignores(other)) continue;
                if (contact.normal.y > .5f)
                {
                    if (CoveredTop(other)) continue;
                    floors?.Add((other, contact.normal.y, contact.point.y));
                    // 同时站在实体地面和平台边缘时，不忽略任一支撑面。
                    result.Support = result.Grounded && other != result.Support ? null : other;
                    result.Grounded = true;
                    if (resolveMotion) result.AddVertical(contact.normal.y, SurfaceVelocity(other, carrier, carrierVelocity).y);
                    continue;
                }
                if (!resolveMotion) continue;
                if (other.usedByEffector && other.TryGetComponent<PlatformEffector2D>(out var platform) &&
                    platform.isActiveAndEnabled && platform.useOneWay) continue;
                var speed = SurfaceVelocity(other, carrier, carrierVelocity);
                if (contact.normal.y < -.5f)
                {
                    result.AddVertical(contact.normal.y, speed.y);
                    continue;
                }
                bool climbable = other == LeftWall || other == RightWall ||
                    (ClimbWalls != null && other is BoxCollider2D box && System.Array.IndexOf(ClimbWalls,box) >= 0);
                result.AddSide(contact.normal.x, hitbox.bounds, other.bounds, climbable, speed.x);
            }
            return result;
        }
    }
}
