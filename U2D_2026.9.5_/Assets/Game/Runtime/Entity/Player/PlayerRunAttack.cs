using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

namespace LittleWitch.Game.Entity.Player
{
    // Two independent cel tracks. Keep the original textures, scale, pivots and Animator run timing.
    internal sealed class PlayerRunAttack
    {
        readonly Sprite runFront, runBack, staff;
        readonly SpriteRenderer runner, upper, effects, front, back, farArm;
        readonly Dictionary<(Sprite, Vector2Int, int), (Sprite core, int rise, Sprite waist, Sprite folds, int index)> strides = new();
        readonly Dictionary<Sprite, PlayerAirPose> jumps = new();
        enum ArmLayer { Front, Release, Behind, Run }
        readonly Dictionary<(PlayerRunPose pose, bool jumping, ArmLayer layer), (Sprite upper, Sprite behind)> swings = new();
        internal enum Motion { Original, Across, Raise, Strike, Loosen, Release, Short, Spark, Carry }

        public PlayerRunAttack(SpriteRenderer body, SpriteRenderer effects, PlayerComboAnimation art)
        {
            runner = body;
            this.effects = effects;
            upper = Layer("RunAttack", 2);
            front = Layer("RunWaist", 0);
            back = Layer("RunFolds", 0);
            farArm = Layer("RunFarArm", -1);

            staff = art.body[10];

            // Opposite arm swings expose complementary parts of the same running tunic.
            // Keep the uncovered fabric at 1:1, with no standing hem or stretched pixels.
            runFront = art.runFront;
            runBack = art.runBack;

            SpriteRenderer Layer(string name, int order)
            {
                var layer = new GameObject(name).AddComponent<SpriteRenderer>();
                layer.transform.SetParent(body.transform.parent, false);
                layer.gameObject.layer = body.gameObject.layer;
                layer.sharedMaterial = body.sharedMaterial;
                layer.sortingLayerID = body.sortingLayerID;
                layer.sortingOrder = body.sortingOrder + order;
                layer.enabled = false;
                return layer;
            }
        }

        internal void SyncMaterial()
        {
            upper.sharedMaterial = front.sharedMaterial = back.sharedMaterial = farArm.sharedMaterial = runner.sharedMaterial;
        }

        public void Hide()
        {
            if (!upper.enabled) return;
            front.enabled = back.enabled = farArm.enabled = upper.enabled = false;
            effects.transform.localPosition = Vector3.zero;
            effects.sortingOrder = 1;
        }

        public void Release()
        {
            foreach (var stride in strides.Values)
            {
                Object.Destroy(stride.core);
                Object.Destroy(stride.folds);
                Object.Destroy(stride.waist);
            }
            foreach (var jump in jumps.Values) Object.Destroy(jump.Body);
            foreach (var swing in swings.Values)
            {
                Object.Destroy(swing.upper);
                if (swing.behind) Object.Destroy(swing.behind);
            }
        }

        // A buffered second swing can link at 233 ms while the first still shows cel 13.
        // Finish the arc and pass through the upright grip before the staff crosses the hat.
        // Both damage windows use the original cels and clock.
        internal static int PoseFrame(PlayerCombo combo, int frame)
        {
            if (frame is >= 13 and <= 15)
                return combo.Ms switch { < 212 => 13, < 225 => 14, < 254 => 15, _ => 16 };
            if (frame is >= 17 and <= 22)
                return combo.Ms switch
                {
                    < 24 => 16, < 34 => 17, < 42 => 18, < 46 => 19,
                    < 50 => 20, < 60 => 21, _ => 22
                };
            return frame;
        }

