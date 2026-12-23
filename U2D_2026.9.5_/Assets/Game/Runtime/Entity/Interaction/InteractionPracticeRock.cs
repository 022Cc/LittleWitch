using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Companion;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld.Flag;

namespace LittleWitch.Game.Entity.Interaction
{
    // F14 左侧练习物，禁用后连同实体碰撞一起移除。正式场景不写入任何对象。
    internal sealed class InteractionPracticeRock
    {
        const float H = PlayerController.H;
        readonly ModelWorld world;
        readonly CompanionView view;
        readonly SpriteRenderer[] chips = new SpriteRenderer[7];
        readonly SpriteRenderer wall;
        readonly BoxCollider2D solid;
        Vector2 center;
        float brokenAt = -1;
        bool allowed;

        internal InteractionPracticeRock(CompanionView view, ModelWorld world)
        {
            this.view = view;
            this.world = world;
            wall = view.Layer("F14PracticeRock", 3);
            wall.gameObject.SetActive(false);
            solid = wall.gameObject.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(128f/96, 128f/96);
            for (int i = 0; i < chips.Length; i++) chips[i] = view.Layer("RockChip", 14);
        }

        internal void Refresh(RoomTracker rooms, bool enabled)
        {
            allowed = Application.isEditor && enabled;
            center = rooms.Point(105.65f, 14.875f);
            if (allowed) view.Effect(wall, 6, center, .7f, 2.25f, 0, Color.white);
            wall.gameObject.SetActive(false);
            ClearEffects();
        }

        internal void ClearEffects()
        {
            brokenAt = -1;
            foreach (var sr in chips) sr.enabled = false;
        }

        internal bool Matches(Collider2D hit, Vector2 origin, int facing, float height)
        {
            if (!hit || hit != solid) return false;
            var bounds = solid.bounds;
            return CompanionRules.HitsSide((bounds.center.x - origin.x) * facing, bounds.extents.x,
                bounds.min.y - origin.y, bounds.max.y - origin.y, height);
        }

        internal void Break(float now)
        {
            world.Set(F14PracticeRock);
            wall.gameObject.SetActive(false);
            brokenAt = now;
        }

        internal void Tick(float now, Vector2 player)
        {
            if (allowed && !wall.gameObject.activeSelf && !world.Has(F14PracticeRock) &&
                (Mathf.Abs(player.x - center.x) > .75f * H || Mathf.Abs(player.y - center.y) > 1.7f * H))
                wall.gameObject.SetActive(true);
            if (brokenAt < 0) return;
            float t = (now - brokenAt) / .44f;
            if (t >= 1) { ClearEffects(); return; }
            for (int i = 0; i < chips.Length; i++)
            {
                float size = (.14f + i % 3 * .05f) * (1 - t);
                var offset = new Vector2((i % 2 == 0 ? 1 : -1) * (.4f + i * .1f) * t,
                    (i - 3) * .29f + t * (1.3f - 2.35f * t));
                view.Effect(chips[i], 7, center + offset * H, size, size, i * 65 + t * 260, Color.white);
            }
        }
    }
}
