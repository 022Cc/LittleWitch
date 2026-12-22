using System;
using System.Collections.Generic;
using SpellPractice;
using UnityEngine;
using UnityEngine.InputSystem;
using static LittleWitch.Game.Config.ConfigCompanion;
using static LittleWitch.Game.Companions.CompanionsRules;

namespace LittleWitch.Game.Companions
{
    internal sealed class RangedCompanion
    {
        const float H = SpellPracticePlayer.H;
        readonly Values settings;
        float Max => settings.ShotRange * H;
        float R => settings.Radius * H;
        const float Enter = .32f, ToFire = .48f;
        float EndBurst => 2 * settings.ShotInterval + .06f;
        readonly SpellPracticePlayer player;
        readonly Camera camera;
        readonly Func<List<(Transform target, float radius)>> targets;
        readonly Action<Transform, int> hit;
        readonly ForestHud hud;
        readonly CompanionsView view;
        readonly CompanionsSpace space;
        readonly SpriteRenderer ally, lockMark, impact;
        readonly SpriteRenderer[] dots = new SpriteRenderer[24], shots = new SpriteRenderer[3];
        readonly float[] travel = new float[3];
        Vector2 muzzle, direction, raw, spark;
        bool active, released, manual, pad;
        float summoned, burst, ready, impactEnd;
        int fired;
        internal bool Aiming => active && !released;
        internal float CancelDistance => settings.CancelDistance;
        internal float Remaining => Mathf.Max(0, ready - Time.time);
        internal void ClearCooldown() => ready = 0;

        internal RangedCompanion(SpellPracticePlayer player, Camera camera, ForestHud hud,
            Func<List<(Transform target, float radius)>> targets, Action<Transform, int> hit,
            CompanionsView view, CompanionsSpace space, in Values settings)
        {
            this.player = player;
            this.settings = settings;
            this.camera = camera;
            this.targets = targets;
            this.hit = hit;
            this.hud = hud;
            this.view = view;
            this.space = space;
            ally = view.Layer("Swallow", 12);
            lockMark = view.Layer("Lock", 13);
            impact = view.Layer("GoldImpact", 15);
            for (int i = 0; i < dots.Length; i++) dots[i] = view.Layer("AimDot", 11);
            for (int i = 0; i < shots.Length; i++) shots[i] = view.Layer("GoldShot", 14);
        }

        internal void Cancel()
        {
            active = released = manual = false;
            ally.enabled = lockMark.enabled = impact.enabled = false;
            foreach (var sr in shots) sr.enabled = false;
            foreach (var sr in dots) sr.enabled = false;
            impactEnd = 0;
        }

        internal void Begin()
        {
            if (active || Remaining > 0) return;
            Vector2 ray = new Vector2(.45f * player.Facing * H, 1.15f * H - SpellPracticePlayer.FootOffset);
            float distance = space.Clear(player.Position, ray.normalized, ray.magnitude, .22f * H);
            if (distance < .12f * H) { hud.Tell("召唤位置被挡住了", .65f); return; }
            muzzle = player.Position + ray.normalized * distance;
            raw = Vector2.right * player.Facing;
            pad = player.Input.Device != PromptDevice.KeyboardMouse;
            active = true;
            released = manual = false;
            summoned = Time.time;
            fired = 0;
            burst = float.PositiveInfinity;
        }

        void ReadAim()
        {
            if (pad)
            {
                if (Gamepad.current == null) return;
                var v = Gamepad.current.rightStick.ReadValue();
                if (v.sqrMagnitude > .03f) raw = v.normalized;
            }
            else if (Mouse.current != null)
            {
                var v = (Vector2)camera.ScreenToWorldPoint(Mouse.current.position.ReadValue()) - muzzle;
                if (v.sqrMagnitude > .005f) raw = v.normalized;
            }
        }

        // 点按时优先前方最近的目标。手瞄在辅助角内按夹角吸附，否则保留原始方向。
        float Acquire()
        {
            direction = raw;
            float best = float.PositiveInfinity, aimAt = Max;
            foreach (var (target, _) in targets())
            {
                if (!target || !target.gameObject.activeInHierarchy) continue;
                Vector2 ray = (Vector2)target.position - muzzle;
                float d = ray.magnitude;
                if (d < .001f || d > Max) continue;
                var unit = ray / d;
                float dot = Vector2.Dot(unit, raw);
                if (manual && !WithinAssist(dot, settings.AssistAngle)) continue;
                float cost = manual ? (1 - dot) * Max + d * .01f : d + (dot < 0 ? Max : 0);
                if (cost >= best || space.Clear(muzzle, unit, d, R) < d - .001f) continue;
                direction = unit;
                best = cost;
                aimAt = d;
            }
            return space.Clear(muzzle, direction, aimAt, R);
        }

