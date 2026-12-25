using LittleWitch.Game.Entity.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace LittleWitch.Game.UI.Prompt
{
    // 只展示已选定的提示，不接收输入，也不保留可交互目标。
    public sealed class PromptView : MonoBehaviour
    {
        [SerializeField] CanvasGroup row;
        [SerializeField] RawImage fog, key;
        [SerializeField] Texture2D up, down;
        [SerializeField] Text press, stick, action;
        RectTransform line;
        Vector2 origin;
        int normalSize;
        string lastText;
        bool dirty = true;

        internal bool Ready => row && fog && key && up && down && press && stick && action && action.font;

        void Awake()
        {
            line = (RectTransform)row.transform;
            origin = line.anchoredPosition;
            normalSize = action.fontSize;
        }

        void OnRectTransformDimensionsChange() => dirty = true;

        internal void Present(in InteractionPrompt prompt)
        {
            if (lastText != prompt.Text)
            {
                lastText = prompt.Text;
                action.text = InteractionView.SpaceAction(lastText);
                dirty = true;
            }
            if (stick.text != prompt.Stick)
            {
                stick.text = prompt.Stick;
                dirty = true;
            }
            key.texture = prompt.Key == InteractionKey.Up ? up : down;
            if (dirty) Layout();
            row.alpha = prompt.Alpha;
            line.anchoredPosition = origin + Vector2.down * prompt.Offset;
        }

        void Layout()
        {
            // CanvasScaler 的局部单位即设计像素。沿用原来的留白、长文缩放和整行居中。
            float pressWidth = press.preferredWidth;
            float stickWidth = string.IsNullOrEmpty(stick.text) ? 0 : stick.preferredWidth;
            stick.enabled = stickWidth > 0;
            action.fontSize = normalSize;
            float limit = ((RectTransform)transform).rect.width - pressWidth - stickWidth - 300;
            float width = action.preferredWidth;
            if (width > limit && width > 0)
            {
                action.fontSize = Mathf.Max(1, Mathf.FloorToInt(normalSize * limit / width));
                width = action.preferredWidth;
            }
            var layout = new InteractionLayout(0, 1, 0, pressWidth, stickWidth, width);
            Place(fog.rectTransform, layout.Fog);
            Place(press.rectTransform, layout.Press);
            Place(stick.rectTransform, layout.Stick);
            Place(key.rectTransform, layout.Key);
            Place(action.rectTransform, layout.Action);
            dirty = false;
        }

        static void Place(RectTransform item, Rect rect)
        {
            item.anchoredPosition = new Vector2(rect.center.x, item.anchoredPosition.y);
            item.sizeDelta = rect.size;
        }
    }
}
