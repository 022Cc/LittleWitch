using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerVisual : MonoBehaviour
    {
        [SerializeField] private AnimationClip idle, run, jump, dash, wallGrip, wallJump;
        [SerializeField] private AnimationClip melee, slam, cast, summon, guard, hit;
        [SerializeField] private AnimationClip restEnter, restLoop, restRise;
        [SerializeField] private SpriteRenderer effects;
        [SerializeField] private Material flashMaterial;

        private Animator animator;
        private SpriteRenderer comboBody;
        private PlayerRunAttack runAttack;
        private AnimationClip current;
        private int state;
        private const double FlashSeconds = .08;
        private const float PulseSeconds = .22f;
        private const float PulsePeak = .25f;
        private static readonly int Flash = Shader.PropertyToID("_Flash");
        private double hitAt, protectedUntil;
        private bool feedback;
        private Material originalMaterial, bodyFlash;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.speed = 0f;
            comboBody = transform.Find("Body").GetComponent<SpriteRenderer>();
            // 每个主角只创建一份。本体和跑攻分层共用强度，精灵纹理由各自的渲染器绑定。
            if (flashMaterial) bodyFlash = new Material(flashMaterial);
        }

        private void OnDestroy()
        {
            runAttack?.Release();
            if (bodyFlash) Destroy(bodyFlash);
        }

        private void OnDisable() => ClearHitFeedback();

        private float started;
        private float offset;
        private float speed;
        private int launchDirection;
        private bool wasAirborne;

        private float Elapsed => (Time.time - started) * speed + offset;

        private void Play(AnimationClip clip, float start = 0f, float rate = 1f)
        {
            current = clip;
            state = Animator.StringToHash("Base Layer." + clip.name);
            started = Time.time;
            offset = start;
            speed = rate;
        }

        public void ResetPose()
        {
            ClearHitFeedback();
            runAttack?.Hide();
            effects.sprite = null;
            wasAirborne = false;
            Play(idle);
        }

        internal void ShowRest(PlayerRest rest, int direction)
        {
            runAttack?.Hide();
            wasAirborne = false;
            transform.localScale = new Vector3(direction, 1f, 1f);
            effects.sortingOrder = 1;
            var clip = rest.Pose switch
            {
                PlayerRest.Phase.Enter => restEnter,
                PlayerRest.Phase.Loop => restLoop,
                _ => restRise
            };
            if (current != clip) Play(clip);
            Sample(rest.Seconds);
        }

        internal void ShowAttack(PlayerCombo combo, PlayerComboAnimation art, int direction, bool grounded, Vector2 velocity)
        {
            bool landed = wasAirborne && grounded;
            wasAirborne = !grounded;
            bool moving = Mathf.Abs(velocity.x) > .1f;
            float phase;
            if (!grounded)
                phase = AirTime(velocity.y);
            else if (moving)
                phase = RunTime(combo.GroundSpeed);
            else if (Landing(landed))
            {
                // Hold the last grounded jump cel through the remainder of this swing.
                phase = Mathf.Min(Elapsed, .96f);
            }
            else
            {
                int frame = combo.Frame;
                ShowCombo(art.body[frame], combo.Returning ? null : art.arc[frame], direction);
                return;
            }

            // Keep the locomotion clock when a swing begins or ends mid-jump.
            transform.localScale = new Vector3(direction, 1f, 1f);
            Sample(phase);
            runAttack ??= new PlayerRunAttack(comboBody, effects, art);
            runAttack.Show(combo, art, current == jump);
        }

        public void ShowCombo(Sprite body, Sprite arc, int direction)
        {
            runAttack?.Hide();
            transform.localScale = new Vector3(direction, 1f, 1f);
            comboBody.sprite = body;
            effects.sortingOrder = 1;
            effects.sprite = arc;
            current = null;
        }

        // The first melee frame is the long pause between swings in the source GIF.
        public void Swing() => Play(melee, 0.25f, 1.35f);
        public void Cast(bool returning) => Play(returning ? summon : cast, 0.11f, 2.4f);
        internal void Hit(double until)
        {
            Play(hit);
            ClearHitFeedback();
            if (!isActiveAndEnabled || !bodyFlash) return;
            hitAt = Time.timeAsDouble;
            protectedUntil = until;
            originalMaterial = comboBody.sharedMaterial;
            feedback = true;
            bodyFlash.SetFloat(Flash, flashMaterial.GetFloat(Flash));
            SetBodyMaterial(bodyFlash);
        }

        private void SetBodyMaterial(Material material)
        {
            comboBody.sharedMaterial = material;
            runAttack?.SyncMaterial();
        }

        internal void UpdateHitFeedback(bool bossProtected)
        {
            if (!feedback) return;
            double now = Time.timeAsDouble;
            double elapsed = now - hitAt - FlashSeconds;
            if (elapsed < -0.000001) return;
            if (!bossProtected && now >= protectedUntil)
            {
                ClearHitFeedback();
                return;
            }
            float phase = (float)elapsed * (2 * Mathf.PI / PulseSeconds);
            bodyFlash.SetFloat(Flash, PulsePeak * .5f * (1f - Mathf.Cos(phase)));
        }

        internal void ClearHitFeedback()
        {
            if (!feedback) return;
            feedback = false;
            if (comboBody) SetBodyMaterial(originalMaterial);
        }

        public void Dodge() => Play(dash);
        public void Slam() => Play(slam, 0.38f, 3f);
        public void Impact(float recovery) => Play(slam, 0.72f, (1.18f - 0.72f) / recovery);

        public void Kick(int direction)
        {
            launchDirection = direction;
            Play(wallJump);
        }

        public void Animate(PlayerController player, bool grounded, Vector2 velocity, int wallNormal, bool resumeRun = false)
        {
            runAttack?.Hide();
            bool airborne = !grounded && !player.OnWall;
            bool landed = wasAirborne && grounded;
            wasAirborne = airborne;
            // 起身完成到下个物理步之间速度仍为零，持续按方向时直接显示跑步首帧。
            float time = resumeRun && grounded ? RunTime(1f) : SelectPose(player, grounded, velocity, landed);

            // Both wall poses were drawn against the right wall, even during the kick.
            int direction = player.Facing;
            if (current == wallGrip)
                direction = -wallNormal;
            else if (current == wallJump)
                direction = -launchDirection;
            else if (current == jump && Mathf.Abs(velocity.x) > 0.1f)
                direction = velocity.x > 0f ? 1 : -1;

            transform.localScale = new Vector3(direction, 1f, 1f);
            effects.sortingOrder = current == slam && time >= 0.72f ? -1 : 1;
            Sample(time);
        }

        private void Sample(float time)
        {
            animator.Play(state, 0, time / current.length);
            animator.Update(0f);
        }

        private float RunTime(float rate)
        {
            float phase = current == run ? Mathf.Repeat(Elapsed, run.length) : 0f;
            if (current != run || speed != rate)
                Play(run, phase, rate);
            return phase;
        }

        private float AirTime(float vertical)
        {
            if (current != jump || offset >= .75f) Play(jump, .26f);
            return vertical < -2f ? .66f : Mathf.Min(Elapsed, .30f);
        }

        private bool Landing(bool landed)
        {
            if (landed && current == jump) Play(jump, .75f);
            return current == jump && offset >= .75f;
        }

        private float SelectPose(PlayerController player, bool grounded, Vector2 velocity, bool landed)
        {
            if (player.Slamming)
            {
                if (current != slam)
                    Slam();
                return Mathf.Min(Elapsed, 0.69f);
            }
            if (player.Dodging)
                return Mathf.Min(Elapsed, 0.18f);
            if (player.Guarding)
            {
                if (current != guard || offset > 0f)
                    Play(guard);
                // Body and flame have different frame counts, but share the same hold interval.
                return Elapsed < 0.27f ? Elapsed : 0.27f + Mathf.Repeat(Elapsed - 0.27f, 1f);
            }
            if (current == guard && offset == 0f)
            {
                if (Elapsed < 0.15f)
                    Play(idle);
                else
                    Play(guard, 1.27f);
            }

            if (current == melee || current == hit || current == cast || current == summon ||
                current == guard || current == dash || current == wallJump)
            {
                if (Elapsed < current.length)
                    return Elapsed;
            }
            if (current == slam && grounded && Elapsed < 1.18f)
                return Elapsed;

            if (player.OnWall)
            {
                if (current != wallGrip)
                    Play(wallGrip);
                return Mathf.Min(Elapsed, wallGrip.length);
            }
            if (!grounded) return AirTime(velocity.y);
            if (Mathf.Abs(velocity.x) <= .1f && Landing(landed) && Elapsed < .97f) return Elapsed;

            if (Mathf.Abs(velocity.x) > .1f) return RunTime(1f);
            if (current != idle) Play(idle);
            return Mathf.Repeat(Elapsed, idle.length);
        }
    }
}
