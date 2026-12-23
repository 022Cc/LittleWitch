using System;
using System.Collections.Generic;
using LittleWitch.Game.Entity.Companion;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using static LittleWitch.Game.Data.Config.ConfigCompanion;
using static LittleWitch.Game.Entity.Companion.CompanionRules;

namespace LittleWitch.Game.Entity.Projectile
{
    internal sealed class ProjectileFlight
    {
        const float H = PlayerController.H;
        readonly Values settings;
        float Max => settings.ShotRange * H;
        float R => settings.Radius * H;
        readonly Func<List<(Transform target, float radius)>> targets;
        readonly Action<Transform, int> hit;
        readonly CompanionView view;
        readonly CompanionSpace space;
        readonly SpriteRenderer impact;
        readonly SpriteRenderer[] shots = new SpriteRenderer[3];
        readonly float[] travel = new float[3];
        Vector2 spark;
        float impactEnd;

        internal ProjectileFlight(CompanionSpace space, CompanionView view, in Values settings,
            Func<List<(Transform target, float radius)>> targets, Action<Transform, int> hit)
        {
            this.space = space;
            this.view = view;
            this.settings = settings;
            this.targets = targets;
            this.hit = hit;
            impact = view.Layer("GoldImpact", 15);
            for (int i = 0; i < shots.Length; i++) shots[i] = view.Layer("GoldShot", 14);
        }

        internal void Cancel()
        {
            foreach (var sr in shots) sr.enabled = false;
            impact.enabled = false;
            impactEnd = 0;
        }

        internal void Launch(int index)
        {
            travel[index] = 0;
            shots[index].enabled = true;
        }

        internal bool Tick(float t, float now, int fired, Vector2 muzzle, Vector2 direction)
        {
            bool flying = false;
            for (int i = 0; i < fired; i++)
            {
                if (!shots[i].enabled) continue;
                float next = Travel(t, i, settings) * H;
                Vector2 from = muzzle + direction * travel[i];
                if (Impact(from, direction, next - travel[i]) || next >= Max) { shots[i].enabled = false; continue; }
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
            return flying || impact.enabled;
        }

        bool Impact(Vector2 from, Vector2 direction, float step)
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
