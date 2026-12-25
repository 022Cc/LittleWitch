using System;
using System.Collections.Generic;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.Entity.Enemy
{
    internal sealed class EnemyFirefly : MonoBehaviour, IMeleeTarget
    {
        [Serializable] internal struct Origin { public Sprite sprite; public Vector2 center; }
        [SerializeField] internal Animator animator;
        [SerializeField] internal Transform aim;
        [SerializeField] internal SpriteRenderer body, tail, bulb, warning, burst, smoke, flame, ember;
        [SerializeField] internal Origin[] origins;
        [SerializeField] internal Sprite[] bulbFrames, warningFrames, burstFrames, smokeFrames, flameFrames, emberFrames;
        [SerializeField] internal Vector2[] lamps;
        [SerializeField] internal float[] lift, landing;

        const int Fps = 30, Charge = 45, Release = 76, Regrow = 113, Full = 161;
        const float Pixel = 1f / 292, Tick = 1f / Fps;
        static readonly int Flight = Animator.StringToHash("Base Layer.Flight"),
            Turn = Animator.StringToHash("Base Layer.Turn"), Fall = Animator.StringToHash("Base Layer.Fall"),
            Land = Animator.StringToHash("Base Layer.Land");
        static readonly int MainTex = Shader.PropertyToID("_MainTex"), Flash = Shader.PropertyToID("_Flash"),
            Tint = Shader.PropertyToID("_FlashColor"), Fade = Shader.PropertyToID("_Dissolve");
        readonly Dictionary<Sprite, Vector3> offsets = new();
        readonly RaycastHit2D[] hits = new RaycastHit2D[12];
        readonly CombatReceiver receiver = new();
        MaterialPropertyBlock block;
        SpriteRenderer halo;
        RoomTracker rooms;
        ConfigEnemy.Values config;
        ConfigCombat.Values staff;
        Action defeated;
        enum Phase { Fly, Hover, Recover, Dying, Ground }
        Phase phase;
        Vector2 home, position, origin, impact, lamp;
        float clock, flash, patrol, lampStart;
        int face, force, frame, age, falling, delay, blast, room, detachedFrame;
        bool present;
        internal bool Visible => isActiveAndEnabled && present && receiver.Health > 0;
        // 普攻可能在本帧敌人更新前发生。致命脱灯不能计入命中之前的整帧时间。
        internal float FrameDelta => detachedFrame == Time.frameCount ? 0 : Time.deltaTime;
        Bounds Box => new(aim.position, aim.lossyScale);

        internal void Bind(ConfigEnemy.Values settings, ConfigCombat.Values combat, RoomTracker map, Action killed)
        {
            config = settings;
            staff = combat;
            rooms = map;
            defeated = killed;
            home = map.Point(settings.FireflyHome.x, settings.FireflyHome.y);
            room = map.RoomAt(settings.FireflyHome);
            transform.position = home;
            block ??= new MaterialPropertyBlock();
            // 原片前摇的峰值透明度只有 62/255。在浅色地面叠一层同落点的金色底光。
            if (!halo)
            {
                halo = Instantiate(warning, transform, false);
                halo.name = "Halo";
                halo.sortingOrder = warning.sortingOrder - 1;
            }
            if (offsets.Count == 0)
                foreach (var entry in origins) offsets.Add(entry.sprite, entry.center * Pixel);
            Restart();
        }

        internal void Restart()
        {
            gameObject.SetActive(true);
            receiver.Reset(config.FireflyHealth);
            face = -1;
            position = home + Vector2.up * (config.PatrolHeight * H);
            phase = Phase.Fly;
            frame = age = 0;
            falling = blast = -1;
            detachedFrame = -1;
            clock = flash = patrol = 0;
            present = false;
            animator.speed = 0;
            Sample();
        }

        public bool TryGetHurtbox(out int id, out Bounds area)
        {
            id = aim.GetInstanceID();
            area = Box;
            return Visible && receiver.CanReceive(Time.timeAsDouble);
        }

        public MeleeResult Receive(in MeleeAttack attack) =>
            Strike(attack.Heavy ? staff.SecondDamage : staff.FirstDamage, attack.Facing);

        internal bool Slam(Vector2 point, float radius) => Visible && Box.SqrDistance(point) <= radius * radius &&
            Strike(staff.SecondDamage, point.x < position.x ? 1 : -1).Hit;

        internal MeleeResult Strike(int damage, int facing)
        {
            if (!Visible || Mathf.Abs(facing) != 1) return default;
            int actual = receiver.Receive(damage, 0, Time.timeAsDouble, config.Protection);
            if (actual == 0) return default;
            flash = config.Flash;
            if (receiver.Health == 0)
            {
                // 076 已把灯交给独立时钟。直到 161 才恢复所有权，残光不算第二颗灯。
                if (frame < Release || frame >= Full)
                {
                    clock = 0;
                    detachedFrame = Time.frameCount;
                    Drop(true);
                }
                origin = position;
                force = facing;
                phase = Phase.Dying;
                flash = 2 * Tick;
                age = 0;
                defeated();
            }
            Sample();
            return new MeleeResult(actual);
        }

        internal bool Advance(float dt, Bounds player, bool canHurt)
        {
            var feet = rooms.ToMap((Vector2)player.center - Vector2.up * PlayerController.FootOffset);
            if (rooms.RoomAt(feet) != room || player.center.y < home.y)
            {
                if (present)
                {
                    if (receiver.Health > 0) Restart();
                    else gameObject.SetActive(false);
                }
                return false;
            }
            present = true;
            clock += dt;
            bool damage = false, changed = false;
            while (clock + .000001f >= Tick)
            {
                changed = true;
                clock -= Tick;
                flash -= Tick;
                damage |= StepLamp(player, canHurt);
                age++;
                switch (phase)
                {
                    case Phase.Fly: Fly(player.center, feet); break;
                    case Phase.Hover:
                        int ticks = Mathf.RoundToInt(config.LampCharge * Fps);
                        if (age >= ticks)
                        {
                            frame = Release;
                            Drop(false);
                            phase = Phase.Recover;
                            origin = position;
                            age = 0;
                        }
                        else frame = Charge + age * (Release - Charge) / ticks;
                        break;
                    case Phase.Recover:
                        int grow = age - (Regrow - Release);
                        frame = grow < 0 ? Release + age :
                            Regrow + grow * (Full - Regrow) / Mathf.RoundToInt(config.LampRegrow * Fps);
                        frame = Math.Min(Full, frame);
                        position = origin + Vector2.up * (lift[frame - Release] * Pixel);
                        if (frame == Full) phase = Phase.Fly;
                        break;
                    case Phase.Dying: FallToFloor(); break;
                    case Phase.Ground:
                        position.y = origin.y + landing[Math.Min(age, 12)] * Pixel;
                        if (age >= 72 && blast < 0 && falling < 0)
                        {
                            gameObject.SetActive(false);
                            return damage;
                        }
                        break;
                }
            }
            if (changed) Sample();
            return damage;
        }

        void Fly(Vector2 player, Vector2 feet)
        {
            frame = frame >= Full ? (frame + 1) % 180 : (frame + 1) % Charge;
            float range = config.FireflyAlert * H;
            // 只在上层平地接敌。下层通道、拾取台与东侧冲刺教学都在巡逻区外。
            bool chase = feet.x >= config.FireflyLane.x && feet.x <= config.FireflyLane.y &&
                player.y > home.y && (position - player).sqrMagnitude <= range * range;
            patrol += Tick * config.FireflyPatrolRate;
            var target = home + H * new Vector2(-Mathf.Sin(patrol) * config.PatrolRange,
                config.PatrolHeight + .07f * Mathf.Sin(2 * patrol));
            if (chase)
            {
                if (Mathf.Abs(player.x - position.x) > .35f * H) face = player.x > position.x ? 1 : -1;
                target = new Vector2(player.x - face * lamps[Release].x * Pixel, home.y + config.CastHeight * H);
            }
            else if (Mathf.Abs(target.x - position.x) > .002f * H) face = target.x > position.x ? 1 : -1;
            position = Vector2.MoveTowards(position, target, config.FireflySpeed * H * Tick);
            if (!chase || position != target || !Floor(Socket(Release), out impact)) return;
            phase = Phase.Hover;
            age = 0;
            frame = Charge;
        }

        Vector2 Socket(int index) => position + new Vector2(face * lamps[index].x, lamps[index].y) * Pixel;

        // 查询本区域物理世界，不让角色、触发器或非地面碰撞抢走落点。
        bool Floor(Vector2 from, out Vector2 point)
        {
            var physics = gameObject.scene.GetPhysicsScene2D();
            int count = physics.Raycast(from, Vector2.down, 12 * H, new ContactFilter2D { useTriggers = false }, hits);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.normal.y < .5f || hit.fraction == 0 ||
                    (hit.rigidbody && hit.rigidbody.bodyType != RigidbodyType2D.Static)) continue;
                point = hit.point;
                return true;
            }
            point = default;
            return false;
        }

        void Drop(bool death)
        {
            lamp = Socket(frame);
            if (!Floor(lamp, out impact)) return;
            lampStart = lamp.y;
            delay = death ? Math.Max(21, Mathf.CeilToInt(config.DeathLampDelay * Fps)) : 0;
            falling = 0;
        }

        bool StepLamp(Bounds player, bool canHurt)
        {
            if (blast >= 0 && ++blast >= burstFrames.Length) blast = -1;
            if (falling < 0) return false;
            float t = ++falling * Tick;
            float ground = impact.y + 53 * Pixel;
            lamp.y = Mathf.Max(ground, lampStart - 6f * H * t * t);
            if (lamp.y > ground || falling < delay) return false;
            falling = -1;
            blast = 0;
            float radius = config.LampRadius * H;
            return canHurt && player.SqrDistance(impact) <= radius * radius;
        }

        void FallToFloor()
        {
            if (age <= 2) return;
            float t = (age - 2) * Tick;
            var next = origin + H * new Vector2(force * 1.35f * t, 1.85f * t - 4.5f * t * t);
            // 从前一帧高度向下扫，跨越地面时将首张接地姿势贴齐。
            if (Floor(new Vector2(next.x, position.y), out var floor) && next.y <= floor.y + landing[0] * Pixel)
            {
                origin = floor;
                next = floor + Vector2.up * (landing[0] * Pixel);
                age = 0;
                phase = Phase.Ground;
            }
            position = next;
        }

        void Sample()
        {
            int clip = Flight, cel = frame, length = 180;
            bool dead = receiver.Health == 0;
            float fade = 0;
            if (phase == Phase.Ground)
            {
                clip = Land;
                length = 13;
                cel = Math.Min(age, 12);
                fade = Mathf.Clamp01((age - 52) / 20f);
            }
            else if (phase == Phase.Dying && age >= 2)
            {
                bool turning = age < 26;
                clip = turning ? Turn : Fall;
                length = turning ? 24 : 8;
                cel = (age - 2) % length;
            }
            int side = clip == Flight ? face : force;
            animator.transform.position = position;
            animator.transform.localScale = new Vector3(side, 1, 1);
            animator.Play(clip, 0, (cel + .25f) / length);
            animator.Update(0);
            tail.enabled = !dead;
            if (dead) tail.sprite = null;
            Apply(body, flash > .00001f ? .95f : 0, fade);
            Apply(tail, flash > .00001f ? .95f : 0);
            aim.position = position;
            aim.localScale = new Vector3(.64f * H, .44f * H, 1);
            int warn = falling >= 0 ? 31 + Math.Min(falling, 13) : phase == Phase.Hover ? frame - Charge : -1;
            float radius = config.LampRadius * H;
            float width = radius / (113 * Pixel);
            Show(warning, warningFrames, warn, impact, new Vector3(width, falling < 0 ? 2.3f : 1, 1));
            float pulse = .82f + .16f * Mathf.Cos(warn * .42f);
            halo.color = new Color(1, 1, 1, falling < 0 ? pulse : .8f - .04f * Mathf.Min(falling, 13));
            Show(halo, warningFrames, warn >= 0 ? 44 : -1, impact, new Vector3(width * 1.22f, 1.22f, 1));
            bool blink = falling >= 0 && falling < delay && lamp.y <= impact.y + 53 * Pixel && falling % 5 < 3;
            Show(bulb, bulbFrames, Math.Min(falling, 13), lamp, Vector3.one, blink ? .62f : 0);
            Vector3 scale = Vector3.one * (radius / (245 * Pixel));
            Show(burst, burstFrames, blast, impact, scale);
            Show(smoke, smokeFrames, blast, impact, scale);
            Show(flame, flameFrames, blast, impact, scale);
            Show(ember, emberFrames, blast, impact, scale);
        }

        void Show(SpriteRenderer layer, Sprite[] frames, int index, Vector3 point, Vector3 scale, float white = 0)
        {
            layer.sprite = index < 0 ? null : frames[index];
            if (!layer.sprite) return;
            layer.transform.localScale = scale;
            Apply(layer, white);
            layer.transform.position = point + Vector3.Scale(offsets[layer.sprite], scale);
        }

        void Apply(SpriteRenderer layer, float white, float fade = 0)
        {
            if (!layer.sprite) return;
            layer.transform.localPosition = offsets[layer.sprite];
            block.SetTexture(MainTex, layer.sprite.texture);
            block.SetFloat(Flash, white);
            block.SetColor(Tint, Color.white);
            block.SetFloat(Fade, fade);
            layer.SetPropertyBlock(block);
        }
    }
}