        // Extra keys live only on the visual track. The combo clock still owns the hit frames.
        internal static (int frame, Motion motion) VisualKey(PlayerCombo combo, bool jumping = false)
        {
            float ms = combo.Ms;
            int frame = PoseFrame(combo, combo.Frame);
            // A buffered third attack keeps both hands on the low grip.
            if (!jumping && combo.KeepGrip && frame is 1 or 31 or 32 or 33)
                return (frame, Motion.Carry);
            if (combo.Returning)
                return ms switch
                {
                    < 377 => (34, Motion.Loosen),
                    < 389 => (34, Motion.Release),
                    < 405 => (34, Motion.Original),
                    < 419 => (35, Motion.Original),
                    < 433 => (35, Motion.Short),
                    < 447 => (35, Motion.Spark),
                    _ => (36, Motion.Original)
                };
            if (combo.Second)
            {
                // At 60 Hz the link has room for five readable drawings.
                // Give the three middle poses 16.8 ms each so that the
                // loaded shoulder reads even when the link starts mid-tick.
                if (!jumping && ms < 80)
                    return ms switch
                    {
                        < 15.5f => (15, Motion.Across),
                        < 32.3f => (17, Motion.Original),
                        < 49.1f => (20, Motion.Original),
                        < 65.9f => (15, Motion.Raise),
                        _ => (15, Motion.Strike)
                    };
                // Each crossing lasts at least a 60 Hz tick. The return accelerates
                // through the vertical before the first active downstroke cel.
                if (ms is >= 7 and < 24)
                    return (15, Motion.Across);
                if (ms is >= 63 and < 80)
                    return (15, ms < 71 ? Motion.Raise : Motion.Strike);
                if (frame >= 34 && ms < 340)
                    return (33, ms < 322 ? Motion.Short : Motion.Spark);
            }
            else if (frame == 0)
                return (1, ms < 7 ? Motion.Spark : Motion.Short);
            return (frame, Motion.Original);
        }

        // Keep the hit and arc on their original clock. Skip the slow
        // intermediate diagonal and ease out over the bottom of the swing.
        internal static (int cel, float progress) ArmSample(int frame, float clipMs, int[] starts)
        {
            // The last two source cels play on visual cel 33 as the staff retracts.
            if (frame is >= 31 and <= 33)
            {
                int source = frame;
                if (frame == 33 && clipMs >= starts[34])
                    source = clipMs < starts[35] ? 34 : 35;
                float midpoint = (starts[source] + starts[source + 1]) * .5f;
                return (frame, source != 33 && clipMs >= midpoint ? .5f : 0);
            }
            if (frame == 30 && clipMs - starts[30] >= 12) return (30, .5f);
            if (frame is >= 25 and <= 29)
            {
                float ms = clipMs - starts[26];
                if (ms >= -10)
                    return ms switch
                    {
                        < 4 => (26, .25f),
                        < 14 => (27, 0),
                        < 24 => (27, .5f),
                        < 34 => (28, 0),
                        < 44 => (28, 1f / 3),
                        < 54 => (28, .7f),
                        < 64 => (29, 0),
                        < 74 => (29, .25f),
                        < 84 => (29, .5f),
                        _ => (29, .75f)
                    };
            }
            return (frame, StrokeProgress(frame, clipMs, starts));
        }

        static float StrokeProgress(int frame, float clipMs, int[] starts)
        {
            if (frame == 16)
                return clipMs switch { < 276 => 0, < 298 => .25f, < 325 => .5f, < 352 => .75f, _ => 1 };
            if (!(frame is >= 8 and <= 12 or >= 23 and <= 25)) return 0;
            int duration = starts[frame + 1] - starts[frame];
            // Use the nearest quarter of the arc during the cut. Rounding
            // down to half-cels held the tip back, then skipped through impact.
            if (frame >= 23)
            {
                float t = Mathf.Clamp01((clipMs - starts[frame]) / duration);
                return Mathf.RoundToInt(t * 4) * .25f;
            }
            int count = duration >= 25 ? 3 : 2;
            int tick = Mathf.FloorToInt((clipMs - starts[frame]) * count / duration);
            return Mathf.Clamp(tick, 0, count - 1) / (float)count;
        }

        public void Show(PlayerCombo combo, PlayerComboAnimation art, bool jumping = false)
        {
            var (frame, motion) = VisualKey(combo, jumping);
            Sprite pose = frame switch
            {
                34 when combo.Returning => art.lowerStaff,
                35 when combo.Returning => art.tuckStaff,
                0 or >= 34 => null,
                _ => art.body[frame]
            };
            bool hasArc = !combo.Returning && motion == Motion.Original;
            var (cel, progress) = jumping || motion == Motion.Carry
                ? (frame, 0f) : ArmSample(frame, combo.ClipMs, art.startsMs);
            Show(cel, pose, hasArc ? art.arc[frame] : null, motion, jumping, progress);
        }

