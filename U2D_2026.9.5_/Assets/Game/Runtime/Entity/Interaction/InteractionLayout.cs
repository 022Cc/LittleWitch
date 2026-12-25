using UnityEngine;

namespace LittleWitch.Game.Entity.Interaction
{
    // 使用实际字号测量文字。相机缩放和底部 HUD 的参考画布不参与计算。
    internal readonly struct InteractionLayout
    {
        internal readonly Rect Fog, Press, Stick, Key, Action;
        internal static float Scale(int width, int height) => Mathf.Min(width / 1672f, height / 941f);

        internal InteractionLayout(float width, float scale, float offset, float press, float stick, float action)
        {
            float y = (99 + offset) * scale;
            float device = stick > 0 ? stick + 8 * scale : 0;
            float total = press + device + (14 + 44 + 15) * scale + action;
            float x = (width - total) * .5f;
            float fog = Mathf.Max(384 * scale, total + 206 * scale);
            Fog = new Rect((width - fog) * .5f, y - 80 * scale, fog, 160 * scale);
            Press = new Rect(x, y - 28 * scale, press, 56 * scale);
            Stick = new Rect(Press.xMax + 14 * scale, Press.y, stick, Press.height);
            Key = new Rect(Stick.x + device, y - 22 * scale, 44 * scale, 44 * scale);
            Action = new Rect(Key.xMax + 15 * scale, Press.y, action, Press.height);
        }
    }
}
