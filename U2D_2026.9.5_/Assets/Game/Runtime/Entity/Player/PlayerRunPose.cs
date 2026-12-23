using UnityEngine;
using Motion = LittleWitch.Game.Entity.Player.PlayerRunAttack.Motion;

namespace LittleWitch.Game.Entity.Player
{
    // Coordinates in the original 152x144 Run cels before vertical stride bob.
    // The near hand owns the butt of the staff. The far hand holds it 14 px
    // further along its axis. Neither wrist changes places during a swing.
    internal readonly struct PlayerRunPose : System.IEquatable<PlayerRunPose>
    {
        public readonly Vector2Int grip;
        public readonly int angle, reach;
        public readonly Vector2Int freeHand;
        readonly Vector2Int nearElbow;
        public readonly bool loose, farHolds;

        internal PlayerRunPose(int x, int y, int angle, int reach = 100,
            Vector2Int freeHand = default, bool farHolds = false, Vector2Int nearElbow = default)
        {
            grip = new Vector2Int(x, y);
            this.angle = angle;
            this.reach = reach;
            this.freeHand = freeHand;
            this.nearElbow = nearElbow;
            this.farHolds = farHolds;
            loose = freeHand != default;
        }

        public bool Equals(PlayerRunPose other) => grip == other.grip &&
            angle == other.angle && reach == other.reach && freeHand == other.freeHand &&
            nearElbow == other.nearElbow && farHolds == other.farHolds;

        public override bool Equals(object obj) => obj is PlayerRunPose other && Equals(other);
        public override int GetHashCode() => System.HashCode.Combine(grip, angle, reach, freeHand, farHolds, nearElbow);

        public Vector2 Axis => new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        public Vector2Int Near => farHolds ? freeHand : grip;
        public Vector2Int Far => loose && !farHolds ? freeHand : grip + Vector2Int.RoundToInt(Axis * 14);
        // When the staff rises, the front shoulder rolls across the chest.
        // Keep the shoulder under the cape while the elbow leads the wrist.
        public Vector2Int NearShoulder
        {
            get
            {
                int turn = Mathf.Clamp(Near.x - 64, 0, 22);
                int lift = Mathf.Clamp((76 - Near.y) / 2, 0, 5);
                return new(52 + Mathf.Min(11, turn / 2 + lift), 84 - turn / 4 - lift / 2);
            }
        }
        public Vector2Int FarShoulder
        {
            get
            {
                int pull = Mathf.Clamp((72 - Far.x) / 3, 0, 7);
                return new(71 + Mathf.Clamp((Far.x - 84) / 4, 0, 4) - pull, 81 + pull / 2 - Mathf.Clamp((70 - Far.y) / 4, 0, 3));
            }
        }

        public Vector2Int Elbow(bool far)
        {
            // In profile the two wrists cross the elbow at the bottom of
            // both arcs. Pose these turns by hand so the cuffs read separately.
            if (!far && nearElbow != default) return nearElbow;
            var shoulder = far ? FarShoulder : NearShoulder;
            var wrist = far ? Far : Near;
            Vector2 v = wrist - shoulder;
            // Project the bend perpendicular to the arm's line of reach.
            // This keeps the two halves of each sleeve the same length when
            // the palms pass close to the chest, even at the overhead reversal.
            var normal = new Vector2(-v.y, v.x).normalized;
            if (far) normal *= v.y <= -14 ? 1f : Mathf.Clamp((v.x - 6) / 5f, -1, 1);
            float limit = Mathf.Sqrt(Mathf.Max(0, 13f * 13f - v.sqrMagnitude * .25f));
            // Fold the elbow into the sleeve instead of stretching it toward the grip.
            float bend = far ? 5 : Mathf.Lerp(9, 5, Mathf.Clamp01((v.magnitude - 16) / 9));
            // Relax the near elbow as it returns underneath the cape. At
            // the low passing position allow the wrist to turn across the cuff.
            if (!far && v.x < 0) bend = Mathf.Lerp(9, 2, Mathf.Clamp01(-v.x / 13));
            if (!far && v.y < -5 && v.x < 18) bend = Mathf.Min(bend, 7);
            var elbow = v * .5f + normal * Mathf.Min(bend, limit);
            return shoulder + Vector2Int.RoundToInt(elbow);
        }

        // Palm positions traced from run_00 through run_08, mirrored in time
        // for the second half-stride. The far hand tucks behind the chest.
        static readonly Vector2Int[] NearRun =
        {
            new(38,92), new(39,93), new(42,95), new(47,98), new(54,100),
            new(60,98), new(66,94), new(70,91), new(72,89)
        };
        static readonly Vector2Int[] FarRun =
        {
            new(94,89), new(93,90), new(88,93), new(82,96), new(76,97),
            new(72,96), new(69,94), new(67,92), new(66,91)
        };

        // The hand follows the chest, but the tip must clear the floor at
        // the lowest point of each swing. Share the same bob as the run mask.
        internal static int Rise(int step) => (step % 8) switch
        {
            1 => -2, 2 => -3, 3 => -1, 4 => 1, 5 or 7 => 2, 6 => 3, _ => 0
        };

        // The two wrists meet below the cape. The supporting hand travels
        // *under* the grip, so its x coordinate can change sides continuously.
        static PlayerRunPose Catch(Vector2Int near, Vector2Int far, Motion motion)
        {
            var (t, angle, length) = motion switch
            {
                Motion.Spark => (.16f, 74, 29),
                Motion.Short => (.42f, 90, 57),
                _ => (.74f, 112, 87)
            };
            var hand = Blend(near, new(65, 85), t);
            var support = Blend(far, new(58, 102), t);
            PassUnder(hand, ref support);
            return new(hand.x, hand.y, angle, length, support);
        }

        static Vector2Int Blend(Vector2Int a, Vector2Int b, float t) =>
            Vector2Int.RoundToInt(Vector2.Lerp(a, b, t));

        static void PassUnder(Vector2Int hand, ref Vector2Int support)
        {
            int dx = Mathf.Abs(hand.x - support.x);
            if (dx < 10)
                support.y = Mathf.Max(support.y, hand.y + Mathf.CeilToInt(Mathf.Sqrt(100 - dx * dx)));
        }

        // Keep the two exits distinct. A single upward cut finishes in
        // the forward hand. A downward cut carries through in the near one.
        static PlayerRunPose Recover(int frame, Motion motion, Vector2Int near, Vector2Int far, bool late)
        {
            if (frame <= 33)
            {
                var (t, angle, length) = frame switch
                {
                    31 => late ? (.18f, 146, 100) : (.08f, 143, 100),
                    32 => late ? (.39f, 137, 93) : (.28f, 144, 98),
                    _ when motion == Motion.Short => late ? (.79f, 114, 52) : (.65f, 121, 69),
                    _ when motion == Motion.Spark => late ? (1f, 106, 22) : (.91f, 109, 36),
                    _ => (.52f, 129, 83)
                };
                var hand = Blend(new(60, 88), near, t);
                // Let the fingers uncurl behind the shaft before falling away.
                if (frame == 31 && !late) return new(hand.x, hand.y, angle, length, new(49, 96));
                var support = Blend(new(49, 98), far, t);
                support.y += Mathf.RoundToInt(7 * 4 * t * (1 - t));
                PassUnder(hand, ref support);
                return new(hand.x, hand.y, angle, length, support);
            }
            var (progress, tilt, reach) = (frame, motion) switch
            {
                (34, Motion.Loosen) => (.08f, -53, 100),
                (34, Motion.Release) => (.23f, -49, 100),
                (34, _) => (.44f, -43, 98),
                (35, Motion.Short) => (.83f, -30, 62),
                (35, Motion.Spark) => (.96f, -27, 30),
                _ => (.65f, -36, 86)
            };
            var free = Blend(new(75, 91), near, progress);
            free.y += Mathf.RoundToInt(3 * 4 * progress * (1 - progress));
            var palm = Blend(new(83, 80), far, progress);
            // The far fist tucks into the coat as the original arms cross.
            palm.x = Mathf.Max(palm.x, free.x + Mathf.CeilToInt(Mathf.Sqrt(
                Mathf.Max(0, 100 - (palm.y - free.y) * (palm.y - free.y)))));
            float a = tilt * Mathf.Deg2Rad;
            var butt = palm - Vector2Int.RoundToInt(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 14);
            return new(butt.x, butt.y, tilt, reach, free, true);
        }

        // Local pixels, y down. The chest starts turning before the grip
        // unwinds and checks its travel before the end of the staff catches up.
        internal static Vector2Int Chest(int frame, Motion motion, float progress)
        {
            if (motion == Motion.Across) return new(0, -1);
            if (motion == Motion.Raise) return new(-2, -3);
            if (motion == Motion.Strike) return new(0, -3);
            if (frame == 1 && motion != Motion.Original) return default;
            if (frame == 16) return progress < .5f ? new(1, 0) : default;
            static Vector2Int AtKey(int f) => f switch
            {
                1 => new(-1, 0), 2 => new(-2, 1), 3 => new(-3, 2),
                4 => new(-4, 2), 5 => new(-3, 2), 6 => new(-2, 1),
                7 => new(-1, 0), 8 => new(1, 0), 9 => new(3, -1),
                10 => new(5, -1), 11 => new(5, -2), 12 => new(4, -2),
                13 => new(3, -2), 14 => new(2, -1), 15 => new(1, -1),
                17 => new(-2, -2), 18 or 19 or 20 => new(-3, -3),
                21 or 22 => new(-2, -3), 23 => new(2, -2), 24 => new(5, 0),
                25 => new(6, 2), 26 => new(6, 3), 27 => new(5, 2),
                28 => new(4, 1), 29 => new(2, 0), 30 => new(0, 0),
                31 => new(-1, 1), 32 => new(-1, 0),
                _ => default
            };
            return progress > 0 ? Blend(AtKey(frame), AtKey(frame + 1), progress) : AtKey(frame);
        }

        // The soft crown trails the change in direction, swings past
        // neutral once, then settles. The brim stays attached to the face.
        internal static int HatDrag(int frame, Motion motion) => motion switch
        {
            Motion.Across => 3,
            Motion.Raise => 0,
            Motion.Strike => -2,
            _ => frame switch
            {
                2 or 3 => 2, 4 => 1, 6 => -2, 7 => -3,
                8 or 9 => -5, 10 => -4, 11 => -2,
                13 => 2, 14 or 15 => 3, 16 => 1,
                17 => 3, 20 => 1, 22 => -1,
                23 => -4, 24 => -5, 25 => -4, 26 => -2,
                27 => 2, 28 or 29 => 3, 30 => 2, 31 => 1,
                _ => 0
            }
        };

        public static PlayerRunPose At(int frame, Motion motion, int step, float progress = 0)
        {
            // With no second input, let the raised wrist roll out over
            // the remaining link window instead of holding a frozen cel.
            if (frame == 16 && progress > 0)
                return progress switch
                {
                    < .4f => new(81, 80, -80, nearElbow: new(69, 87)),
                    < .7f => new(79, 83, -73, nearElbow: new(67, 89)),
                    < .9f => new(77, 87, -64, nearElbow: new(65, 92)),
                    _ => new(75, 91, -55, nearElbow: new(62, 94))
                };
            var from = Key(frame, motion, step, progress > 0);
            if (progress == 0 || frame >= 31) return from;
            var to = Key(frame + 1, motion, step);
            // Interpolate the grip and the rotation, never the two wrists
            // independently. The second hand stays on the same wrap.
            var hand = Blend(from.grip, to.grip, progress);
            int degrees = Mathf.RoundToInt(Mathf.Lerp(from.angle, to.angle, progress));
            return new(hand.x, hand.y, degrees,
                nearElbow: Blend(from.Elbow(false), to.Elbow(false), progress));
        }

        static PlayerRunPose Key(int frame, Motion motion, int step, bool late = false)
        {
            int phase = Mathf.Min(step, 16 - step);
            Vector2Int near = NearRun[phase], far = FarRun[phase];
            if (motion == Motion.Carry)
                return frame == 31 ? new(60, 88, 141) : new(62, 89, 140);
            if (frame == 1) return Catch(near, far, motion);
            if (frame >= 31) return Recover(frame, motion, near, far, late);

            // A running cut starts where the upswing ends. Cock the wrist
            // beside the brim and send the elbow forward before the tip drops.
            if (motion == Motion.Across) return new(84, 75, -84, nearElbow: new(72, 81));
            if (motion == Motion.Raise) return new(85, 72, -91, nearElbow: new(73, 77));
            if (motion == Motion.Strike) return new(85, 72, -87, nearElbow: new(74, 77));

            // Ease into and out of the low point over three drawings. Keeping
            // only the vertical key above the floor puts a kink in both arcs.
            int low = Mathf.Min(80, 77 + Rise(step));
            return frame switch
            {
                2 => new(64, 89, 138),
                3 => new(62, 92, 160),
                4 => new(60, 94, 174),
                5 => new(60, 93, 172),
                6 => new(60, 89, 155, nearElbow: new(50, 94)),
                7 => new(61, low + 5, 132, nearElbow: new(52, low + 15)),
                8 => new(64, low + 1, 104, nearElbow: new(55, low + 11)),
                9 => new(69, 79, 64, nearElbow: new(60, 89)),
                10 => new(75, 81, 12, nearElbow: new(65, 89)),
                11 => new(82, 81, -32, nearElbow: new(71, 88)),
                12 => new(86, 78, -60, nearElbow: new(74, 84)),
                13 => new(86, 76, -72, nearElbow: new(74, 82)),
                14 => new(85, 76, -77, nearElbow: new(73, 82)),
                15 => new(84, 77, -80, nearElbow: new(72, 83)),
                16 => new(83, 78, -82, nearElbow: new(71, 85)),
                17 => new(84, 73, -87, nearElbow: new(72, 79)),
                18 or 19 or 20 => new(84, 72, -90, nearElbow: new(72, 77)),
                21 or 22 => new(85, 72, -91, nearElbow: new(73, 77)),
                23 => new(85, 74, -75, nearElbow: new(74, 80)),
                24 => new(85, 79, -39, nearElbow: new(73, 85)),
                25 => new(79, 85, 6, nearElbow: new(67, 91)),
                26 => new(78, 86, 42, nearElbow: new(66, 91)),
                27 => new(75, low + 4, 59, nearElbow: new(65, low + 12)),
                28 => new(71, low, 77, nearElbow: new(62, low + 10)),
                29 => new(66, low + 1, 101, nearElbow: new(58, low + 10)),
                _ => new(61, 85, 126, nearElbow: new(52, 93))
            };
        }

        // The jump cels have their own resting palms. Blend from those,
        // never from an arbitrary point in the run cycle.
        internal static PlayerRunPose FromHands(int frame, Motion motion, Vector2Int near, Vector2Int far,
            int inset = 0, bool airborne = false, int drop = 0)
        {
            // Bring the staff up from the actual running hand. The support
            // hand closes on the shaft just before the backswing.
            if (frame == 1 && motion != Motion.Original)
            {
                bool spark = motion == Motion.Spark;
                float t = spark ? .34f : .75f;
                var hand = Blend(near, new(66, 93), t);
                var support = Blend(far, new(56, 100), t);
                if (spark) support.x = Mathf.Max(support.x, hand.x + 10);
                else support = new Vector2Int(hand.x - 8, hand.y + 10);
                return new(hand.x, hand.y, spark ? 114 : 130, spark ? 26 : 61, support);
            }
            // Follow-through on the low cut: release the far hand first.
            if (frame == 33 && motion != Motion.Original)
            {
                bool spark = motion == Motion.Spark;
                var hand = Blend(new(60, 96), near, spark ? .84f : .48f);
                var support = Blend(new(52, 102), far, spark ? .76f : .35f);
                support.x = Mathf.Max(support.x, hand.x + 10);
                return new(hand.x, hand.y, spark ? 117 : 137,
                    spark ? 28 : 65, support);
            }
            // The single upswing ends high. Leave the staff in the far hand
            // while the near arm falls back into its current running arc.
            if (frame == 34)
            {
                if (motion == Motion.Loosen) return new(82 - inset, 88, -72, 100, new(76 - inset, 87), true);
                if (motion == Motion.Release) return new(81 - inset, 94, -66, 100, Blend(new(71 - inset, 93), near, .30f), true);
                return new(79 - inset / 2, 98, -59, 100, Blend(new(63, 98), near, .64f), true);
            }
            if (frame == 35)
            {
                float t = motion switch { Motion.Spark => .92f, Motion.Short => .65f, _ => .33f };
                var palm = Blend(new(86 - inset / 2, 90), far, t);
                palm.x = Mathf.Max(palm.x, near.x + 10);
                int angle = motion switch { Motion.Spark => -42, Motion.Short => -46, _ => -52 };
                var offset = Vector2Int.RoundToInt(new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad),
                    Mathf.Sin(angle * Mathf.Deg2Rad)) * 14);
                return new(palm.x - offset.x, palm.y - offset.y, angle,
                    motion switch { Motion.Spark => 27, Motion.Short => 62, _ => 100 },
                    Blend(new(57, 99), near, .64f + .36f * t), true);
            }