        public void Show(int frame, Sprite pose, Sprite arc, Motion motion = Motion.Original, bool jumping = false, float progress = 0)
        {
            // Empty hands are the exact, unmasked run cel. Never cut back to Idle between swings.
            if (!pose)
            {
                Hide();
                return;
            }
            Sprite step = runner.sprite;
            float unit = 1f / step.pixelsPerUnit;
            Vector2Int anchor;
            PlayerRunPose key;
            var layer = ArmLayer.Front;
            if (jumping)
            {
                if (!jumps.TryGetValue(step, out var jump))
                    jumps.Add(step, jump = new PlayerAirPose(step));
                runner.sprite = jump.Body;
                anchor = jump.Anchor;
                key = jump.Swing(frame, motion);
                // A jump already contains the whole skirt. Never overlay run folds.
                front.enabled = back.enabled = false;
            }
            else
            {
                var chest = PlayerRunPose.Chest(frame, motion, progress);
                int drag = PlayerRunPose.HatDrag(frame, motion);
                if (!strides.TryGetValue((step, chest, drag), out var stride))
                    strides.Add((step, chest, drag), stride = StrideMasks(step, chest, drag));
                if (motion != Motion.Carry && frame is >= 31 and <= 33)
                    layer = (frame, motion, progress) switch
                    {
                        (31, _, 0) => ArmLayer.Release,
                        (33, Motion.Spark, > 0) => ArmLayer.Run,
                        _ => ArmLayer.Behind
                    };
                // Rejoin the actual run drawing under the last shrinking spark.
                if (layer != ArmLayer.Run) runner.sprite = stride.core;
                anchor = chest + new Vector2Int(0, -stride.rise);
                key = PlayerRunPose.At(frame, motion, stride.index, progress);
                front.sprite = stride.waist;
                back.sprite = stride.folds;
                front.enabled = back.enabled = layer != ArmLayer.Run;
                front.color = back.color = runner.color;
                front.transform.localPosition = back.transform.localPosition = new Vector3(0, stride.rise, 0) * unit;
            }
            var cacheKey = (key, jumping, layer);
            if (!swings.TryGetValue(cacheKey, out var swing))
                swings.Add(cacheKey, swing = DrawArms(key, jumping, layer));
            upper.sprite = swing.upper;
            upper.enabled = true;
            upper.color = runner.color;
            upper.transform.localPosition = new Vector3(anchor.x, -anchor.y, 0) * unit;
            farArm.enabled = layer == ArmLayer.Behind;
            if (farArm.enabled)
            {
                farArm.sprite = swing.behind;
                farArm.color = upper.color;
                farArm.transform.localPosition = upper.transform.localPosition;
            }
            effects.transform.localPosition = upper.transform.localPosition + Vector3.up * (Lift(frame) * unit);
            effects.sortingOrder = upper.sortingOrder + 1;
            effects.sprite = arc;
        }

        internal static bool Crossing(Motion motion) => motion is Motion.Across or Motion.Raise or Motion.Strike;

