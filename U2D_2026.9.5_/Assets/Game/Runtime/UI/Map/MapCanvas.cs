using LittleWitch.Game.UI;
using UnityEngine;
using static LittleWitch.Game.UI.UIOverlay;

namespace LittleWitch.Game.UI.Map
{
    internal sealed class MapCanvas
    {
        readonly UIOverlay overlay;
        readonly MapController state;

        public MapCanvas(MapController state, UIOverlay overlay)
        {
            this.state = state;
            this.overlay = overlay;
        }

        public static readonly Color MapBase = new Color32(9, 18, 31, 255);
        public static readonly Color MapPaper = new Color32(15, 30, 46, 255);
        public static readonly Color MapRule = new Color32(43, 64, 83, 255);
        public static readonly Color MapMuted = new Color32(161, 184, 202, 255);
        public static readonly Color MapWhite = new Color32(231, 242, 250, 255);
        public static readonly Color Pin = new Color32(255, 215, 110, 255);
        public static readonly Color Ledge = new Color32(206, 249, 245, 255);
        public static readonly Color Car = new Color32(80, 208, 255, 255);
        public static readonly Color BarrierColor = new Color32(255, 161, 110, 255);
        public static readonly Color SaveColor = new Color32(125, 215, 255, 255);
        public static readonly Color ChartInk = new Color32(11, 24, 37, 255);

        public void MapText(float x, float y, float width, string text, Color color, int size = 16,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            overlay.Style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            overlay.TextAt(new Rect(x, y - 15, width, 30), text, color, size, anchor);
            overlay.Style.fontStyle = FontStyle.Normal;
        }

        public static void Rounded(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }

        public static void Dot(Vector2 p, float r, Color color) =>
            Rounded(new Rect(p.x - r, p.y - r, r * 2, r * 2), color, r);

        public static void Location(Vector2 pos, float size)
        {
            float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4);
            Dot(pos, size * (1.5f + wave * .5f), new Color(1, .78f, .32f, .23f));
            Dot(pos, size + 1, MapBase);
            Dot(pos, size, Pin);
            Dot(pos, size * .72f, MapBase);
            Dot(pos, size * .42f, Color.white);
        }

        public void Inside(Rect r, Color color)
        {
            float x = Mathf.Max(r.xMin, state.Chart.xMin), y = Mathf.Max(r.yMin, state.Chart.yMin);
            float right = Mathf.Min(r.xMax, state.Chart.xMax), bottom = Mathf.Min(r.yMax, state.Chart.yMax);
            if (right > x && bottom > y) Panel(Rect.MinMaxRect(x,y,right,bottom), color);
        }

        public void DrawMapPin(Vector2 pin)
        {
            if (state.Chart.Contains(pin)) Location(pin, 7.5f);
            else
            {
                Rounded(new Rect(state.Chart.center.x - 112, state.Chart.yMax - 38,224,30), MapBase, 6);
                MapText(state.Chart.center.x - 110, state.Chart.yMax - 23,220, state.Pad ? "按 A 回到当前位置" : "按空格回到当前位置",
                    Pin, 15, TextAnchor.MiddleCenter);
            }
        }
    }
}
