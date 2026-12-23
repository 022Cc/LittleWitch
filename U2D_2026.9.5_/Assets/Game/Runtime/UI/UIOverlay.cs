using UnityEngine;

namespace LittleWitch.Game.UI
{
    internal sealed class UIOverlay
    {
        GUIStyle style;
        Font face;
        public GUIStyle Style => style;
        public static readonly Color Accent = new Color32(112, 242, 203, 255);
        public static readonly Color Gold = new Color32(255, 207, 113, 255);
        public static readonly Color Ink = new Color32(11, 24, 37, 235);

        public void Prepare()
        {
            if (style == null)
            {
                face = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 22);
                style = new GUIStyle(GUI.skin.label) { font = face, padding = new RectOffset(), wordWrap = false };
            }
        }

        public static void Panel(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        public void TextAt(Rect r, string s, Color c, int sz, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            style.fontSize = sz; style.normal.textColor = c; style.alignment = anchor;
            GUI.Label(r, s, style);
        }

        public void Dispose() { if (face) Object.Destroy(face); }
    }
}
