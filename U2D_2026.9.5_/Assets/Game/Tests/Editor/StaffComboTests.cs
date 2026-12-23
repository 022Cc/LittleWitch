using System;
using System.Collections.Generic;
using NUnit.Framework;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Entity.Player;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class StaffComboTests
    {
        // PlayerComboAnimation.asset 的烘焙时序，原始 Timing.csv 还没有经过重定时。
        static readonly int[] Starts = { 0,14,23,37,51,70,80,90,100,118,136,155,173,200,244,276,298,
            320,338,355,390,407,423,440,458,475,501,536,554,580,602,625,655,678,700,724,748 };
        readonly List<bool> swings = new();
        PlayerCombo combo;
        int dodges;

        [SetUp]
        public void SetUp()
        {
            swings.Clear();
            dodges = 0;
            combo = new PlayerCombo(ms => Array.FindLastIndex(Starts, t => t <= ms),
                () => { ++dodges; return true; }, swings.Add);
            combo.Read(true, false);
        }

        void Advance(float seconds)
        {
            while (seconds > 0)
            {
                float step = Math.Min(seconds, PlayerCombo.MaxStep);
                combo.Advance(step);
                seconds -= step;
            }
        }

        [TestCase(30, 5, 1)]
        [TestCase(30, 11, 2)]
        [TestCase(60, 9, 0)]
        [TestCase(60, 10, 1)]
        [TestCase(60, 13, 1)]
        [TestCase(60, 14, 1)]
        [TestCase(60, 21, 1)]
        [TestCase(60, 22, 2)]
        [TestCase(120, 43, 1)]
        [TestCase(120, 44, 2)]
        public void PressAtRenderFrame(int fps, int frame, int result)
        {
            for (int i = 0; i < frame; ++i) Advance(1f / fps);
            combo.Read(true, false);
            if (frame * 60 < fps * 14) Assert.IsFalse(combo.Second);
            else if (result == 1) Assert.IsTrue(combo.Second);
            Advance(.1f);
            Assert.AreEqual(result == 1, combo.Second);
            Assert.AreEqual(result == 0 ? 1 : 2, swings.Count);
            if (result == 2) Assert.AreEqual(100, combo.Ms, .001);
        }

        [Test]
        public void RunningGripStaysConnectedAndArmsStayInReach()
        {
            for (int frame = 1; frame <= 35; frame++)
                Check(frame, PlayerRunAttack.Motion.Original);
            foreach (var frame in new[] { 1, 33, 35 })
            {
                Check(frame, PlayerRunAttack.Motion.Spark);
                Check(frame, PlayerRunAttack.Motion.Short);
            }
            Check(34, PlayerRunAttack.Motion.Loosen);
            Check(34, PlayerRunAttack.Motion.Release);
            Check(15, PlayerRunAttack.Motion.Across);
            Check(15, PlayerRunAttack.Motion.Raise);
            Check(15, PlayerRunAttack.Motion.Strike);

            static void Check(int frame, PlayerRunAttack.Motion motion)
            {
                for (int step = 0; step < 16; step++)
                {
                    CheckArm(PlayerRunPose.At(frame, motion, step), $"run {step}");
                    if (frame == 33 && motion is PlayerRunAttack.Motion.Short or PlayerRunAttack.Motion.Spark)
                        CheckArm(PlayerRunPose.At(frame, motion, step, .5f), $"run {step}, retract");
                    if (motion != PlayerRunAttack.Motion.Original) continue;
                    var previous = (frame, 0f);
                    for (int ms = Starts[frame]; ms < Starts[frame + 1]; ++ms)
                    {
                        var sample = PlayerRunAttack.ArmSample(frame, ms, Starts);
                        if (sample == previous) continue;
                        CheckArm(PlayerRunPose.At(sample.cel, motion, step, sample.progress), $"run {step}, {ms}ms");
                        previous = sample;
                    }
                }
                // jump_08 brings the grip furthest back. Exercise the other
                // offsets too, especially the transition into the downstroke.
                for (int inset = 0; inset <= 4; inset++)
                    CheckArm(PlayerRunPose.FromHands(frame, motion, new(40, 97), new(82, 91), inset, true),
                        $"jump inset {inset}");

                void CheckArm(PlayerRunPose pose, string sample)
                {
                    string key = $"frame {frame}, {motion}, {sample}";
                    // Coordinates in the unshifted 152 x 144 run cel. Arm
                    // lengths alone cannot catch both shoulders drifting
                    // off the cape together during a forward thrust.
                    var near = pose.NearShoulder;
                    var far = pose.FarShoulder;
                    Assert.IsTrue(near.x >= 48 && near.x <= 64 && near.y >= 77 && near.y <= 86,
                        $"Near shoulder outside cape: {key}");
                    Assert.IsTrue(far.x >= 64 && far.x <= 76 && far.y >= 77 && far.y <= 85,
                        $"Far shoulder outside cape: {key}");
                    // The clenched fists are 9 px wide, separated by 14 px on the staff.
                    var separation = pose.Far - pose.Near;
                    Assert.GreaterOrEqual(separation.magnitude, 10f, key);
                    if (!pose.loose)
                    {
                        Assert.Less((separation - 14 * pose.Axis).magnitude, .75f, key);
                        Assert.GreaterOrEqual(pose.Near.x, 60, key);
                    }
                    // Allow pixel rounding around the 13 px segment budget.
                    Assert.Less((pose.NearShoulder - pose.Elbow(false)).magnitude, 14f, key);
                    Assert.Less((pose.Near - pose.Elbow(false)).magnitude, 14f, key);
                    Assert.Less((pose.FarShoulder - pose.Elbow(true)).magnitude, 14f, key);
                    Assert.Less((pose.Far - pose.Elbow(true)).magnitude, 14f, key);
                }
            }
        }

        [Test]
        public void RunningCatchPassesUnderTheGripBeforeClosing()
        {
            for (int step = 0; step < 16; step++)
            {
                var spark = PlayerRunPose.At(1, PlayerRunAttack.Motion.Spark, step);
                var draw = PlayerRunPose.At(1, PlayerRunAttack.Motion.Short, step);
                var take = PlayerRunPose.At(1, PlayerRunAttack.Motion.Original, step);
                var locked = PlayerRunPose.At(2, PlayerRunAttack.Motion.Original, step);
                Assert.Greater(take.Far.y, take.Near.y);
                Assert.Less((draw.Far - spark.Far).magnitude, 14f);
                Assert.Less((take.Far - draw.Far).magnitude, 14f);
                Assert.Less((locked.Far - take.Far).magnitude, 14f);
                Assert.IsFalse(locked.loose);
            }
        }

        [Test]
        public void RunningCutLoadsBesideTheBrimWithoutReversingBehindTheHead()
        {
            StartDown();
            float lastTip = 0;
            for (int ms = 0; ms < 80; ms += 5)
            {
                var (frame, motion) = PlayerRunAttack.VisualKey(combo);
                var pose = PlayerRunPose.At(frame, motion, 10);
                var chest = PlayerRunPose.Chest(frame, motion, 0);
                float tip = chest.x + pose.Near.x + pose.Axis.x * 52;
                Assert.GreaterOrEqual(pose.Far.x, 84, $"Hand crossed face at {ms}ms");
                Assert.LessOrEqual(pose.Near.y, 76);
                Assert.IsFalse(pose.loose);
                if (ms > 0) Assert.Less(Math.Abs(tip - lastTip), 10f);
                lastTip = tip;
                Advance(.005f);
            }
        }

        [Test]
        public void RunningCutAcceleratesThroughImpactBeforeTheHandsRecover()
        {
            StartDown();
            Advance(.08f);
            int previous = -90;
            float peakSpeed = 0;
            for (int ms = 80; ms < 220; ms += 10)
            {
                int frame = combo.Frame;
                var (cel, t) = PlayerRunAttack.ArmSample(frame, combo.ClipMs, Starts);
                var pose = PlayerRunPose.At(cel, PlayerRunAttack.Motion.Original, 11, t);
                int delta = pose.angle - previous;
                Assert.GreaterOrEqual(delta, 0, $"Reversed at {ms} ms");
                Assert.LessOrEqual(delta, 35, $"Skipped impact at {ms} ms");
                if (ms <= 130) peakSpeed = Math.Max(peakSpeed, delta);
                if (ms >= 160) Assert.Less(delta, peakSpeed);
                previous = pose.angle;
                Advance(.01f);
            }
            Assert.Greater(previous, 85);
        }

        [Test]
        public void RunningCutClearsTheDiagonalWithoutPausingTheHitClock()
        {
            StartDown();
            Advance(.127f);
            // Sample the same 10 ms intervals as the run preview. The 24°
            // drawing leads straight into 46° while the hit clock stays on 25.
            int[] angles = { 24, 46, 59, 68, 77, 85 };
            int[] hitFrames = { 25, 25, 26, 26, 26, 27 };
            for (int i = 0; i < angles.Length; i++)
            {
                var (cel, t) = PlayerRunAttack.ArmSample(combo.Frame, combo.ClipMs, Starts);
                var pose = PlayerRunPose.At(cel, PlayerRunAttack.Motion.Original, 11, t);
                Assert.AreEqual(angles[i], pose.angle);
                Assert.IsTrue(combo.Active);
                Assert.AreEqual(hitFrames[i], combo.Frame);
                Advance(.01f);
            }
        }

        [Test]
        public void RunningDownstrokeKeepsTheStaffInTheNearHandThroughRecovery()
        {
            StartDown();
            Advance(.247f);
            var previous = PlayerRunPose.At(30, PlayerRunAttack.Motion.Original, 13, .5f);
            for (int i = 0; i < 9; ++i)
            {
                Advance(.01f);
                var (frame, motion) = PlayerRunAttack.VisualKey(combo);
                var (cel, t) = PlayerRunAttack.ArmSample(frame, combo.ClipMs, Starts);
                int step = i < 2 ? 13 : i < 6 ? 14 : 15;
                var pose = PlayerRunPose.At(cel, motion, step, t);
                Assert.IsFalse(combo.Active);
                Assert.IsTrue(pose.loose);
                Assert.IsFalse(pose.farHolds);
                Assert.LessOrEqual(pose.reach, previous.reach);
                Assert.Less((pose.Near - previous.Near).magnitude, 6f);
                Assert.AreNotEqual(previous, pose);
                previous = pose;
            }
            Advance(.01f);
            Assert.AreEqual(36, PlayerRunAttack.VisualKey(combo).frame);
        }

        [TestCase(10, 7)]
        [TestCase(12, 18)]
        [TestCase(25, 11)]
        public void GripMatchesTheStandingSwingRelativeToTheFace(int frame, int forward)
        {
            var run = PlayerRunPose.At(frame, PlayerRunAttack.Motion.Original, 7);
            Assert.AreEqual(forward, run.Near.x - 68);
            for (int inset = 0; inset <= 4; inset++)
            {
                var air = PlayerRunPose.FromHands(frame, PlayerRunAttack.Motion.Original,
                    new(40, 97), new(82, 91), inset, true);
                Assert.AreEqual(forward, air.Near.x - (68 - inset));
            }
        }

        [Test]
        public void RunningLinkShowsTheLoadAndReleaseAtEverySixtyHzPhase()
        {
            StartDown();
            const float tick = 1000f / 60;
            var poses = new List<(int frame, PlayerRunAttack.Motion motion)>();
            for (int i = 0; i < 5 * 60; i++)
            {
                poses.Add(PlayerRunAttack.VisualKey(combo));
                Advance(tick / 60000);
            }
            for (int phase = 0; phase < 60; phase++)
            {
                int seen = 0;
                for (int i = phase; i < poses.Count; i += 60)
                {
                    var (frame, motion) = poses[i];
                    if (seen == 0 && frame == 17) seen++;
                    else if (seen == 1 && frame == 20) seen++;
                    else if (seen == 2 && motion == PlayerRunAttack.Motion.Raise) seen++;
                }
                Assert.AreEqual(3, seen, $"Missed the turn at phase {phase}");
            }
        }

        [Test]
        public void RunningUppercutFollowsThroughDuringTheLinkWindow()
        {
            int lastAngle = -90, lastY = 0;
            foreach (int ms in new[] { 260, 280, 305, 330, 355 })
            {
                float t = PlayerRunAttack.ArmSample(16, ms, Starts).progress;
                var pose = PlayerRunPose.At(16, PlayerRunAttack.Motion.Original, 7, t);
                Assert.Greater(pose.Near.y, lastY);
                Assert.Greater(pose.angle, lastAngle);
                lastAngle = pose.angle;
                lastY = pose.Near.y;
            }
        }

        [Test]
        public void RunningLinkFinishesTheArcBeforeTheCut()
        {
            int previous = -1;
            for (int ms = 0; ms <= 460; ms++)
            {
                if (ms == 180) combo.Read(true, false);
                int pose = PlayerRunAttack.PoseFrame(combo, combo.Frame);
                if (combo.Active) Assert.AreEqual(combo.Frame, pose);
                if (pose != previous) Assert.AreEqual(previous + 1, pose, $"Pose skipped at {ms} ms");
                previous = pose;
                Advance(.001f);
            }
            Assert.IsTrue(combo.Second);
            Assert.GreaterOrEqual(previous, 29);
        }

        [TestCase(60)]
        [TestCase(100)]
        public void RunningLinkPreservesBothTransitionsAndHitPoses(int hz)
        {
            int crossings = 0;
            bool across = false;
            for (int i = 0; i < .59f * hz; i++)
            {
                if (i == hz / 5) combo.Read(true, false);
                var (frame, motion) = PlayerRunAttack.VisualKey(combo);
                if (combo.Active)
                {
                    Assert.AreEqual(combo.Frame, frame);
                    Assert.AreEqual(PlayerRunAttack.Motion.Original, motion);
                }
                bool now = PlayerRunAttack.Crossing(motion);
                if (now && !across) crossings++;
                across = now;
                Advance(1f / hz);
            }
            Assert.AreEqual(2, crossings);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BothRunningSwingsRetractTheStaffBeforeResumingRun(bool linked)
        {
            if (linked)
            {
                Advance(.18f);
                combo.Read(true, false);
                Advance(.35f);
            }
            else Advance(.26f);

            var keys = new List<PlayerRunAttack.Motion>();
            while (combo.Playing)
            {
                var motion = PlayerRunAttack.VisualKey(combo).motion;
                if (motion != PlayerRunAttack.Motion.Original &&
                    (keys.Count == 0 || keys[keys.Count - 1] != motion)) keys.Add(motion);
                Advance(.01f);
            }
            var expected = new List<PlayerRunAttack.Motion>();
            if (!linked)
            {
                expected.Add(PlayerRunAttack.Motion.Loosen);
                expected.Add(PlayerRunAttack.Motion.Release);
            }
            expected.Add(PlayerRunAttack.Motion.Short);
            expected.Add(PlayerRunAttack.Motion.Spark);
            CollectionAssert.AreEqual(expected, keys);
        }

        [Test]
        public void HoldWithoutFreshPressReturnsToIdle()
        {
            for (int i = 0; i < 24; i++)
            {
                combo.Read(false, false);
                Advance(1f / 60);
            }
            Assert.IsTrue(combo.Returning);
            Assert.AreEqual(34, combo.Frame);
            Advance(.057f);
            Assert.IsFalse(combo.Playing);
            Assert.AreEqual(1, swings.Count);
        }

        void StartDown()
        {
            Advance(.25f);
            combo.Read(true, false);
            Assert.IsTrue(combo.Second);
            Assert.AreEqual(17, combo.Frame);
        }

        [TestCase(109, false)]
        [TestCase(110, true)]
        [TestCase(269, true)]
        [TestCase(270, true)]
        [TestCase(359, true)]
        public void NextUppercutCancelsOnlyAllowedRecovery(int ms, bool linked)
        {
            StartDown();
            Advance(ms / 1000f);
            combo.Read(true, false);
            if (ms < 270)
            {
                Assert.IsTrue(combo.Second);
                Advance((270 - ms) / 1000f);
            }
            Assert.AreEqual(linked, !combo.Second);
            if (linked && ms <= 270) Assert.AreEqual(1, combo.Frame);
            Advance(.11f);
            Assert.AreEqual(linked ? 3 : 2, swings.Count);
        }

        [Test]
        public void BufferedThirdSwingKeepsBothWristsOnTheStaff()
        {
            StartDown();
            Advance(.18f);
            combo.Read(true, false);
            Advance(.08f);
            var down = Grip();
            Advance(.02f);
            Assert.IsFalse(combo.Second);
            var next = Grip();
            Assert.Less((down.Near - next.Near).magnitude, 4f);
            Assert.Less((down.Far - next.Far).magnitude, 4f);

            PlayerRunPose Grip()
            {
                var (frame, motion) = PlayerRunAttack.VisualKey(combo);
                Assert.AreEqual(PlayerRunAttack.Motion.Carry, motion);
                var pose = PlayerRunPose.At(frame, motion, 0);
                Assert.IsFalse(pose.loose);
                Assert.AreEqual(100, pose.reach);
                return pose;
            }
        }

        [Test]
        public void NoRepeatAfterFullDownstroke()
        {
            StartDown();
            Advance(.359f);
            Assert.AreEqual(36, combo.Frame);
            Advance(.001f);
            Assert.IsFalse(combo.Playing);
            combo.Read(true, false);
            Assert.AreEqual(0, combo.Frame);
        }

        [Test]
        public void ActiveFramesUseFootAnchorAndMirror()
        {
            Assert.AreEqual(.85f, combo.GroundSpeed);
            Advance(.1f);
            Assert.IsTrue(combo.LockFacing);
            Assert.AreEqual(.7f, combo.GroundSpeed);
            Assert.AreEqual(8, combo.Frame);
            Advance(.06f);
            var right = combo.Swing(new Vector2(3, 2), 1);
            var left = combo.Swing(new Vector2(3, 2), -1);
            Assert.AreEqual(11, combo.Frame);
            Assert.AreEqual(3 + 142f / 96, right.max.x, .0001);
            Assert.AreEqual(3 - 142f / 96, left.min.x, .0001);
            Assert.AreEqual(2 + 36f / 96, left.min.y, .0001);
            Advance(.04f);
            Assert.IsFalse(combo.LockFacing);
            Assert.AreEqual(1, combo.GroundSpeed);
            Advance(.05f);
            combo.Read(true, false);
            Assert.AreEqual(.75f, combo.GroundSpeed);
            Advance(.08f);
            Assert.IsTrue(combo.Active);
            Assert.AreEqual(.6f, combo.GroundSpeed);
            Advance(.04f);
            Assert.AreEqual(25, combo.Frame);
            Assert.AreEqual(128f / 96, combo.Swing(default, 1).size.x, .0001);
            Advance(.10f);
            Assert.IsFalse(combo.Active);
            Assert.AreEqual(1, combo.GroundSpeed);
        }

        [TestCase(false,119,false)]
        [TestCase(false,120,true)]
        [TestCase(true,139,false)]
        [TestCase(true,140,true)]
        public void DodgeWindow(bool down, int ms, bool allowed)
        {
            if (down) StartDown();
            Advance(ms / 1000f);
            combo.Read(false, true);
            Assert.AreEqual(0, dodges);
            Advance(((down ? 220 : 200) - ms) / 1000f);
            Assert.AreEqual(allowed ? 1 : 0, dodges);
            Assert.AreEqual(!allowed, combo.Playing);
        }

        [Test]
        public void StopHoldsFrameButCountsRemainderForInputAndDeduplicatesPerTarget()
        {
            var combat = new CombatMelee();
            var first = new MeleeCombatTests.Target(1);
            var other = new MeleeCombatTests.Target(2);
            combat.Bind(new IMeleeTarget[] { first, other });
            MeleeResult Sample() => combat.Resolve(combo.Attack(default, 1));
            Assert.IsFalse(Sample().Hit);
            Advance(.16f);
            Assert.IsTrue(Sample().Hit);
            Assert.IsFalse(Sample().Hit);
            Assert.AreEqual(1, first.Calls);
            Assert.AreEqual(1, other.Calls);
            combo.StopOnHit(false);
            combo.HoldRemainder(.006667f);
            combo.Read(true, false);
            combo.Advance(.04f);
            Assert.AreEqual(160, combo.Ms);
            Assert.IsFalse(Sample().Hit);
            Assert.AreEqual(.035f, combo.StopLeft);
            Assert.AreEqual(0, combo.TickStop(.02f));
            Advance(combo.TickStop(.016f));
            Assert.AreEqual(166.667, combo.Ms, .001);
            Advance(.16f);
            Assert.IsTrue(combo.Second);
            Assert.IsTrue(Sample().Hit);
            Assert.AreEqual(2, first.Calls);
            Assert.IsTrue(first.Last.Heavy);
            combo.StopOnHit(false);
            Assert.AreEqual(.045f, combo.StopLeft);
            combo.StopOnHit(true);
            Assert.AreEqual(.08f, combo.StopLeft);
            combo.Cancel();
            Assert.IsFalse(combo.Stopped);
            Assert.IsFalse(combo.Playing);
            Assert.IsFalse(Sample().Hit);
        }
    }
}
