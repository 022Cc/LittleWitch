using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.World
{
    // 先计算本次物理步的平台速度，再由主角按当前支撑面合成一次。
    [DefaultExecutionOrder(-80), DisallowMultipleComponent]
    public sealed class DandelionSeed : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] BoxCollider2D platform;
        [SerializeField] Rigidbody2D motion;
        [Header("单独放置时使用，母株生成时由路线覆盖")]
        [SerializeField, Min(0), Tooltip("向上托升的高度，单位 H")] float lift = 1.15f;
        [SerializeField, Min(.2f), Tooltip("托升用时，秒")] float liftTime = .72f;
        static readonly int Open = Animator.StringToHash("Base Layer.Open"),
            Float = Animator.StringToHash("Base Layer.Float"),
            Press = Animator.StringToHash("Base Layer.Press"),
            Rebound = Animator.StringToHash("Base Layer.Rebound");

        DandelionPlant.Route path;
        float age, phase, contactTime, away = 10, height, initial;
        bool requested, occupied;
        int lastClip, lastFrame = -1;
        internal Vector2 Velocity { get; private set; }
        internal Vector2 Previous { get; private set; }
        internal bool Supporting => occupied;

        void Awake()
        {
            platform.enabled = false;
            animator.speed = 0;
            // 单独拖入场景时，放置点就是悬停点。
            path.start = path.hover = (Vector2)transform.localPosition / H;
            path.lift = lift;
            path.liftTime = liftTime;
            path.duration = .72f;
        }

        internal void Launch(DandelionPlant.Route route, int index)
        {
            path = route;
            phase = index * 2.3f;
            motion.position = World(path.start);
            Sample(Open, 0, 18);
        }

        Vector2 World(Vector2 point) => transform.parent ? (Vector2)transform.parent.TransformPoint(point * H) : point * H;

        internal void Stand() => requested = true;

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            age += dt;
            if (occupied != requested)
            {
                occupied = requested;
                initial = height;
                if (occupied) contactTime = 0;
                else away = 0;
            }
            requested = false;

            float progress = Mathf.Clamp01(age / Mathf.Max(.72f, path.duration));
            float drift = Mathf.SmoothStep(0, 1, progress);
            Vector2 point = Vector2.Lerp(path.start, path.hover, drift);
            point.y += .13f * Mathf.Sin(progress * Mathf.PI);
            point += drift * new Vector2(.027f * Mathf.Sin(1.73f * age + phase),
                .026f * Mathf.Sin(3.05f * age + phase));

            if (occupied)
            {
                contactTime += dt;
                height = Mathf.SmoothStep(initial, path.lift, (contactTime - .05f) / Mathf.Max(.2f, path.liftTime));
                int f = Mathf.FloorToInt((contactTime - dt) * 25 + .0001f);
                int cel = f < 9 ? f : 9 + Mathf.RoundToInt(1.5f - 1.5f * Mathf.Cos((f - 9) * Mathf.PI / 6));
                Sample(Press, cel, 13);
                point.y -= .052f * Mathf.Min(contactTime / .06f, 1) * (.72f + .28f * Mathf.Cos((contactTime-.06f) * 20));
            }
            else
            {
                away += dt;
                height = Mathf.SmoothStep(initial, 0, (away - .18f) / .64f);
                int f = Mathf.FloorToInt(age * 25 + .0001f);
                if (away < .84f)
                {
                    Sample(Rebound, Mathf.Min(20, (int)(away * 25)), 21);
                    point.y += .052f * Mathf.Sin(away * 13) * Mathf.Clamp01(1 - away / .56f);
                }
                else if (f < 18) Sample(Open, f, 18);
                else Sample(Float, (f - 18) % 42, 42);
            }
            point.y += height;
            Vector2 target = World(point);
            Previous = Velocity;
            Velocity = (target - motion.position) / dt;
            motion.MovePosition(target);
            // 伞未展开、横穿路途时不拦截跳跃。
            platform.enabled = progress >= 1;
        }

        void Sample(int clip, int frame, int length)
        {
            if (lastClip == clip && lastFrame == frame) return;
            lastClip = clip;
            lastFrame = frame;
            animator.Play(clip, 0, (frame + .25f) / length);
            animator.Update(0);
            // 压缩帧的绒伞中心在素材基准下方，抵消图内形变后再叠加一次物理下沉。
            float inset = clip == Press ? (frame < 4 ? .069f : .036f) : clip == Rebound && frame < 2 ? .043f : -.015f;
            animator.transform.localPosition = Vector3.up * (inset * H);
        }
    }
}
