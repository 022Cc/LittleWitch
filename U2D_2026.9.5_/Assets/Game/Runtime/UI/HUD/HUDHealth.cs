using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LittleWitch.Game.UI.HUD
{
    // 常驻层只接收数值，不持有玩家、场景或存档。帽子是独立图层，不随心复制。
    public sealed class HUDHealth : MonoBehaviour
    {
        [SerializeField] RectTransform row;
        [SerializeField] List<Image> hearts;
        [SerializeField] Sprite full, empty;
        [SerializeField, Min(0)] float gap = 3;
        int previous = -1, capacity;
        Rect safe;
        Vector2Int screen;
        Vector2 origin;

        internal bool Ready => row && full && empty && hearts != null && hearts.Count > 0 && hearts[0];

        void Awake() => origin = row.anchoredPosition;

        internal void Present(int health, int maximum)
        {
            var area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (maximum != capacity || safe != area || size != screen)
            {
                capacity = maximum;
                safe = area;
                screen = size;
                Layout();
            }
            else if (previous == health) return;

            previous = health;
            for (int i = 0; i < capacity; i++)
                hearts[i].sprite = i < health ? full : empty;
        }

        void Layout()
        {
            // 和 CanvasScaler 的 1280 × 720 Expand 及主线提示使用相同的设计坐标。
            float scale = Mathf.Min(screen.x / 1280f, screen.y / 720f);
            if (scale <= 0) return;
            row.anchoredPosition = origin + new Vector2(safe.xMin, safe.yMax - screen.y) / scale;
            var pitch = hearts[0].rectTransform.sizeDelta + Vector2.one * gap;
            // 居中的房间名和双队友共 604 个设计单位，左右各留 12。
            float available = Mathf.Min(safe.xMax / scale, screen.x / scale * .5f - 314) - row.anchoredPosition.x;
            int columns = Mathf.Max(1, Mathf.FloorToInt((available + gap) / pitch.x));
            if (capacity > columns)
            {
                // 扩容时均分各行，极大上限按约 4:1 的宽高比缩放整组。
                int limit = Mathf.Max(columns, Mathf.CeilToInt(Mathf.Sqrt(capacity * 4f)));
                int rows = Mathf.CeilToInt((float)capacity / limit);
                columns = Mathf.CeilToInt((float)capacity / rows);
            }
            row.localScale = Vector3.one * Mathf.Clamp01(available / (columns * pitch.x - gap));

            while (hearts.Count < capacity)
            {
                var next = Instantiate(hearts[0], row);
                next.name = "Heart " + (hearts.Count + 1);
                hearts.Add(next);
            }
            for (int i = 0; i < hearts.Count; i++)
            {
                hearts[i].gameObject.SetActive(i < capacity);
                if (i < capacity)
                    hearts[i].rectTransform.anchoredPosition = new Vector2(i % columns * pitch.x, -(i / columns) * pitch.y);
            }
        }
    }
}