        void Guide(float distance)
        {
            var tint = new Color(1, .62f, .17f, .92f);
            for (int i = 0; i < dots.Length; i++)
            {
                float d = (.28f + i * Mathf.Max(.32f, settings.ShotRange / dots.Length)) * H;
                if (d + .16f * H >= distance) dots[i].enabled = false;
                else view.Effect(dots[i], 3, muzzle + direction * d, .055f, .055f, 0, tint);
            }
            if (distance > .15f * H)
                view.Effect(lockMark, 0, muzzle + direction * distance, .54f, .54f, Time.time * 64, Color.white);
            else lockMark.enabled = false;
        }

        internal void Tick(bool held, bool free)
        {
            if (!active) return;
            float now = Time.time, age = now - summoned;
            bool tooFar = !InRange((player.Position - muzzle).sqrMagnitude, H, settings);
            if (tooFar && fired < 3)
            {
                Cancel();
                hud.Tell("离队友太远，远射已取消", .8f);
                return;
            }
            if (!released || (!manual && now < burst))
            {
                if (!released && age >= settings.AimDelay) { manual = true; ReadAim(); }
                float distance = Acquire();
                if (!released && !held)
                {
                    released = true;
                    burst = Mathf.Max(summoned + ToFire, now + .04f);
                    if (!free) ready = now + settings.ShotCooldown;
                }
                Guide(distance);
            }
            float t = now - burst;
            int octant = Octant(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            if (t < 0)
            {
                int index = age < Enter ? (int)(age * 50) :
                    t >= -.04f ? 78 + Mathf.Clamp((int)((t + .04f) * 50), 0, 1) :
                    64 + Mathf.Min(13, (int)((age - Enter) * 100));
                if (age > ToFire && t < -.04f)
                    index = 73 + Mathf.RoundToInt(Mathf.PingPong((age - ToFire) * 20 + 4, 4));
                view.Bird(ally, index, muzzle, octant);
                return;
            }
            if (fired == 0)
            {
                lockMark.enabled = false;
                foreach (var dot in dots) dot.enabled = false;
            }
            while (fired < 3 && t >= fired * settings.ShotInterval)
            {
                travel[fired] = 0;
                shots[fired++].enabled = true;
            }
            if (t < EndBurst)
            {
                // 每发取原稿五帧，缩到玩法规定的 80 ms，火光与生成弹体同帧。
                int shot = Mathf.Min(2, fired - 1);
                int pose = 34 + shot * 5 + Mathf.Clamp((int)((t - shot * settings.ShotInterval) * 5 / settings.ShotInterval), 0, 4);
                view.Bird(ally, Mathf.Min(47, pose), muzzle, octant);
            }
            else if (t < EndBurst + .32f)
                view.Bird(ally, Mathf.Min(63, 48 + (int)((t - EndBurst) * 50)), muzzle, octant);
            else ally.enabled = false;

            bool flying = false;
            for (int i = 0; i < fired; i++)
            {
                if (!shots[i].enabled) continue;
                float next = Travel(t, i, settings) * H;
                Vector2 from = muzzle + direction * travel[i];
                if (Impact(from, next - travel[i]) || next >= Max) { shots[i].enabled = false; continue; }
                travel[i] = next;
                flying = true;
                float width = Mathf.Min(.68f, next / H + .04f);
                view.Effect(shots[i], 1, muzzle + direction * (next - width * H * .43f),
                    width, 3 * settings.Radius, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Color.white);
            }
            impact.enabled = false;
            if (now < impactEnd)
            {
                float u = (impactEnd - now) / .125f, size = .66f - .33f * u;
                view.Effect(impact, 2, spark, size, size, 15 * u, new Color(1, 1, 1, u));
            }
            if (!ally.enabled && !flying && !impact.enabled && fired == 3) active = false;
        }

        bool Impact(Vector2 from, float step)
        {
            if (step <= 0) return false;
            float limit = space.Clear(from, direction, step, R);
            bool wall = limit < step;
            Transform first = null;
            foreach (var (target, radius) in targets())
            {
                if (!target || !target.gameObject.activeInHierarchy) continue;
                Vector2 ray = (Vector2)target.position - from;
                float dot = Vector2.Dot(ray, direction);
                float entry = Entry(dot, Mathf.Max(0, ray.sqrMagnitude - dot * dot), radius + R);
                if (entry > limit) continue;
                // 扩张后的受击圆可能越过薄墙。额外核对目标中心的视线。
                float d = ray.magnitude;
                if (d > .001f && space.Clear(from, ray / d, d, .005f) < d - .001f) continue;
                first = target;
                limit = entry;
            }
            if (!first && !wall) return false;
            spark = from + direction * limit;
            impactEnd = Time.time + .125f;
            if (first) hit(first, direction.x >= 0 ? 1 : -1);
            return true;
        }
    }
}