        (Sprite, int, Sprite, Sprite, int) StrideMasks(Sprite step, Vector2Int chest, int drag)
        {
            // Only the arm cutouts move with the bob. The skirt outline, hem and
            // boots below them come straight from this Animator sample.
            int index = 0;
            if (step.name.StartsWith("run_")) int.TryParse(step.name.Substring(4), out index);
            index = Mathf.Clamp(index, 0, 15);
            int rise = PlayerRunPose.Rise(index);
            int phase = Mathf.Min(index, 16 - index);
            bool forward = phase >= 5;
            int edge = forward ? 76 : 58;
            int cuff = phase switch { 3 => 54, 4 => 60, 5 => 65, _ => 41 };
            var waist = new Mask(runFront, chest);
            waist.Band(84, 87, 54, edge, 45, edge);
            if (forward) waist.Band(82, 84, 58, 76, 58, 76);
            waist.Band(87, 90, 45, edge, 44, edge);
            waist.Band(90, 96, 44, edge, 44, edge);
            // The front fold drifts right as the legs cross. Follow that seam
            // under the fist until the actual run pixels become visible again.
            if (cuff == 65)
            {
                waist.Band(96, 100, 44, 57, 41, 57);
                waist.Patch(96, 100, 57, edge, 2);
            }
            else waist.Band(96, 100, 44, edge, 41, edge);
            if (cuff > 41) waist.Patch(100, 105, 41, cuff, cuff == 60 ? 4 : cuff == 65 ? 2 : 0);

            var mask = new Mask(step, chest, rise, drag);
            // One mesh, one pivot. The head, cape and hem can never move
            // independently. Cut out only the two running sleeves and fists.
            var folds = new Mask(runBack, chest);
            int hair = phase < 3 ? 44 : 0;
            int tip = index switch { 0 or 1 => 78, 2 => 81, 14 => 78, _ => 77 };
            mask.Band(0, tip - rise, 0, 152, 0, 152);
            mask.Band(tip - rise, 82 - rise, hair, 152, hair, 152);
            mask.Band(82 - rise, 84 - rise, hair, 58, hair, 58);
            if (hair > 0) folds.Band(tip, 84, 37, hair, 37, hair);
            if (!forward) mask.Band(82 - rise, 100 - rise, edge, 76, edge, 76);

            // The far fist passes behind the coat. Restore the original edge
            // as soon as it clears, including the two narrow passing steps.
            int start = phase is 3 or 4 ? 88 : 82;
            int clear = phase switch { 0 => 94, 1 => 95, 2 => 98, 3 or 4 => 100, _ => 82 };
            if (start > 82) mask.Band(82 - rise, start - rise, 76, 152, 76, 152);
            if (start < clear)
            {
                // Narrow the edge as the legs pass. Sample one or two pixels
                // farther into the same fold, without scaling the fabric.
                if (phase <= 1) folds.Band(start, clear, 76, 100, 76, 100);
                else
                {
                    folds.Patch(start, 94, 76, 100, phase == 2 ? 0 : -1);
                    folds.Patch(94, Mathf.Min(99, clear), 76, 100, phase == 3 ? -1 : -2);
                    if (clear == 100) folds.Patch(99, 100, 76, 100, -1);
                }
            }
            if (clear < 100) mask.Band(clear - rise, 100 - rise, 76, 152, 76, 152);

            // Keep the animated rear outline up to the near sleeve.
            int corner = phase < 4 ? 0 : 42;
            int cut = phase < 3 ? 0 : 40;
            if (corner > 0) mask.Band(84 - rise, 90 - rise, 0, corner, 0, corner);
            folds.Band(84, 87, corner, 54, corner, 45);
            folds.Band(87, 90, corner, 45, corner, 44);
            if (cut > 0) mask.Band(90 - rise, 96 - rise, 0, cut, 0, cut);
            folds.Band(90, 96, cut, 44, cut, 44);
            folds.Band(96, 100, 36, 44, 36, 41);
            mask.Band(96 - rise, 100 - rise, 0, 36, 0, 36);
            int rim = phase == 3 ? 81 : 152;
            mask.Band(100 - rise, 105 - rise, 0, 41, 0, 41);
            mask.Band(100 - rise, 105 - rise, cuff, rim, cuff, rim);
            mask.Band(105 - rise, 144, 0, 152, 0, 152);
            return (mask.Build(), rise, waist.Build(), folds.Build(), index);
        }

        static int Lift(int frame) => frame switch
        {
            25 or 30 => 2,
            29 => 3,
            26 or 27 or 28 => 4,
            24 or 31 => 1,
            _ => 0
        };

        // Nine-pixel hand drawings. Keep the thumb on the inside of the
        // grip, change the knuckle silhouette with the shaft, and let the
        // fingers uncurl at the catch. All swatches come from combo_10.
        static readonly string[] Palm =
        {
            "   ##    ", "  #st#   ", " #sttt## ", "#sttttts#",
            "#ttttss# ", "#stttuus#", " #ustss# ", "  #us##  ", "   ##    "
        };
        static readonly string[] Level =
        {
            "   ###   ", "  #utt#  ", " #utttt# ", "#sttttut#",
            "#tttttst#", "#utttust#", " #sttuu# ", "  ##us#  ", "    ##   "
        };
        static readonly string[] Tilted =
        {
            "  ###    ", " #stt##  ", "#uttttt# ", "#ttttutt#",
            "#uttttst#", " #uttuss#", " #sutsu# ", "  ##ss#  ", "    ##   "
        };
        static readonly string[] Upright =
        {
            "  ####   ", " #sttt## ", " #tttttu#", "#uttuuus#",
            "#tttttt# ", "#utttsus#", " #uttus# ", "  #ss##  ", "   ##    "
        };

