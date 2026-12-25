using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.World.Region.Forest
{
    // 原点在右轴，坐标以身高为单位。整板只有一个转角，绳结和承重绳均在左端。
    internal sealed class ForestBridgeView : MonoBehaviour
    {
        const float Length = 7.6f, Raised = 26.5f * Mathf.Deg2Rad;
        const float Step = 1f / 240, Gravity = 2 * 1.35f / (.35f * .35f);
        static readonly Vector2 Anchor = At(112.23f, 11.12f);
        static readonly Vector2 Tie = new(-Length + .47f, .167f);
        static readonly Vector2 Knot = Vector2.Lerp(Anchor, Rotate(Tie, -Raised), .537f);
        static Vector2 At(float x, float y) => new(x - 119.05f, 16.19f - y);
        static Vector2 Rotate(Vector2 p, float a) => new(p.x * Mathf.Cos(a) - p.y * Mathf.Sin(a),
            p.x * Mathf.Sin(a) + p.y * Mathf.Cos(a));

        Transform board, car, water, leaves;
        readonly Transform[] wheels = new Transform[2];
        GameObject intact;
        ForestBridgeRope top, bottom;
        SpriteRenderer flash;
        readonly SpriteRenderer[] chips = new SpriteRenderer[22];
        float angle, velocity, elapsed, remainder, impact;
        Action land;
        bool falling;

        internal static ForestBridgeView Attach(GameObject folded, GameObject bridge, Transform target)
        {
            var room = target.parent;
            var existing = room.GetComponentInChildren<ForestBridgeView>(true);
            if (existing) return existing;
            var sprites = Resources.LoadAll<Sprite>("Forest/F14Bridge").ToDictionary(s => s.name);
            foreach (var name in new[] { "Banks", "Canal", "Leaves" })
                sprites[name] = Resources.Load<Sprite>("Forest/F14" + name);

            var floor = bridge.GetComponent<BoxCollider2D>();
            var corner = bridge.transform.TransformPoint(floor.offset + floor.size * .5f);
            var root = new GameObject("F14Bridge").transform;
            root.position = corner - Vector3.up * (.19f * H);
            root.localScale = Vector3.one * H;
            root.SetParent(room, true);
            var view = root.gameObject.AddComponent<ForestBridgeView>();
            view.Build(sprites);

            // 保留原房间的碰撞、升降机和队友逻辑，只隐藏被定稿地形替换的色块。
            foreach (Transform part in room)
            {
                if (!part.TryGetComponent<SpriteRenderer>(out var sr)) continue;
                var key = part.name.Split(' ')[0];
                if (key is "Room" or "Grid" or "roof" or "floor" or "thin" or "Stand" or
                    "Hanger" or "Rail" or "Bridge" or "Folded" or "bridgeSwitch" or "Lift")
                    sr.enabled = false;
                if (key == "Lift") view.car = part;
            }

            foreach (var sr in target.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = false;

            // 同一个开关供点射、手瞄和每发弹丸使用。收起的碰撞体随斜板摆放。
            target.position = root.TransformPoint(Knot);
            folded.transform.SetPositionAndRotation(root.TransformPoint(Rotate(new Vector2(-Length / 2, 0), -Raised)),
                Quaternion.Euler(0, 0, -Raised * Mathf.Rad2Deg));
            folded.transform.localScale = new Vector3(Length * H, .38f * H, 1);
            return view;
        }

        void Build(Dictionary<string, Sprite> art)
        {
            SpriteRenderer Part(string key, int order, Vector2 center, float width, float height, Transform parent = null)
            {
                var sr = new GameObject(key).AddComponent<SpriteRenderer>();
                sr.sprite = art[key];
                sr.sortingOrder = order;
                sr.transform.SetParent(parent ? parent : transform, false);
                sr.transform.localPosition = center;
                var size = sr.sprite.bounds.size;
                sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1);
                return sr;
            }

            // F13 的底部暗影延伸到井下。用下层水道在出口处渐变接住，不改变上层场景。
            var scenery = new GameObject("Scenery").transform;
            scenery.SetParent(transform, false);
            scenery.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = -4;
            water = Part("Canal", -3, At(111.1f, 16.95f), 24, 13, scenery).transform;
            Part("Banks", -2, At(111.75f, 15.9f), 24.8f, 12, scenery);
            leaves = Part("Leaves", -1, At(111.75f, 15.7f), 24.8f, 12, scenery).transform;
            for (int i = 0; i < 2; i++)
            {
                int side = i * 2 - 1;
                var p = At(i == 0 ? 106.98127f : 109.27898f, 9.992f);
                Part("Hub", -3, p + new Vector2(.13f * side, -.07f), .55f, .38f).flipX = i == 1;
                wheels[i] = Part("Wheel", -1, p, .454f, .454f).transform;
            }

            board = new GameObject("Deck").transform;
            board.SetParent(transform, false);
            Part("Board", -3, new Vector2(-3.65f, .025f), 8, .65f, board);
            Part("Axle", -1, At(119.33f, 16.195f), 1.1f, .71f);
            Part("Pin", -1, Anchor, .3f, .3f);
            intact = new GameObject("Taut");
            intact.transform.SetParent(transform, false);
            Part("Suspension", -2, At(112.5f, 11.99f), 1, 2.22f, intact.transform);
            Part("Knot", -1, Knot, 1.22f, 1.22f, intact.transform);
            Part("Mark", -1, At(109.78823f, 16), 1.1f, .30f, intact.transform);
            SpriteRenderer Strand(string key) => Part(key, -2, default, 1, 1);
            top = new ForestBridgeRope(Strand, Anchor, Knot);
            bottom = new ForestBridgeRope(Strand, Rotate(Tie, -Raised), Knot);
            flash = Part("Light", 3, Knot, 1.394f, 1.394f);
            for (int i = 0; i < chips.Length; i++)
                chips[i] = Part(i >= 12 ? "Moss" : i % 2 == 0 ? "Chip" : "Loose", 2, default, 1, 1);
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera) return;
            Vector2 delta = (Vector2)transform.InverseTransformPoint(camera.transform.position) - At(111.5f, 15.56f);
            delta.x = Mathf.Clamp(delta.x, -6, 6);
            delta.y = Mathf.Clamp(delta.y, -3, 2);
            water.localPosition = At(111.1f, 16.95f) + Vector2.Scale(delta, new Vector2(.18f, .12f));
            leaves.localPosition = At(111.75f, 15.7f) - Vector2.Scale(delta, new Vector2(.056f, .05f));
            if (!car) return;
            float roll = (6.07f - transform.InverseTransformPoint(car.position).y) / .178f * Mathf.Rad2Deg;
            wheels[0].localRotation = Quaternion.Euler(0, 0, -roll);
            wheels[1].localRotation = Quaternion.Euler(0, 0, roll);
        }

        // 读档、调试重置及场景解绑直接恢复静态姿态，不触发音效或触地事件。
        internal void Pose(bool open)
        {
            land = null;
            falling = false;
            elapsed = remainder = velocity = impact = 0;
            angle = open ? 0 : Raised;
            board.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
            intact.SetActive(!open);
            top.Reset(Anchor, open);
            bottom.Reset(Tie, open);
            flash.enabled = false;
            foreach (var chip in chips) chip.enabled = false;
        }

        internal void Release(Action contact)
        {
            land = contact;
            falling = true;
            intact.SetActive(false);
            top.Cut();
            bottom.Cut();
            flash.enabled = true;
            flash.color = Color.white;
        }

        void Update()
        {
            if (!falling || Time.deltaTime <= 0) return;
            remainder += Time.deltaTime;
            while (remainder >= Step)
            {
                elapsed += Step;
                remainder -= Step;
                if (angle > 0 || velocity > 0)
                {
                    // 匀质板绕右端转动。第一次碰托座时启用桥面，余下的小回弹只影响显示。
                    velocity -= 1.5f * Gravity / Length * Mathf.Cos(angle) * Step;
                    angle += velocity * Step;
                    if (angle <= 0)
                    {
                        angle = 0;
                        velocity = impact == 0 ? -velocity * .102f : 0;
                        if (impact == 0)
                        {
                            impact = elapsed;
                            land?.Invoke();
                            land = null;
                        }
                    }
                }
                top.Advance(Anchor, Gravity * Step * Step, 0);
                bottom.Advance(Rotate(Tie, -angle), Gravity * Step * Step, angle);
            }
            board.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
            top.Draw();
            bottom.Draw();
            flash.enabled = elapsed < .151f;
            flash.color = new Color(1, 1, 1, Mathf.Clamp01(1 - elapsed / .151f));
            Scatter(0, 12, Knot, elapsed);
            if (impact > 0) Scatter(12, chips.Length, At(111.525f, 16.199f), elapsed - impact);
            if (elapsed >= 2.5f) falling = false;
        }

        void Scatter(int start, int end, Vector2 origin, float age)
        {
            bool dust = start != 0;
            for (int i = start; i < end; i++)
            {
                var sr = chips[i];
                float j = ((i - start) * 137.507f + (dust ? 12 : 4)) * Mathf.Deg2Rad;
                float life = .365f + .135f * Mathf.Sin(j * 4);
                sr.enabled = age < life;
                if (!sr.enabled) continue;
                float w = (dust ? .105f : .151f) * .49f * (1 + Mathf.Abs(Mathf.Cos(2 * j)));
                sr.transform.localScale = new Vector3(w / sr.sprite.bounds.size.x, 1.68f * w / sr.sprite.bounds.size.y, 1);
                sr.transform.localPosition = origin + age * new Vector2(Mathf.Cos(j) * (dust ? 1.12f : 2.45f),
                    (dust ? 1.9f : 2.6f) * Mathf.Sin(j * .5f) - .5f * Gravity * age);
                sr.transform.localRotation = Quaternion.Euler(0, 0, -(j + Mathf.Cos(j) * age * 11) * Mathf.Rad2Deg);
                sr.color = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1, (age / life - .32f) / .67f));
            }
        }
    }
}
