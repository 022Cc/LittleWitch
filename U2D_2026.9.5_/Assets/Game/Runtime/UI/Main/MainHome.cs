using LittleWitch.Game.Core;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using UnityEngine.UI;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    public sealed class MainHome : MonoBehaviour
    {
        [SerializeField] RawImage forest, stroke, outgoing, butterfly;
        [SerializeField] MainWitchRest witch;
        [SerializeField] CanvasGroup options;
        [SerializeField] Text[] captions;
        [SerializeField] Text hint;
        [SerializeField] Image curtain;
        [SerializeField] Color normal = new Color32(38, 68, 72, 255);
        [SerializeField] Color ink = new Color32(27, 38, 40, 255);

        const float Fps = 30;
        const int EnterFrames = 10, LoopFrames = 120, ExitFrames = 9;
        int selected = -1;
        bool hasSave, interrupted;
        Vector2 start, destination;
        double changedAt, openedAt;
        PromptDevice lastDevice;
        string lastError;

        void OnDisable() => selected = -1;

        internal bool Present(CoreGameFlow flow, int choice, PromptDevice device, bool settings, float fade)
        {
            // 画布按短边适配，桥、角色和接触阴影作为整体按长边铺满。
            float ratio = Mathf.Max(1, Screen.width) * 9f / (Mathf.Max(1, Screen.height) * 16f);
            forest.rectTransform.localScale = Vector3.one * Mathf.Max(ratio, 1 / ratio);
            bool starting = flow.Current == Page.Starting;
            float departure = witch.Present(starting);
            if (starting) fade = departure;
            curtain.enabled = fade > 0;
            if (fade > 0) curtain.color = new Color(0, 0, 0, fade);

            if (flow.Current != Page.Menu || settings)
            {
                options.alpha = starting ? Mathf.MoveTowards(options.alpha, 0, Time.deltaTime / .18f) : 0;
                if (starting && options.alpha > 0 && selected >= 0) Animate(Time.timeAsDouble);
                else selected = -1;
                return starting && departure >= 1;
            }
            options.alpha = 1;

            // MainMenu 进入主页时已恢复正常时速。
            double now = Time.timeAsDouble;
            bool layout = selected < 0 || hasSave != flow.HasSave;
            string error = flow.Error ?? flow.SaveWarning;
            if (layout || lastDevice != device || lastError != error)
            {
                hint.text = MainView.MenuHint(flow, device);
                lastDevice = device;
                lastError = error;
            }
            if (layout)
            {
                hasSave = flow.HasSave;
                openedAt = now;
                captions[0].gameObject.SetActive(hasSave);
                int first = hasSave ? 0 : 1;
                for (int i = first; i < captions.Length; i++)
                {
                    Rect row = MainView.MenuRow(i - first, hasSave);
                    var rect = captions[i].rectTransform;
                    rect.sizeDelta = row.size;
                    rect.anchoredPosition = new Vector2(row.center.x, 360 - row.center.y);
                    captions[i].color = normal;
                }
                hint.rectTransform.anchoredPosition = new Vector2(0, hasSave ? -255 : -220);
            }

            int next = choice + (hasSave ? 0 : 1);
            if (layout || selected != next) Select(next, now, layout);
            Animate(now);
            return false;
        }

        void Select(int next, double now, bool layout)
        {
            outgoing.enabled = !layout;
            if (!layout)
            {
                captions[selected].color = normal;
                outgoing.rectTransform.anchoredPosition = stroke.rectTransform.anchoredPosition;
                outgoing.uvRect = stroke.uvRect;
                // 尚未铺满的笔触从当前画面淡出，切忌闪到完整的 Exit 首帧。
                interrupted = (now - changedAt) * Fps < EnterFrames;
            }
            selected = next;
            changedAt = now;
            captions[next].color = ink;
            Vector2 center = captions[next].rectTransform.anchoredPosition;
            stroke.rectTransform.anchoredPosition = center + new Vector2(8, -1);
            destination = center + new Vector2(-111, 9);
            start = layout ? destination : butterfly.rectTransform.anchoredPosition;
        }

        void Animate(double now)
        {
            float elapsed = (float)((now - changedAt) * Fps);
            int frame = (int)elapsed;
            if (outgoing.enabled)
            {
                outgoing.enabled = frame < (interrupted ? 4 : ExitFrames);
                if (interrupted)
                    outgoing.color = new Color(1, 1, 1, Mathf.Clamp01(1 - elapsed / 4));
                else if (outgoing.enabled)
                {
                    outgoing.color = Color.white;
                    outgoing.uvRect = Cell(EnterFrames + LoopFrames + frame, 7, 20);
                }
            }

            // 笔刷图集按 Enter、Loop、Exit 排列，光蝶振翅独立计时，换行不重播。
            int brush = frame < EnterFrames ? frame : EnterFrames + (frame - EnterFrames) % LoopFrames;
            stroke.uvRect = Cell(brush, 7, 20);
            butterfly.uvRect = Cell((int)((now - openedAt) * Fps) % 240, 16, 15);

            float t = Mathf.SmoothStep(0, 1, elapsed / EnterFrames);
            Vector2 p = Vector2.Lerp(start, destination, t);
            // 连续改向时从当前点起飞，并限制向左的累计偏移。
            float arc = Mathf.Min(20, Mathf.Abs(start.y - destination.y) * .3f);
            p.x -= Mathf.Max(0, arc + start.x - destination.x) * 4 * t * (1 - t);
            butterfly.rectTransform.anchoredPosition = p;
        }

        static Rect Cell(int frame, int columns, int rows) =>
            new Rect((frame % columns) / (float)columns, 1 - (frame / columns + 1f) / rows, 1f / columns, 1f / rows);
    }
}