        static void RunHand(Mask mask, PlayerRunPose pose, Vector2Int center, bool far)
        {
            bool open = pose.loose && far != pose.farHolds;
            Vector2 axis = pose.Axis;
            var drawing = open ? Palm : Mathf.Abs(axis.y) < .36f ? Level :
                Mathf.Abs(axis.x) < .4f ? Upright : Tilted;
            bool mirror = open ? far : drawing == Tilted ? axis.x * axis.y < 0 : far;
            for (int y = 0; y < drawing.Length; y++)
            {
                string row = drawing[y];
                for (int x = 0; x < row.Length;)
                {
                    int start = x;
                    char ink = row[x++];
                    while (x < row.Length && row[x] == ink) x++;
                    if (ink == ' ') continue;
                    var sample = ink switch
                    {
                        't' => far ? new Vector2Int(135, 108) : new Vector2Int(121, 107),
                        'u' => new Vector2Int(122, 107),
                        's' => far ? new Vector2Int(133, 108) : new Vector2Int(120, 107),
                        _ => new Vector2Int(120, 106)
                    };
                    int left = center.x - 4 + (mirror ? row.Length - x : start);
                    mask.Span(left, left + x - start, center.y - 4 + y, sample);
                }
            }
        }

        // Build a cel once from the horizontal staff in combo_10. In this
        // drawing neither the hat nor the hair overlaps the knuckles or star.
        (Sprite upper, Sprite behind) DrawArms(PlayerRunPose key, bool jumping, ArmLayer layer)
        {
            var mask = new Mask(staff);
            // Run and combo textures use different pivots.
            var origin = new Vector2Int(39, 24);
            Sprite behind = null;
            if (layer != ArmLayer.Run)
            {
                Sleeve(key.FarShoulder, key.Far, true);
                // The fingers slip behind the shaft first, then the sleeve
                // passes behind the coat until it clears the running silhouette.
                if (layer != ArmLayer.Front) Fist(key.Far, true);
                if (layer == ArmLayer.Behind)
                {
                    behind = mask.Build();
                    mask = new Mask(staff);
                }
                Sleeve(key.NearShoulder, key.Near, false);
            }

            // The staff is rigid. Only the exposed length vanishes on release.
            // Pivot its disappearing end on the hand that still carries it.
            Vector2Int grip = origin + key.grip;
            float angle = key.angle - 4;
            float scale = key.reach * .01f;
            // Only x >= 141 is bare wood/metal. Draw a separate wrapped
            // handle below it so the second fist never gets baked into the rod.
            Vector2 axis = key.Axis;
            Vector2 pivot = key.farHolds ? origin + key.Far : grip;
            Vector2 end = pivot + axis * ((key.farHolds ? 6 : 20) * scale);
            Vector2 start = key.farHolds ? pivot - axis * (14 * scale) : pivot;
            if (layer == ArmLayer.Run) start += axis * 3;
            mask.Handle(start, end + axis * 2, axis, scale);
            mask.Staff(105, 123, 141, 183, 141, 183, 141, 112, scale, angle,
                Mathf.RoundToInt(end.x) - 141, Mathf.RoundToInt(end.y) - 112);

            // The airborne drawings keep their original grip.
            void Fist(Vector2Int hand, bool far)
            {
                if (!jumping)
                {
                    RunHand(mask, key, origin + hand, far);
                    return;
                }
                var delta = origin + hand - (far ? new Vector2Int(135, 111) : new Vector2Int(121, 110));
                if (far)
                {
                    mask.Staff(106, 108, 133, 138, 131, 140, 0, 0, 1, 0, delta.x, delta.y);
                    mask.Staff(108, 114, 131, 140, 131, 139, 0, 0, 1, 0, delta.x, delta.y);
                    mask.Staff(114, 116, 131, 139, 134, 137, 0, 0, 1, 0, delta.x, delta.y);
                }
                else
                {
                    mask.Staff(106, 109, 120, 124, 116, 126, 0, 0, 1, 0, delta.x, delta.y);
                    mask.Staff(109, 113, 116, 126, 117, 125, 0, 0, 1, 0, delta.x, delta.y);
                    mask.Staff(113, 115, 117, 125, 120, 123, 0, 0, 1, 0, delta.x, delta.y);
                }
            }
            if (layer == ArmLayer.Front) Fist(key.Far, true);
            if (layer != ArmLayer.Run) Fist(key.Near, false);
            return (mask.Build(), behind);

            void Sleeve(Vector2 shoulder, Vector2 wrist, bool far)
            {
                Vector2 elbow = key.Elbow(far);
                Vector2 forearm = (wrist - elbow).normalized;

                float Distance(Vector2 p)
                {
                    float Segment(Vector2 a, Vector2 b)
                    {
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1, ab.sqrMagnitude));
                        return (p - a - ab * t).sqrMagnitude;
                    }
                    return Mathf.Min(Segment(shoulder, elbow), Segment(elbow, wrist));
                }

