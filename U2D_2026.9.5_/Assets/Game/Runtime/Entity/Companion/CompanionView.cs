using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Entity.Companion
{
    // 场景拥有切片与渲染器，不订阅帧更新。角色离场仅隐藏，离开场景释放缓存。
    internal sealed class CompanionView : MonoBehaviour
    {
        const float H = PlayerController.H;
        readonly Sprite[] bird = new Sprite[80], heavy = new Sprite[168], effects = new Sprite[8];
        readonly Sprite[] gauntlet = new Sprite[168];
        ConfigCompanion art;
        // 两层都从同一个局部 x 裁到墙面。只在贴墙时为该姿势缓存一个裁切版本。
        readonly Sprite[] clippedBody = new Sprite[168], clippedGlove = new Sprite[168];

        Sprite WallSlice(Sprite original, Sprite[] cache, int frame, int width, float pivotY)
        {
            if (width == 320) return original;
            if (cache[frame] && cache[frame].rect.width == width) return cache[frame];
            if (cache[frame]) Destroy(cache[frame]);
            var rect = original.rect;
            rect.width = width;
            return cache[frame] = Sprite.Create(original.texture, rect, new Vector2(140f / width, pivotY),
                96, 0, SpriteMeshType.FullRect);
        }

        internal static CompanionView Create(Scene world, ConfigCompanion art)
        {
            var view = new GameObject("Companions").AddComponent<CompanionView>();
            SceneManager.MoveGameObjectToScene(view.gameObject, world);
            view.art = art;
            if (!view.art || !view.art.Heavy || !view.art.Swallow || !view.art.Feedback || !view.art.Gauntlet)
                Debug.LogError("队友图集缺失，请检查 Companions 配置。");
            return view;
        }

        internal SpriteRenderer Layer(string title, int order)
        {
            var sr = new GameObject(title).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sortingOrder = order;
            sr.enabled = false;
            return sr;
        }

        static Sprite Slice(Sprite[] frames, int index, Texture2D sheet, int w, int h, Vector2 pivot)
        {
            if (frames[index]) return frames[index];
            int cols = sheet.width / w;
            var rect = new Rect(index % cols * w, sheet.height - (index / cols + 1) * h, w, h);
            return frames[index] = Sprite.Create(sheet, rect, pivot, 96, 0, SpriteMeshType.FullRect);
        }

        // 面具朝左时只翻转角色的局部上下轴，避免整只魔燕倒立。
        internal void Bird(SpriteRenderer sr, int index, Vector2 origin, int octant)
        {
            if (!art || !art.Swallow) return;
            var pivot = index >= 48 && index < 64 ? new Vector2(.57f, .485f) : new Vector2(.625f, .465f);
            var sprite = Slice(bird, index, art.Swallow, 224, 188, pivot);
            sr.flipY = octant >= 3 && octant <= 5;
            Place(sr, sprite, origin, 1.04f, 1.04f * 188 / 224, octant * 45, Color.white);
        }

        internal void Fist(SpriteRenderer sr, SpriteRenderer front, int frame, Vector2 feet, int facing, float clearance)
        {
            if (!art || !art.Heavy) return;
            // 原画腰线 x=380，导出窗口 x=100..740，足点 y=420。可见高度约 192 像素。
            var sprite = Slice(heavy, frame, art.Heavy, 320, 240, new Vector2(140f/320, 25f/240));
            int width = Mathf.Clamp(140 + Mathf.CeilToInt(clearance * 96 / H), 141, 320);
            sprite = WallSlice(sprite, clippedBody, frame, width, 25f / 240);
            sr.flipX = facing < 0;
            Place(sr, sprite, feet, width/96f, 240f/96, 0, Color.white);
            if (!art.Gauntlet) return;
            // 与魂体共用姿势和镜像。拳甲在原 320×240 格的第 40–183 行，中心距足点 103 像素。
            var glove = Slice(gauntlet, frame, art.Gauntlet, 320, 144, new Vector2(140f/320, .5f));
            glove = WallSlice(glove, clippedGlove, frame, width, .5f);
            front.flipX = sr.flipX;
            Place(front, glove, feet + Vector2.up * (103f/96 * H), width/96f, 144f/96, 0, Color.white);
        }

        internal void Effect(SpriteRenderer sr, int index, Vector2 at, float w, float h, float angle, Color tint)
        {
            if (!art || !art.Feedback) return;
            Place(sr, Slice(effects, index, art.Feedback, 128, 128, new Vector2(.5f,.5f)), at, w, h, angle, tint);
        }

        static void Place(SpriteRenderer sr, Sprite sprite, Vector2 at, float w, float h, float angle, Color tint)
        {
            sr.sprite = sprite;
            sr.color = tint;
            var t = sr.transform;
            t.SetPositionAndRotation(at, Quaternion.Euler(0, 0, angle));
            var scale = t.parent.lossyScale;
            t.localScale = new Vector3(w * H * 96 / (sprite.rect.width * scale.x), h * H * 96 / (sprite.rect.height * scale.y), 1);
            sr.enabled = true;
        }

        void OnDestroy()
        {
            foreach (var s in clippedBody) if (s) Destroy(s);
            foreach (var s in clippedGlove) if (s) Destroy(s);
            foreach (var s in bird) if (s) Destroy(s);
            foreach (var s in heavy) if (s) Destroy(s);
            foreach (var s in gauntlet) if (s) Destroy(s);
            foreach (var s in effects) if (s) Destroy(s);
        }
    }
}