            // Coordinates are relative to the running cape. The jump cels
            // turn towards the viewer, so the grip comes in across the chest.
            // Move the staff and both hands together, preserving their spacing.
            int lift = airborne ? 4 : 0;
            // In the source art the star reaches 59 px below a vertical
            // grip. Allow one pixel of outline above the foot pivot at 138.
            int low = Mathf.Min(80 + lift, 77 - drop);
            if (motion == Motion.Across) return new(86 - inset, 80, -87);
            if (motion == Motion.Raise) return new(86 - inset, 73 + lift, -97);
            if (motion == Motion.Strike) return new(86 - inset, 76 + lift / 2, -91);
            return frame switch
            {
                1 => new(66, 93, 145),
                2 => new(64, 94, 164),
                3 => new(62, 95, 181),
                4 => new(60, 95, 184),
                5 => new(60, 94, 183),
                6 => new(60, 91, 163),
                7 => new(61, 86 + lift / 2, 129, nearElbow: new(52, 95)),
                8 => new(64 - inset / 2, low, 93, nearElbow: new(56, Mathf.Min(91, low + 11))),
                9 => new(69 - inset, 84 + lift / 2, 45, nearElbow: new(60 - inset / 2, 94)),
                10 => new(75 - inset, 86,   4),
                11 => new(82 - inset, 85, -34),
                12 => new(86 - inset, 81, -57),
                13 => new(86 - inset, 80, -65),
                14 => new(86 - inset, 80, -70),
                15 => new(86 - inset, 81, -74),
                16 => new(85 - inset, 83, -78),
                17 => new(86 - inset, 77 + lift / 2, -96),
                18 => new(87 - inset, 75 + lift, -97),
                19 => new(87 - inset, 74 + lift, -99),
                20 => new(87 - inset, 73 + lift, -100),
                21 => new(87 - inset, 73 + lift, -99),
                22 => new(87 - inset, 74 + lift, -98),
                23 => new(85 - inset, 78, -76),
                24 => new(82 - inset, 84, -32),
                25 => new(79 - inset, 85, 16),
                26 => new(75 - inset, 82, 48),
                27 => new(72 - inset, 79 + lift / 2, 63, nearElbow: new(64 - inset, 89)),
                28 => new(66 - inset / 2, low, 87, nearElbow: new(57, Mathf.Min(91, low + 10))),
                29 => new(62, Mathf.Min(84, 86 - drop), 120, nearElbow: new(54, 93)),
                30 => new(60, 88, 146),
                31 => new(60, 92, 157),
                32 => new(60, 94, 155),
                _ => new(60, 96, 149)
            };
        }
    }
}
