using System;
using UnityEngine;

namespace LittleWitch.Game.World.Region.Forest
{
    // 两截断绳各保留一个固定端。下截跟着板头，不能穿过桥面。
    internal sealed class ForestBridgeRope
    {
        const int Count = 10;
        readonly SpriteRenderer[] pieces = new SpriteRenderer[Count + 1];
        readonly Vector2[] nodes = new Vector2[Count + 1], prior = new Vector2[Count + 1];
        readonly Vector2 anchor, knot;
        readonly float length;
        readonly bool onBoard;

        internal ForestBridgeRope(Func<string, SpriteRenderer> part, Vector2 anchor, Vector2 knot)
        {
            this.anchor = anchor;
            this.knot = knot;
            onBoard = anchor.y < knot.y;
            length = Vector2.Distance(anchor, knot) / Count;
            for (int i = 0; i <= Count; i++) pieces[i] = part(i == Count ? "Loose" : "Cord");
        }

        internal void Reset(Vector2 start, bool open)
        {
            foreach (var part in pieces) part.enabled = open;
            if (!open) return;
            for (int i = 0; i <= Count; i++)
            {
                float d = i * length;
                nodes[i] = start + (onBoard ? new Vector2(-Mathf.Min(d, .48f), .04f - Mathf.Max(0, d - .48f))
                    : Vector2.down * d);
            }
            Draw();
        }

        internal void Cut()
        {
            for (int i = 0; i <= Count; i++)
            {
                float k = (float)i / Count;
                nodes[i] = Vector2.Lerp(anchor, knot, k);
                prior[i] = nodes[i] - new Vector2(.63f, .777f) * ((onBoard ? .93f : 1.63f) * k * k * k / 240);
                pieces[i].enabled = true;
            }
            Draw();
        }

        internal void Advance(Vector2 start, float gravity, float angle)
        {
            nodes[0] = start;
            for (int i = 1; i <= Count; i++)
            {
                var p = nodes[i];
                nodes[i] += (p - prior[i]) * (onBoard ? .976f : .99f) + Vector2.down * gravity;
                prior[i] = p;
            }

            var along = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle));
            var normal = Vector2.Perpendicular(along);
            for (int pass = 0; pass < 18; pass++)
            {
                for (int i = 1; i <= Count; i++)
                {
                    var diff = nodes[i] - nodes[i - 1];
                    var correction = diff - diff.normalized * length;
                    if (i > 1) nodes[i - 1] += correction * .5f;
                    nodes[i] -= correction * (i == 1 ? 1 : .5f);
                }
                if (!onBoard) continue;
                for (int i = 1; i <= Count; i++)
                {
                    float height = Vector2.Dot(normal, nodes[i]);
                    if (Vector2.Dot(along, nodes[i]) < -7.611f || height >= .207f) continue;
                    nodes[i] += normal * (.207f - height);
                    if (pass == 17) prior[i] = Vector2.Lerp(prior[i], nodes[i], .46f);
                }
            }
        }

        internal void Draw()
        {
            for (int i = 0; i <= Count; i++)
            {
                var sr = pieces[i];
                int j = Mathf.Min(i, Count - 1);
                Vector2 d = nodes[j + 1] - nodes[j];
                if (i == Count) d += d.normalized * .062f;
                sr.transform.localPosition = nodes[j] + .5f * d;
                sr.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);
                sr.transform.localScale = new Vector3((i == Count ? .117f : .199f) / sr.sprite.bounds.size.x,
                    (d.magnitude + .016f) / sr.sprite.bounds.size.y, 1);
            }
        }
    }
}
