using System.Text;
using UnityEngine;

namespace LittleWitch.Game.Entity.Interaction
{
    internal static class InteractionView
    {
        internal static bool OnScreen(Vector3 screen, Rect pixels) =>
            screen.z > 0 && pixels.Contains(new Vector2(screen.x, screen.y));

        internal static bool Visible(Camera camera, in InteractionOption option)
        {
            if (option.Source == null || !camera || !camera.isActiveAndEnabled) return false;
            if (option.Source is Object source && !source) return false;
            if (option.Source is Behaviour target && !target.isActiveAndEnabled) return false;
            return OnScreen(camera.WorldToScreenPoint(option.Anchor), camera.pixelRect);
        }

        // 文楷的六分之一全角空格在 33 px 下约为 5 px。只给相邻汉字加字距。
        internal static string SpaceAction(string text)
        {
            var result = new StringBuilder(text.Length * 2);
            bool previous = false;
            foreach (char c in text)
            {
                bool han = c >= '\u3400' && c <= '\u9fff';
                if (han && previous) result.Append('\u2006');
                result.Append(c);
                previous = han;
            }
            return result.ToString();
        }
    }
}
