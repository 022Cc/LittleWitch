using System.Collections.Generic;
using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using UnityEngine;
using static LittleWitch.Game.Data.Config.ConfigCompanion;
using static LittleWitch.Game.Entity.Companion.CompanionRules;

namespace LittleWitch.Game.Entity.Companion
{
    internal sealed class CompanionHeavy
    {
        const float H = PlayerController.H;
        readonly Values settings;
        readonly PlayerController player;
        Transform[] enemies = System.Array.Empty<Transform>();
        EnemyGroup mobs;
        internal bool Busy => busy;
        readonly HUDController hud;
        readonly CompanionSpace space;
        readonly InteractionPracticeRock rock;
        readonly CompanionView view;
        readonly SpriteRenderer spirit, gauntlet, ring, pulse, shock;
        readonly HashSet<Transform> struck = new();
        Vector2 feet, anchor;
        int facing;
        float started, previous, contact, reach, ready, frontLimit;
        bool busy, released, charged, perfect, struckRock;
        internal bool Charging => busy && !released;
        internal float Remaining => Mathf.Max(0, ready - Time.time);
        internal void ClearCooldown() => ready = 0;

        internal CompanionHeavy(PlayerController player, HUDController hud,
            CompanionSpace space, InteractionPracticeRock rock, CompanionView view, in Values settings)
        {
            this.player = player;
            this.settings = settings;
            this.hud = hud;
            this.space = space;
            this.rock = rock;
            this.view = view;
            spirit = view.Layer("Heavy", -2);
            gauntlet = view.Layer("HeavyGauntlet", 4);
            ring = view.Layer("ChargeRing", 15);
            pulse = view.Layer("ChargePulse", 16);
            shock = view.Layer("HeavyImpact", 17);
        }

        internal void Bind(Transform[] enemies, EnemyGroup mobs)
        {
            this.enemies = enemies;
            this.mobs = mobs;
            if (!busy) struck.Clear();
        }

        internal void Begin()
        {
            if (busy || Remaining > 0) return;
            facing = player.Facing;
            feet = player.Position - Vector2.up * PlayerController.FootOffset;
            Vector2 shoulder = feet + Vector2.up * H;
            var up = shoulder - player.Position;
            if (space.Clear(player.Position, Vector2.up, up.y, .18f * H) < up.y ||
                space.Clear(shoulder, Vector2.up, .75f * H, .18f * H) < .75f * H)
            {
                hud.Tell("上方空间不足，无法召唤重拳", .8f);
                return;
            }
            float back = space.Clear(shoulder, Vector2.left * facing, .35f * H, .22f * H);
            anchor = feet + Vector2.left * (facing * back);
            started = Time.time;
            previous = 0;
            reach = settings.Reach * H;
            busy = true;
            released = charged = perfect = struckRock = false;
            struck.Clear();
        }

        internal void Cancel()
        {
            spirit.enabled = gauntlet.enabled = ring.enabled = pulse.enabled = shock.enabled = busy = false;
            struck.Clear();
        }

        internal void Tick(bool held, bool free)
        {
            if (!busy) return;
            float now = Time.time, elapsed = now - started;
            if ((!released || previous < contact + Active) &&
                !InRange((player.Position - (anchor + Vector2.up * H)).sqrMagnitude, H, settings))
            {
                Cancel();
                hud.Tell("离队友太远，重拳已取消", .8f);
                return;
            }
            if (!released && !held)
            {
                released = true;
                charged = elapsed >= settings.ChargeDelay;
                perfect = Perfect(elapsed, settings);
                contact = StrikeAt(elapsed, settings);
                if (!free) ready = now + settings.HeavyCooldown;
            }
            float distance = space.Punch(feet, facing, settings.Reach * H, settings.StrikeHeight * H, out var obstacle);
            frontLimit = obstacle ? distance + (feet.x - anchor.x) * facing : 16 * H;
            if (!released)
            {
                Pose(HoldFrame(elapsed, settings), 0);
                if (elapsed >= settings.ChargeDelay) Rings(elapsed, distance);
                previous = elapsed;
                return;
            }
            ring.enabled = pulse.enabled = false;
            if (SamplesStrike(previous, elapsed, contact))
            {
                reach = Mathf.Min(reach, distance);
                bool first = !struckRock && struck.Count == 0;
                Strike(obstacle, now, free);
                if (first && (struckRock || struck.Count > 0)) CoreEntry.Audio?.Play(AudioCue.Punch);
            }
            previous = elapsed;
            float after = elapsed - contact;
            if (after >= Active + Recovery) { Cancel(); return; }
            int pose = Mathf.Max(0, 15 + Mathf.FloorToInt(after * 60 + .0001f));
            if (pose > 40) { spirit.enabled = gauntlet.enabled = shock.enabled = false; return; }
            if (after < 0) reach = distance;
            float step = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(11, 15, pose)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(24, 35, pose)));
            float push = (feet.x - anchor.x) * facing + reach - 1.53f * H;
            Pose(HeavyFrame(pose, charged), Mathf.Max(0, push) * step);
            shock.enabled = false;
            if (perfect && after >= 0 && after < Active)
            {
                float t = after / Active;
                var center = feet + new Vector2(facing * reach, 1.27f * H);
                view.Effect(shock, 4, center, .35f + t * .48f, .8f + t, 0, new Color(1, .9f, .53f, 1 - t));
            }
        }

        void Pose(int frame, float advance) =>
            view.Fist(spirit, gauntlet, frame, anchor + Vector2.right * (facing * advance), facing, frontLimit - advance);

        void Rings(float elapsed, float distance)
        {
            var at = feet + new Vector2(facing * Mathf.Max(0, distance - .28f * H), 1.27f * H);
            var tint = Perfect(elapsed, settings) ? new Color(1, .85f, .36f) : new Color(.42f, .91f, 1);
            float size = .43f * RingScale(elapsed, settings);
            view.Effect(ring, 5, at, .54f, .54f, 0, tint);
            view.Effect(pulse, 4, at, size, size, 0, tint);
        }

        void Strike(Collider2D obstacle, float now, bool free)
        {
            foreach (var enemy in enemies)
            {
                if (!enemy || struck.Contains(enemy) || !mobs.CanTarget(enemy)) continue;
                Vector2 delta = (Vector2)enemy.position - feet;
                Vector3 size = enemy.lossyScale;
                float x = facing * delta.x, half = Mathf.Abs(size.y) * .5f;
                if (!HitsEnemy(x, delta.y, Mathf.Abs(size.x) * .5f, half, reach,
                    obstacle || reach < settings.Reach * H, settings.StrikeHeight * H)) continue;
                int damage = Damage(mobs.FirstDamage, perfect, settings);
                if (mobs.TryHit(enemy, damage, facing, perfect ? settings.PerfectPush : settings.NormalPush,
                    perfect ? settings.PerfectBreak : settings.NormalBreak, punch: true)) struck.Add(enemy);
            }
            if (!struckRock && rock.Matches(obstacle, feet, facing, settings.StrikeHeight * H))
            {
                struckRock = true;
                if (perfect) rock.Break(now);
                hud.Tell(perfect ? "完美重拳    岩壁已碎" : "等双环重合变金时松开", 1.15f);
            }
            if (!free && struckRock)
                ready = started + contact + HeavyDelay(struckRock, perfect, struck.Count != 0, settings);
        }
    }
}