                // One-pixel ink, shaded underside and a slightly lighter upper
                // edge. Each run of colour uses a single opaque source texel.
                var min = Vector2Int.FloorToInt(Vector2.Min(shoulder, Vector2.Min(elbow, wrist)));
                var max = Vector2Int.CeilToInt(Vector2.Max(shoulder, Vector2.Max(elbow, wrist)));
                for (int y = min.y - 6; y <= max.y + 6; y++)
                {
                    int start = min.x - 6, color = 0;
                    for (int x = start; x <= max.x + 7; x++)
                    {
                        var p = new Vector2(x, y);
                        float d = Distance(p);
                        float edge = far ? 24 : 30;
                        float inner = edge - 12;
                        int next = d > edge ? 0 : d > inner ? 1 :
                            Distance(p + Vector2.up) > inner || far && d > 7 ? 2 :
                            !far && Distance(p + Vector2.down) > inner ? 4 : 3;
                        // A folded cuff turns with the forearm, just behind the thumb.
                        if (!jumping && next > 1)
                        {
                            float along = Vector2.Dot(wrist - p, forearm);
                            if (along >= 4 && along < 7 && (p - wrist).sqrMagnitude <= 62)
                                next = along >= 6 ? 2 : 4;
                        }
                        // Both sleeves emerge from below the triangular cape.
                        // Keep its piping over the shoulder, but let a raised
                        // forearm pass in front of the collar.
                        int hem = x < 55 ? 85 : 85 - (x - 55) / 2;
                        if (x >= 44 && x <= 65 && y < hem &&
                            (p - shoulder).sqrMagnitude <= (p - wrist).sqrMagnitude) next = 0;
                        if (far && wrist.x > 80 && x < 77 && y < 86 && y >= 76) next = 0;
                        if (next == color) continue;
                        if (color != 0)
                        {
                            var sample = color switch
                            {
                                1 => new Vector2Int(144, 115),
                                2 => new Vector2Int(110, 97),
                                4 => new Vector2Int(113, 99),
                                _ => new Vector2Int(108, 118)
                            };
                            mask.Span(start + origin.x, x + origin.x, y + origin.y, sample);
                        }
                        start = x;
                        color = next;
                    }
                }
            }
        }

        // Sprite geometry clips the original artwork without readback or per-frame texture copies.
        internal sealed class Mask
        {
            readonly Sprite source;
            readonly List<Vector2> vertices = new();
            readonly List<Vector2> offsets = new();
            readonly List<ushort> triangles = new();

            readonly Vector2Int chest;
            readonly int rise, drag;
            public Mask(Sprite source, Vector2Int chest = default, int rise = 0, int drag = 0)
            {
                this.source = source;
                this.chest = chest;
                this.rise = rise;
                this.drag = drag;
            }

            public void Span(int left, int right, int y, Vector2Int sample)
            {
                var a = new Vector2(left - sample.x, sample.y - y);
                var b = new Vector2(right - sample.x - 1, sample.y - y);
                Quad(sample.y, sample.y + 1, sample.x, sample.x + 1, sample.x, sample.x + 1, a, b, b, a);
            }

            public void Handle(Vector2 start, Vector2 end, Vector2 axis, float scale)
            {
                // Stroke the centre line with the palette of the original staff.
                var normal = new Vector2(-axis.y, axis.x) * Mathf.Max(.4f, scale);
                Strip(-2.7f, 2.7f, 144, 115);
                Strip(-1.6f, 1.4f, 126, 112);
                Strip(-1.6f, -.5f, 117, 108);
                void Strip(float low, float high, int x, int y)
                {
                    Vector2 Shift(Vector2 p, int u, int v) => new(p.x - u, v - p.y);
                    Quad(y, y + 1, x, x + 1, x, x + 1,
                        Shift(start + normal * low, x, y), Shift(end + normal * low, x + 1, y),
                        Shift(end + normal * high, x + 1, y + 1), Shift(start + normal * high, x, y + 1));
                }
            }

            public void Staff(int top, int bottom, int left, int right, int endLeft, int endRight,
                int pivotX, int pivotY, float scale, float angle = 0, int dx = 0, int dy = 0)
            {
                float cos = Mathf.Cos(angle * Mathf.Deg2Rad) * scale;
                float sin = Mathf.Sin(angle * Mathf.Deg2Rad) * scale;
                Vector2 Delta(int x, int y)
                {
                    x -= pivotX;
                    y -= pivotY;
                    return new Vector2(dx + (cos - 1) * x - sin * y, -dy - sin * x - (cos - 1) * y);
                }
                Quad(top, bottom, left, right, endLeft, endRight, Delta(left, top), Delta(right, top),
                    Delta(endRight, bottom), Delta(endLeft, bottom));
            }

            public void Patch(int top, int bottom, int left, int right, int dx)
            {
                var shift = new Vector2(dx, 0);
                Quad(top, bottom, left - dx, right - dx, left - dx, right - dx, shift, shift, shift, shift);
            }

            public void Band(int top, int bottom, int left, int right, int endLeft, int endRight)
            {
                Quad(top, bottom, left, right, endLeft, endRight, default, default, default, default);
            }

            void Quad(int top, int bottom, int left, int right, int endLeft, int endRight,
                Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                // All three meshes share the same shoulder and hip lines.
                // Move the head as one intact cel. Only the cloth between
                // these lines takes up the turn. The hem and boots stay put.
                if (chest != default || drag != 0)
                {
                    const int brim = 36, shoulder = 82, hip = 100;
                    int seam = (drag != 0 && top + rise < brim ? brim : top + rise < shoulder ? shoulder : hip) - rise;
                    if (top < seam && bottom > seam)
                    {
                        float t = (seam - top) / (float)(bottom - top);
                        int l = Mathf.RoundToInt(Mathf.Lerp(left, endLeft, t));
                        int r = Mathf.RoundToInt(Mathf.Lerp(right, endRight, t));
                        var u = Vector2.Lerp(a, d, t);
                        var v = Vector2.Lerp(b, c, t);
                        Quad(top, seam, left, right, l, r, a, b, v, u);
                        Quad(seam, bottom, l, r, endLeft, endRight, u, v, c, d);
                        return;
                    }
                    var travel = new Vector2(chest.x, -chest.y);
                    Vector2 first = travel * Mathf.InverseLerp(hip, shoulder, top + rise);
                    Vector2 last = travel * Mathf.InverseLerp(hip, shoulder, bottom + rise);
                    if (top + rise < brim)
                    {
                        first.x += drag * Mathf.InverseLerp(brim, 0, top + rise);
                        last.x += drag * Mathf.InverseLerp(brim, 0, bottom + rise);
                    }
                    a += first; b += first; c += last; d += last;
                }
                offsets.Add(a);
                offsets.Add(b);
                offsets.Add(c);
                offsets.Add(d);
                int i = vertices.Count;
                float height = source.rect.height;
                vertices.Add(new Vector2(left, height - top));
                vertices.Add(new Vector2(right, height - top));
                vertices.Add(new Vector2(endRight, height - bottom));
                vertices.Add(new Vector2(endLeft, height - bottom));
                triangles.Add((ushort)i);
                triangles.Add((ushort)(i + 1));
                triangles.Add((ushort)(i + 2));
                triangles.Add((ushort)i);
                triangles.Add((ushort)(i + 2));
                triangles.Add((ushort)(i + 3));
            }

            public Sprite Build()
            {
                var sprite = Sprite.Create(source.texture, source.rect, source.pivot / source.rect.size,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                var position = new NativeArray<Vector3>(vertices.Count, Allocator.Temp);
                var uv = new NativeArray<Vector2>(vertices.Count, Allocator.Temp);
                using var indices = new NativeArray<ushort>(triangles.ToArray(), Allocator.Temp);
                for (int i = 0; i < vertices.Count; i++)
                {
                    position[i] = (vertices[i] + offsets[i] - source.pivot) / source.pixelsPerUnit;
                    uv[i] = vertices[i] / source.rect.size;
                }
                sprite.SetVertexCount(vertices.Count);
                sprite.SetVertexAttribute(VertexAttribute.Position, position);
                sprite.SetVertexAttribute(VertexAttribute.TexCoord0, uv);
                sprite.SetIndices(indices);
                position.Dispose();
                uv.Dispose();
                return sprite;
            }
        }
    }
}
