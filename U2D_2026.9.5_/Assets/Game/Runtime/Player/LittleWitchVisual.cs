using UnityEngine;

namespace SpellPractice
{
    [RequireComponent(typeof(Animator))]
    public sealed class LittleWitchVisual : MonoBehaviour
    {
        [SerializeField] private AnimationClip idle, run, jump, dash, wallGrip, wallJump;
        [SerializeField] private AnimationClip melee, slam, cast, summon, guard, hit;
        [SerializeField] private SpriteRenderer effects;

        private Animator animator;
        private SpriteRenderer comboBody;
        private AnimationClip current;
        private int state;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.speed = 0f;
        }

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
            wasAirborne = false;
            Play(idle);
        }

        internal void ShowAttack(LittleWitch.Game.Player.StaffCombo combo, WitchCombo art, int direction)
        {
            int frame = combo.Frame;
            ShowCombo(art.body[frame], combo.Returning ? null : art.arc[frame], direction);
        }

        public void ShowCombo(Sprite body, Sprite arc, int direction)
        {
            if (!comboBody) comboBody = transform.Find("Body").GetComponent<SpriteRenderer>();
            transform.localScale = new Vector3(direction, 1f, 1f);
            comboBody.sprite = body;
            effects.sortingOrder = 1;
            effects.sprite = arc;
            current = null;
        }

        // The first melee frame is the long pause between swings in the source GIF.
        public void Swing() => Play(melee, 0.25f, 1.35f);
        public void Cast(bool returning) => Play(returning ? summon : cast, 0.11f, 2.4f);
        public void Hit() => Play(hit);
        public void Dodge() => Play(dash);
        public void Slam() => Play(slam, 0.38f, 3f);
        public void Impact(float recovery) => Play(slam, 0.72f, (1.18f - 0.72f) / recovery);

        public void Kick(int direction)
        {
            launchDirection = direction;
            Play(wallJump);
        }

        public void Animate(SpellPracticePlayer player, bool grounded, Vector2 velocity, int wallNormal)
        {
            bool airborne = !grounded && !player.OnWall;
            bool landed = wasAirborne && grounded;
            wasAirborne = airborne;
            float time = SelectPose(player, grounded, velocity, landed);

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
            animator.Play(state, 0, time / current.length);
            animator.Update(0f);
        }

        private float SelectPose(SpellPracticePlayer player, bool grounded, Vector2 velocity, bool landed)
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
            if (!grounded)
            {
                // Air time comes from the physics arc. Hold the airborne keys until contact.
                if (current != jump || offset >= 0.75f)
                    Play(jump, 0.26f);
                return velocity.y < -2f ? 0.66f : Mathf.Min(Elapsed, 0.30f);
            }
            if (landed && current == jump)
                Play(jump, 0.75f);
            if (current == jump && offset >= 0.75f && Elapsed < 0.97f && Mathf.Abs(velocity.x) < 0.1f)
                return Elapsed;

            AnimationClip locomotion = Mathf.Abs(velocity.x) > 0.1f ? run : idle;
            if (current != locomotion)
                Play(locomotion);
            return Mathf.Repeat(Elapsed, locomotion.length);
        }
    }
}
