using System;
using NUnit.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Tests
{
    public class ConfigPlayerTests
    {
        [Test]
        public void DefaultsPreserveExistingTuning()
        {
            var v = ConfigPlayer.Values.Validate(ConfigPlayer.Values.Defaults);
            Assert.AreEqual(5, v.MaxHealth);
            Assert.AreEqual(3f, v.MaxMana);
            Assert.AreEqual(4.8f, v.RunSpeed);
            Assert.AreEqual(0.06f, v.StartTime);
            Assert.AreEqual(0.04f, v.StopTime);
            Assert.AreEqual(0.06f, v.ReverseTime);
            Assert.AreEqual(1.35f, v.JumpHeight);
            Assert.AreEqual(0.6f, v.ShortHeight);
            Assert.AreEqual(0.35f, v.ApexTime);
            Assert.AreEqual(0.08f, v.CoyoteTime);
            Assert.AreEqual(0.1f, v.JumpBuffer);
            Assert.AreEqual(0.8f, v.WallSlideSpeed);
            Assert.AreEqual(5.5f, v.WallJumpPushSpeed);
            Assert.AreEqual(1.15f, v.WallJumpHeight);
            Assert.AreEqual(0.12f, v.WallBrakeTime);
            Assert.AreEqual(13.5f, v.DodgeSpeed);
            Assert.AreEqual(6, v.DodgeCruiseSteps);
            Assert.AreEqual(5, v.DodgeBrakeSteps);
            Assert.AreEqual(0.19f, v.DodgeProtection);
            Assert.AreEqual(0.48f, v.DodgeCooldown);
            Assert.AreEqual(13f, v.SlamSpeed);
            Assert.AreEqual(0.12f, v.SlamRecovery);
        }

        [Test]
        public void CustomCapsDoNotChangeUnlocksOrSharePracticeVitals()
        {
            var v = ConfigPlayer.Values.Defaults;
            v.MaxHealth = 99;
            v.MaxMana = 6.5f;
            var session = new CoreSession(v);
            var practice = new PlayerVitals(new ModelPlayer(v), practice: true);
            v.MaxHealth = 2;
            Assert.AreEqual(99, session.Player.MaxHealth);
            Assert.AreEqual(99, session.Vitals.Health);
            Assert.IsFalse(session.Player.Dash || session.Player.WallJump || session.Player.RangedCompanion);
            session.Player.LearnDash();
            Assert.IsTrue(session.Player.Dash);
            Assert.IsFalse(session.Player.WallJump || session.Player.RangedCompanion);
            session.Vitals.TakeHit();
            Assert.IsFalse(session.Vitals.TryCast());
            Assert.AreEqual(98, session.Vitals.Health);
            Assert.AreEqual(99, practice.Health);
            Assert.IsTrue(practice.TryCast());
            Assert.AreEqual(5.5f, practice.Mana);
            Assert.AreEqual(6.5f, session.Vitals.Mana);
            practice.RecoverMana(10);
            Assert.AreEqual(6.5f, practice.Mana);
            session.Reset();
            Assert.AreEqual(99, session.Vitals.Health);
            Assert.IsFalse(session.Player.Dash);
        }

        [Test]
        public void ValidationBoundsDivisorsStepsAndNonFiniteValuesWithoutChangingSource()
        {
            var source = new ConfigPlayer.Values
            {
                MaxHealth = int.MaxValue, MaxMana = float.NaN,
                RunSpeed = float.PositiveInfinity, ShortHeight = 3, JumpHeight = 1,
                ApexTime = -1, JumpBuffer = -1, DodgeProtection = -1,
                DodgeBrakeSteps = int.MinValue, DodgeCruiseSteps = int.MaxValue,
                SlamRecovery = float.NegativeInfinity
            };
            var safe = ConfigPlayer.Values.Validate(source);
            Assert.AreEqual(int.MaxValue, source.MaxHealth);
            Assert.AreEqual(99, safe.MaxHealth);
            Assert.AreEqual(3f, safe.MaxMana);
            Assert.AreEqual(4.8f, safe.RunSpeed);
            Assert.AreEqual(1f, safe.ShortHeight);
            Assert.AreEqual(0f, safe.JumpBuffer);
            Assert.AreEqual(0f, safe.DodgeProtection);
            Assert.AreEqual(1, safe.DodgeBrakeSteps);
            Assert.AreEqual(100, safe.DodgeCruiseSteps);
            Assert.AreEqual(.12f, safe.SlamRecovery);
            Assert.IsTrue(safe.StartTime > 0 && safe.StopTime > 0 && safe.ReverseTime > 0 &&
                safe.ApexTime > 0 && safe.WallBrakeTime > 0 && safe.DodgeCooldown > 0);
            Assert.AreEqual(1, ConfigPlayer.Values.Validate(default).MaxHealth);
        }

        [Test]
        public void DefaultVerticalStepsMatchOriginalConstantsExactly()
        {
            const float oldHeight = 1.35f * H;
            const float oldGravity = 2f * oldHeight / (.35f * .35f);
            const float oldSpeed = oldGravity * .35f;
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            foreach (float dt in new[] { .02f, 1f / 60 })
            {
                float expected = oldSpeed - oldGravity * dt * .5f;
                float actual = jump.Vertical(0, 0, true, true, true, dt);
                Assert.AreEqual(expected, actual);
                for (int i = 0; i < 40; i++)
                {
                    expected -= oldGravity * dt;
                    actual = jump.Vertical(0, actual, false, false, true, dt);
                    Assert.AreEqual(expected, actual, "step " + i);
                }
            }
        }

        [TestCase(1.35f, .6f, .35f)]
        [TestCase(2f, .4f, .5f)]
        public void JumpUsesConfiguredHeightAndTime(float height, float shortHeight, float apex)
        {
            var v = ConfigPlayer.Values.Defaults;
            v.JumpHeight = height;
            v.ShortHeight = shortHeight;
            v.ApexTime = apex;
            var jump = new PlayerJump(v);
            // 取能落在顶点的采样间隔，直接验证累计位移与到顶时刻。
            const float dt = .01f;
            float speed = 0, y = 0;
            for (int i = 0; i < (int)Math.Round(apex / dt); i++)
            {
                speed = jump.Vertical(y, speed, i == 0, i == 0, true, dt);
                y += speed * dt;
            }
            Assert.AreEqual(height, y / H, .00001);
            Assert.Greater(speed, 0f);
            Assert.Less(jump.Vertical(y, speed, false, false, true, dt), 0f);
            float cut = jump.Vertical(0, 0, true, true, false, dt);
            double gravity = 2.0 * height * H / (apex * apex);
            Assert.AreEqual(Math.Sqrt(2 * gravity * shortHeight * H) - gravity * dt * .5, cut, .00001);
        }
    }
}
