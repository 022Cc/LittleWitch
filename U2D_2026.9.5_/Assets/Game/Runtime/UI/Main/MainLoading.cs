using UnityEngine;
using UnityEngine.UI;

namespace LittleWitch.Game.UI.Main
{
    // 只在主页进入地图时出现。角色按未缩放时间表演，进度只决定能画到哪里。
    public sealed class MainLoading : MonoBehaviour
    {
        [SerializeField] RawImage forest;
        [SerializeField] Vector2[] tips;

        // WalkLoop 第 7 格双脚分开，2 格后笔尖落在 (649,886) 花瓣上。
        // 步幅抵消支撑脚在图集内的反向位移，原地收脚和再出发另有缓入缓出。
        const float Step = 10.5f;
        const int OpeningSteps = 26; // 7 → 0，再走两个完整周期，接 11..16 收脚
        static readonly Vector2 Start = new(580, 680);
        static readonly Vector2[] Stops =
        {
            new(873, 672), new(998, 657), new(1243, 665), new(1368, 668)
        };
        const float FirstFlower = 649;
        const float FrontTravel = 1152; // 进度 25% 时可覆盖收脚落笔的 (926,885) 整朵花
        float PaintLimit => FirstFlower + progress * FrontTravel;
        const float Width = 1672, Height = 941;
        static readonly int Tile = Shader.PropertyToID("_Tile");
        static readonly int Brush = Shader.PropertyToID("_Brush");
        static readonly int Range = Shader.PropertyToID("_Range");
        Material paint;
        Vector2 origin;
        int frame, stride, stop;
        float time, clock, progress, left, right, finishLeft, finishRight;
        bool walking, touched, finishing;

        void Awake()
        {
            paint = new Material(forest.material);
            forest.material = paint;
        }

        void OnEnable()
        {
            frame = 7;
            origin = Start;
            stop = stride = 0;
            progress = clock = time = 0;
            walking = true;
            touched = finishing = false;
            left = right = FirstFlower;
        }

        void OnDestroy()
        {
            if (paint) Destroy(paint);
        }

        void Next(bool ready)
        {
            if (!walking)
            {
                // 停稳后完成长扫，再用小幅短扫等待。进度跳变也只在收腕时起步。
                if (frame != 40 && frame != 58) frame++;
                else if (!ready && stop + 1 < Stops.Length && PaintLimit >= Stops[stop + 1].x + 60)
                {
                    stop++;
                    stride = 0;
                    walking = true;
                    frame = 60;
                }
                else frame = 41;
                return;
            }

            stride++;
            Vector2 from = stop == 0 ? Start : Stops[stop - 1];
            Vector2 to = Stops[stop];
            int brake = stop == 0 ? OpeningSteps + 1 : to.x - from.x > 200 ? 24 : 13;
            float trip = (stop == 0 ? OpeningSteps : brake - 3) * Step + 20;
            float distance;
            if (stride < brake)
            {
                if (stop == 0)
                {
                    frame = (7 + stride) % 11;
                    distance = stride * Step;
                }
                else
                {
                    frame = stride < 4 ? 60 + stride : (stride - 1) % 11;
                    distance = stride < 3 ? stride * 3.5f : (stride - 2) * Step;
                }
            }
            else
            {
                int n = stride - brake;
                frame = 11 + n;
                distance = trip - (n == 0 ? 10 : n == 1 ? 4 : n == 2 ? 1 : 0);
                if (frame == 17) walking = false;
            }
            origin = Vector2.Lerp(from, to, distance / trip);
        }

        void Paint(Vector2 tip, bool entering, float age, float dt)
        {
            if (entering)
            {
                // 仅在游戏真正入场时扩散余色，留出全彩停留和原有淡入时间。
                if (!finishing)
                {
                    finishLeft = left;
                    finishRight = right;
                    finishing = touched = true;
                }
                float t = Mathf.SmoothStep(0, 1, age / .12f);
                left = Mathf.Lerp(finishLeft, -24, t);
                right = Mathf.Lerp(finishRight, Width + 24, t);
            }
            else if (touched)
            {
                // 花心图按整朵量化。压腕时允许笔尖触到近侧花瓣，抬腕时不抢亮下一朵。
                float reach = frame switch
                {
                    9 => 13,
                    4 or 14 => 10,
                    1 or 7 => 9,
                    _ => 0
                };
                right = Mathf.Max(right, Mathf.Min(tip.x + reach, PaintLimit));
                float trail = FirstFlower - progress * (Width + 48 - FrontTravel);
                left = Mathf.MoveTowards(left, trail, 1200 * dt);
            }
        }

        internal void Present(float loaded, bool ready, bool entering, float age)
        {
            // 以未缩放时间走格，长帧不补跑。画面与笔尖一起换格，脚下不另做插值。
            float dt = age == 0 && !entering ? 0 : Mathf.Min(Time.unscaledDeltaTime, .08f);
            progress = Mathf.Max(progress, Mathf.Clamp01(loaded));
            time += dt;
            clock += dt;
            float hold = frame >= 41 && frame <= 58 ? .06f : .04f;
            if (clock >= hold)
            {
                clock = Mathf.Min(clock - hold, hold * .5f);
                Next(ready);
                if (frame == 9) touched = true;
            }

            Vector2 tip = origin + tips[frame];
            Paint(tip, entering, age, dt);

            // 画布等比、下沿对齐。仅向上续接夜空或在超宽屏两侧延展树林。
            Vector2 size = forest.rectTransform.rect.size;
            float scale = Mathf.Min(size.x / Width, size.y / Height);
            if (scale <= 0) return;
            Vector2 extent = size / scale;
            forest.uvRect = new Rect((1 - extent.x / Width) * .5f, 0, extent.x / Width, extent.y / Height);

            float flash = frame < 11
                ? Mathf.Clamp01(1 - Mathf.Min(Mathf.Abs(frame - 4), Mathf.Abs(frame - 9)) * .5f)
                : Mathf.Max(0, Mathf.Max(1 - Mathf.Abs(frame - 14) * .4f,
                    Mathf.Max(1 - Mathf.Abs(frame - 27) * .25f, .65f - Mathf.Abs(frame - 52) * .24f)));
            if (touched && (frame == 1 || frame == 7)) flash = .38f;
            paint.SetVector(Tile, new Vector4(frame % 8, frame / 8, origin.x, origin.y));
            paint.SetVector(Brush, new Vector4(tip.x, tip.y, flash, touched ? 1 : 0));
            paint.SetVector(Range, new Vector4(left, right, Mathf.SmoothStep(.4f, 1, time / .09f),
                entering ? 1 - Mathf.SmoothStep(0, 1, (age - .145f) / .105f) : 1));
        }
    }
}
