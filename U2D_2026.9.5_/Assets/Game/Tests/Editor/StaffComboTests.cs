using System;
using System.Collections.Generic;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class StaffComboTests
    {
        // WitchCombo.asset 的烘焙时序，原始 Timing.csv 还没有经过重定时。
        static readonly int[] Starts = { 0,14,23,37,51,70,80,90,100,118,136,155,173,200,244,276,298,
            320,338,355,390,407,423,440,458,475,501,536,554,580,602,625,655,678,700,724,748 };
        readonly List<bool> swings = new();
        StaffCombo combo;
        int dodges;

        [SetUp]
        public void SetUp()
        {
            swings.Clear();
            dodges = 0;
            combo = new StaffCombo(ms => Array.FindLastIndex(Starts, t => t <= ms),
                () => { ++dodges; return true; }, swings.Add);
            combo.Read(true, false);
        }

        void Advance(float seconds)
        {
            while (seconds > 0)
            {
                float step = Math.Min(seconds, StaffCombo.MaxStep);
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
            var combat = new MeleeCombat();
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
