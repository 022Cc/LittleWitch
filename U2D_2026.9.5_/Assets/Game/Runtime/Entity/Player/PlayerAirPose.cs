using UnityEngine;
using Motion = LittleWitch.Game.Entity.Player.PlayerRunAttack.Motion;

namespace LittleWitch.Game.Entity.Player
{
    // Artwork coordinates are measured down from the top of each 152 x 144
    // Jump cel. Only the sleeves and the two resting hands are replaced.
    internal readonly struct PlayerAirPose
    {
        public readonly Sprite Body;
        public readonly Vector2Int Anchor;
        readonly Vector2Int near, far;

        // Horizontal difference between the face and the shoulder frame,
        // measured against run_07. Keep the body and the anchor untouched.
        readonly int inset;
        public PlayerRunPose Swing(int frame, Motion motion) =>
            PlayerRunPose.FromHands(frame, motion, near - Anchor, far - Anchor, inset, true, Anchor.y);

        public PlayerAirPose(Sprite cel)
        {
            var mask = new PlayerRunAttack.Mask(cel);
            // Shoulder offset, resting palms, and three opaque paint samples
            // (outline, coat and shadow) from this exact cel.
            Vector2Int ink, cloth, shade;
            int top, bottom;
            switch (cel.name)
            {
                case "jump_04":
                    Anchor = new(-2, -6); inset = 3; near = new(37, 91); far = new(80, 84);
                    ink = new(65, 82); cloth = new(37, 81); shade = new(52, 83);
                    top = 76; bottom = 95;
                    Back(40, 31, 95, 55, 39, 54);
                    Front(76, 89, 68, 72, 69, 74);
                    break;
                case "jump_08":
                    Anchor = new(-1, -9); inset = 4; near = new(39, 88); far = new(81, 82);
                    ink = new(59, 92); cloth = new(40, 98); shade = new(47, 82);
                    top = 74; bottom = 92;
                    Back(40, 32, 83, 54, 42, 54);
                    Front(75, 87, 69, 72, 73, 86);
                    break;
                case "jump_12":
                    Anchor = new(-3, -8); inset = 2; near = new(38, 91); far = new(80, 85);
                    ink = new(59, 86); cloth = new(67, 84); shade = new(49, 83);
                    top = 74; bottom = 95;
                    Back(41, 31, 87, 54, 34, 52);
                    Front(76, 90, 68, 72, 69, 77);
                    break;
                case "jump_13":
                    Anchor = new(-2, -6); inset = 1; near = new(39, 93); far = new(81, 87);
                    ink = new(60, 88); cloth = new(67, 87); shade = new(50, 81);
                    top = 76; bottom = 97;
                    Back(42, 33, 90, 55, 37, 53);
                    Front(78, 92, 69, 73, 69, 76);
                    break;
                case "jump_14":
                    Anchor = new(-2, -3); inset = 0; near = new(41, 96); far = new(81, 92);
                    ink = new(59, 90); cloth = new(52, 84); shade = new(75, 106);
                    top = 80; bottom = 100;
                    Back(36, 34, 80, 40, 27, 51);
                    Front(81, 97, 67, 73, 68, 76);
                    break;
                case "jump_15":
                    Anchor = new(-1, 2); inset = 0; near = new(45, 100); far = new(80, 98);
                    ink = new(71, 85); cloth = new(70, 82); shade = new(39, 81);
                    top = 85; bottom = 104;
                    Back(39, 37, 85, 43, 32, 53);
                    Front(86, 103, 68, 74, 71, 76);
                    break;
                case "jump_16":
                    Anchor = new(0, 4); inset = 2; near = new(49, 103); far = new(78, 103);
                    ink = new(73, 87); cloth = new(43, 84); shade = new(57, 89);
                    top = 90; bottom = 108;
                    Back(44, 40, 90, 46, 37, 57);
                    Front(90, 107, 74, 78, 75, 83);
                    break;
                default:
                    throw new System.ArgumentException("Missing airborne cel: " + cel.name);
            }
            // The neck, cape, skirt hem and feet all retain the original pivot.
            mask.Band(0, top, 0, 152, 0, 152);
            mask.Band(bottom, 144, 0, 152, 0, 152);
            Body = mask.Build();

            static int Lerp(int a, int b, int y, int start, int end) =>
                Mathf.RoundToInt(Mathf.Lerp(a, b, (y - start) / (float)(end - start)));

            void Paint(int a, int b, int y, Vector2Int color)
            {
                if (a < b) mask.Span(a, b, y, color);
            }

            // Continue the diagonal rear fold through the area hidden by the
            // near wrist. Below the outer edge the flared hem remains exposed.
            void Back(int left, int edge, int flare, int seam, int endSeam, int right)
            {
                for (int y = top; y < bottom; y++)
                {
                    int x = Lerp(left, edge, y, top, Mathf.Max(top + 1, flare - 1));
                    int fold = Lerp(seam, endSeam, y, top, bottom);
                    if (y >= flare && flare > top)
                        x = Mathf.Max(edge - 3, x - (y - flare));
                    bool outline = y < flare;
                    int cut = outline ? Mathf.Min(y < top + 3 ? left - 4 : 29, x - 1) : x;
                    // Let the original silver piping cross above the sleeve.
                    int stop = top < 80 && y < top + 3 ? Mathf.Min(right, left + 4 + 4 * (y - top)) : right;
                    mask.Band(y, y + 1, 0, cut, 0, cut);
                    if (stop < right) mask.Band(y, y + 1, stop, right, stop, right);
                    if (outline) Paint(x, x + 1, y, ink);
                    Paint(x + (outline ? 1 : 0), Mathf.Min(fold, stop), y, cloth);
                    Paint(Mathf.Max(x, fold), Mathf.Min(fold + 1, stop), y, ink);
                    Paint(Mathf.Max(x, fold + 1), Mathf.Min(stop, fold + 4), y, shade);
                    Paint(Mathf.Max(x, fold + 4), stop, y, cloth);
                }
                mask.Band(top, bottom, right, 64, right, 64);
            }

            // Far sleeve lies across the front edge of the coat. Follow its
            // widening line down to the first uncovered row below the fist.
            void Front(int start, int end, int left, int outer, int endLeft, int endOuter)
            {
                if (start > top) mask.Band(top, start, 64, 152, 64, 152);
                for (int y = start; y < end; y++)
                {
                    int x = Lerp(left, endLeft, y, start, end);
                    int rim = Lerp(outer, endOuter, y, start, end);
                    mask.Band(y, y + 1, 64, x, 64, x);
                    Paint(x, x + 1, y, shade);
                    Paint(x + 1, rim - 1, y, cloth);
                    Paint(rim - 1, rim, y, ink);
                }
                if (end < bottom) mask.Band(end, bottom, 64, 152, 64, 152);
            }
        }
    }
}
