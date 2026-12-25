using System;
using System.Collections.Generic;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using UnityEngine;
using Pose = LittleWitch.Game.Entity.Enemy.EnemySnailCycle.Pose;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.Entity.Enemy
{
    internal sealed class EnemySnail : MonoBehaviour
    {
        // 图集裁掉透明边距。center 为每张图中心相对于原帧锚点的像素偏移，向上为正。
        [Serializable] internal struct Origin { public Sprite sprite; public Vector2 center; }
        [SerializeField] internal Animator animator;
        [SerializeField] internal Transform shellRig, softTarget, shellTarget, platform;
        [SerializeField] internal SpriteRenderer body, shadow, soil, shellShadow, shell, fragments, leaves,
            projection, spark, dust, dustShadow;
        [SerializeField] internal Origin[] origins;
        [SerializeField] internal Sprite[] settle, empty, emptyShadow, crack, crackShadow,
            broken, chips, leaf, chipShadow, airShadow, sparks, trail, trailShadow;
        [SerializeField] internal Vector3[] takeoff;
        [SerializeField] internal float[] tunnel;

        const float Ppu = 154;
        const float Size = .65f;
        const float Unit = Size / Ppu;
        const float Emerge = 270, DigIn = 706;
        static readonly int[] Clips = Array.ConvertAll(Enum.GetNames(typeof(Pose)), n => Animator.StringToHash("Base Layer." + n));
        static readonly int[] Length = { 26,104,74,67,16,15,7,4,3,9,34,6,4,3,8 };
        static readonly int MainTex = Shader.PropertyToID("_MainTex"), Flash = Shader.PropertyToID("_Flash"),
            Tint = Shader.PropertyToID("_FlashColor"), Fade = Shader.PropertyToID("_Dissolve");
        readonly Dictionary<Sprite, Vector3> offsets = new();
        readonly EnemySnailCycle cycle = new();
        readonly RaycastHit2D[] floorHits = new RaycastHit2D[12];
        MaterialPropertyBlock block;
        ConfigEnemy.Values config;
        ConfigCombat.Values staff;
        Action onDeath;
        BoxCollider2D top;
        Vector3 home, sparkPoint;
        Vector2 launch;
        int direction, face, trailFrame, flightTicks;
        float clock, bodyFlash, shellFlash, effect, position, angle, speed, impulse, floorY, landing;
        bool aimed;
        internal Part Body { get; private set; }
        internal Part Shell { get; private set; }
        internal EnemySnailCycle Cycle => cycle;
        internal Part PartAt(Transform t) => t == softTarget ? Body : t == shellTarget ? Shell : null;

        internal sealed class Part : IMeleeTarget
        {
            readonly EnemySnail owner;
            readonly bool isShell;
            internal readonly Transform Aim;
            internal bool Visible => owner && owner.isActiveAndEnabled &&
                (isShell ? owner.cycle.ShellOpen : owner.cycle.Exposed && owner.body.sprite);
            internal Bounds Box => new(Aim.position, Aim.lossyScale);

            internal Part(EnemySnail owner, Transform aim, bool shell)
            {
                this.owner = owner;
                Aim = aim;
                isShell = shell;
            }

            public bool TryGetHurtbox(out int id, out Bounds area)
            {
                id = 0;
                area = default;
                if (!Visible || !owner.cycle.Available(isShell, Time.timeAsDouble)) return false;
                id = Aim.GetInstanceID();
                area = Box;
                return true;
            }

            public MeleeResult Receive(in MeleeAttack attack) =>
                Strike(attack.Heavy ? owner.staff.SecondDamage : owner.staff.FirstDamage,
                    attack.Facing, false, attack.SwingId, Box.ClosestPoint(attack.Area.center));

            internal MeleeResult Strike(int damage, int facing, bool punch, uint swing = 0, Vector3? point = null) =>
                Visible && (facing == 1 || facing == -1)
                    ? owner.Hit(isShell, damage, facing, punch, swing, point ?? Aim.position) : default;
        }

        internal void Bind(ConfigEnemy.Values settings, ConfigCombat.Values combat, Action defeated)
        {
            config = settings;
            staff = combat;
            onDeath = defeated;
            home = transform.position;
            Body = new Part(this, softTarget, false);
            Shell = new Part(this, shellTarget, true);
            block ??= new MaterialPropertyBlock();
            if (offsets.Count == 0)
                foreach (var origin in origins) offsets.Add(origin.sprite, origin.center / Ppu);
            if (!top)
            {
                var effector = platform.gameObject.AddComponent<PlatformEffector2D>();
                effector.useOneWay = effector.useOneWayGrouping = true;
                effector.surfaceArc = 120;
                top = platform.gameObject.AddComponent<BoxCollider2D>();
                top.usedByEffector = true;
                top.size = new Vector2(122, 10) * Unit;
                top.offset = new Vector2(0, 168) * Unit;
            }
            Restart();
        }

        internal void Restart()
        {
            gameObject.SetActive(true);
            cycle.Reset(config);
            direction = face = 1;
            aimed = false;
            clock = position = floorY = bodyFlash = shellFlash = effect = 0;
            trailFrame = -1;
            top.enabled = false;
            animator.speed = 0;
            Sample();
        }

        internal bool Slam(Vector2 point, float radius)
        {
            bool Damage(Part part) => part.Visible && part.Box.SqrDistance(point) <= radius * radius &&
                part.Strike(staff.SecondDamage, point.x < part.Aim.position.x ? 1 : -1, false).Hit;
            return Damage(Body) | Damage(Shell);
        }

        MeleeResult Hit(bool shellHit, int damage, int facing, bool punch, uint swing, Vector3 point)
        {
            bool air = cycle.Airborne && !shellHit;
            bool wasFlying = cycle.Flying;
            int f = cycle.Frame;
            Vector3 start = default;
            if (air) start = wasFlying ? AirPoint() : takeoff[f - 64];
            // 首次命中沿用原轨迹的帧数。二次命中时还原距接地姿势的高度。
            float height = start.y + (wasFlying ? (1 - Size) * 103.67f : 0);
            bool lethal = damage >= cycle.Health;
            float contact = lethal ? 68.57f : 103.67f;
            int ticks = air ? EnemySnailCycle.FallFrames(height, start.z, lethal, wasFlying) : 0;
            int actual = cycle.Hit(shellHit, damage, Time.timeAsDouble, swing, punch, ticks);
            if (actual == 0) return default;
            if (shellHit) shellFlash = config.Flash;
            else bodyFlash = config.Flash;
            if (air)
            {
                if (!wasFlying)
                {
                    Vector2 anchor = FlightAnchor(f);
                    start.x = Mathf.Lerp(anchor.x, start.x, Size);
                    start.y = Mathf.Lerp(anchor.y, start.y, Size);
                }
                flightTicks = ticks;
                launch = start;
                angle = start.z;
                impulse = facing * direction * (cycle.Dead ? 29 : 39);
                speed = (contact * Size - start.y) / ticks + ticks;
                landing = launch.x + impulse + (cycle.Dead ? 0 : 52.81f * Size);
                if (!wasFlying) trailFrame = f;
            }
            else if (cycle.Dead)
            {
                position = softTarget.position.x - home.x;
            }
            if (cycle.Dead) onDeath();
            if (cycle.Dead || cycle.Broken) top.enabled = false;
            effect = .16f;
            sparkPoint = point;
            Sample();
            return new MeleeResult(actual);
        }

        Vector3 AirPoint()
        {
            float t = cycle.AirAge;
            float r = 1 - Mathf.Min(1, t / Mathf.Min(7, flightTicks));
            return new Vector3(launch.x + impulse * (1 - r*r*r), launch.y + t * (speed - t),
                angle * Mathf.SmoothStep(1, 0, t / 6));
        }


        // Away 的位移已烘在裁切偏移中。围绕逐帧锚点缩小，嘴部轨迹和出土位置保持原值。
        static Vector2 FlightAnchor(int f)
        {
            if (f < 67) return Vector2.Lerp(new Vector2(Emerge, 0), Mouth[0], (f - 59) / 8f);
            if (f <= 83) return Mouth[f - 67];
            return Vector2.Lerp(Mouth[16], new Vector2(DigIn, 0), (f - 83) / 4f);
        }

        static void Anchor(SpriteRenderer sr, Vector2 pixels)
        {
            if (sr.sprite) sr.transform.localPosition += (Vector3)(pixels * ((1 - Size) / (Ppu * Size)));
        }

        void AwayMotion(int f)
        {
            // 离壳、回壳两端仍以家点为轴，避免土堆在合成帧交界处跳动。
            float ground = f < 46 ? Emerge * Mathf.SmoothStep(0, 1, (f - 26) / 20f)
                : f < 79 ? Emerge : f < 96 ? DigIn : (DigIn + 4) * tunnel[f - 96];
            Vector2 pivot = f >= 59 && f <= 86 ? FlightAnchor(f) : new Vector2(ground, 0);
            Anchor(body, pivot);
            Anchor(shadow, new Vector2(pivot.x, 0));
            Anchor(soil, new Vector2(ground, 0));
        }

        void Sample()
        {
            Pose pose = cycle.Action;
            int f = cycle.Frame, id = (int)pose;
            int local = pose == Pose.Away ? f - 26 : pose == Pose.Home ? f - 130 : f;
            float x = 0, y = 0, rotation = 0;
            int shade = -1;
            if (cycle.Flying)
            {
                var p = AirPoint();
                x = direction * p.x / Ppu;
                y = p.y / Ppu;
                rotation = p.z * direction;
                shade = Mathf.RoundToInt(Mathf.Clamp01((p.y - 69 * Size) / 181) * 8);
            }
            else if (pose == Pose.Dig || pose == Pose.LandDead) x = direction * landing / Ppu;
            else if (pose == Pose.Tunnel) x = direction * Mathf.Lerp(128 * Size, landing + 4 * Size, tunnel[f]) / Ppu;
            else if (pose is Pose.Escape or Pose.Death) { x = position; y = floorY; }
            var rig = animator.transform;
            rig.position = home + new Vector3(x, y);
            rig.localScale = new Vector3(face * Size, Size, 1);
            rig.localRotation = Quaternion.Euler(0, 0, rotation);
            shellRig.localScale = new Vector3(direction * Size, Size, 1);
            animator.Play(Clips[id], 0, (Mathf.Min(Length[id]-1, local) + .25f) / Length[id]);
            animator.Update(0);
            Apply(body, bodyFlash, cycle.BodyFade);
            Apply(shadow, 0, cycle.BodyFade);
            Apply(soil, 0, cycle.BodyFade);
            if (pose == Pose.Away) AwayMotion(f);
            Show(projection, shade < 0 ? null : airShadow[shade]);
            projection.transform.position += Vector3.right * x;
            int trailIndex = trailFrame - 74;
            bool dirt = trailIndex >= 0 && trailIndex < trail.Length;
            Show(dust, dirt ? trail[trailIndex] : null);
            Show(dustShadow, dirt ? trailShadow[trailIndex] : null);
            Anchor(dust, Vector2.right * Emerge);
            Anchor(dustShadow, Vector2.right * Emerge);
            Show(spark, effect > 0 ? sparks[Mathf.Clamp((int)((.16f-effect)*25),0,3)] : null);
            if (effect > 0)
            {
                spark.transform.localScale = new Vector3(Size, Size, 1);
                spark.transform.position = sparkPoint + spark.transform.localPosition * Size;
            }
            ShellPose();
            if (cycle.Exposed && body.sprite) LocateBody();
            shellTarget.position = home + Vector3.up * (87 * Unit);
            shellTarget.localScale = new Vector3(208 * Unit, 174 * Unit, 1);
        }

        void Show(SpriteRenderer sr, Sprite sprite, float flash = 0, float fade = 0)
        {
            sr.sprite = sprite;
            Apply(sr, flash, fade);
        }

        void Apply(SpriteRenderer sr, float flash, float fade)
        {
            sr.transform.localPosition = sr.sprite ? offsets[sr.sprite] : Vector3.zero;
            if (!sr.sprite) { sr.SetPropertyBlock(null); return; }
            block.SetTexture(MainTex, sr.sprite.texture);
            block.SetFloat(Flash, flash > 0 ? .95f : 0);
            block.SetColor(Tint, Color.white);
            block.SetFloat(Fade, fade);
            sr.SetPropertyBlock(block);
        }

        void ShellPose()
        {
            int age = cycle.ShellAge;
            Sprite s = null, ground = null;
            if (cycle.Broken) { s = broken[age]; ground = chipShadow[age]; }
            else if (cycle.Detached || cycle.Dead)
            {
                int frame = cycle.Frame;
                bool settling = cycle.Action == Pose.Away && frame < 46;
                int i = Mathf.Min(6, age);
                s = age >= 0 ? crack[i] : settling ? settle[frame - 26] : empty[0];
                ground = age >= 0 ? crackShadow[i] : emptyShadow[0];
            }
            float fade = cycle.Broken ? 0 : cycle.ShellFade;
            Show(shell, s, shellFlash, fade);
            Show(shellShadow, ground, 0, fade);
            Show(fragments, cycle.Broken ? chips[age] : null);
            Show(leaves, cycle.Broken ? leaf[age] : null);
        }

        void LocateBody()
        {
            int f = cycle.Frame;
            if (cycle.Action is Pose.Start or Pose.Home)
            {
                // 合成画面只接收壳口露出的软体。收回的尾尖和再次探头分别缩小。
                (float x, float y, float w, float h) = f switch
                {
                    <= 11 or >= 195 => (124, 98, 87, 173),
                    <= 18 => (144, 48, 99, 81),
                    <= 25 => (110 - (f - 19) * 7, 24, 79, 46),
                    <= 152 => (68, 39, 65, 61),
                    <= 154 => (73, 52, 31, 32),
                    <= 175 => (66, 27, 52, 42),
                    <= 182 => (99, 39, 80, 64),
                    _ => (137, 71, 101, 101)
                };
                softTarget.position = home + new Vector3(x * direction, y) * Unit;
                softTarget.localScale = new Vector3(w * Unit, h * Unit, 1);
                return;
            }
            var box = body.bounds;
            softTarget.position = box.center;
            softTarget.localScale = new Vector3(box.size.x * .86f, box.size.y * .82f, 1);
        }

        // 每帧嘴部中心相对家点的偏移，来自 Away 067–083，翻转时只镜像横轴。
        static readonly Vector2[] Mouth =
        {
            new(459,233),new(476,243),new(496,251),new(513,260),new(533,261),
            new(552,262),new(559,254),new(578,249),new(591,216),new(603,205),
            new(605,200),new(616,186),new(624,172),new(631,144),new(637,127),
            new(643,108),new(649,91)
        };

        internal Bounds BiteBox => cycle.Biting
            ? new Bounds(home + Vector3.Scale(Mouth[cycle.Frame-67], new Vector3(direction,1)) / Ppu,
                new Vector3(52 * Unit, 56 * Unit, 1)) : default;

        void Escape()
        {
            float step = config.EscapeSpeed * H / EnemySnailCycle.Fps;
            Vector2 ahead = (Vector2)home + new Vector2(position + face * (step + .67f * H * Size), floorY + .23f * H);
            int n = gameObject.scene.GetPhysicsScene2D().Raycast(ahead, Vector2.down, .49f * H,
                new ContactFilter2D { useTriggers = false }, floorHits);
            for (int i = 0; i < n; i++)
            {
                var hit = floorHits[i];
                if (hit.rigidbody || hit.distance <= 0 || hit.normal.y < .75f) continue;
                position += step * face;
                floorY = hit.point.y - home.y;
                return;
            }
            face = -face;
        }

        internal bool Advance(float dt, Bounds player, bool canHurt)
        {
            if (!aimed && cycle.Action == Pose.Start)
            {
                face = direction = player.center.x < home.x ? -1 : 1;
                aimed = true;
                Sample();
            }
            bool hit = canHurt && cycle.Biting && cycle.Bite(BiteBox.Intersects(player));
            clock += dt * EnemySnailCycle.Fps;
            while (clock >= .99999f && !cycle.Finished)
            {
                clock -= 1;
                if (trailFrame >= 0 && ++trailFrame >= 80) trailFrame = -1;
                bodyFlash -= .04f;
                shellFlash -= .04f;
                effect -= .04f;
                var before = cycle.Action;
                cycle.Step();
                if (cycle.Action == Pose.Start && cycle.Frame == 0)
                    face = direction = player.center.x < home.x ? -1 : 1;
                if (cycle.Action == Pose.Escape)
                {
                    if (before != Pose.Escape) face = player.center.x < home.x ? 1 : -1;
                    Escape();
                }
                Sample();
                if (canHurt && cycle.Biting && cycle.Bite(BiteBox.Intersects(player))) hit = true;
            }
            bool keep = top.enabled && !cycle.Broken && !cycle.Dead &&
                Mathf.Abs(player.min.y - top.bounds.max.y) < .06f * H &&
                player.max.x > top.bounds.min.x && player.min.x < top.bounds.max.x;
            bool support = config.ShellPlatform && (cycle.ShellOpen || keep);
            if (support != top.enabled) top.enabled = support;
            if (cycle.Finished) gameObject.SetActive(false);
            return hit;
        }
    }
}
