using NUnit.Framework;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Data.Save;
using static LittleWitch.Game.Data.Config.ConfigCompanion;
using static LittleWitch.Game.Entity.Companion.CompanionRules;

namespace LittleWitch.Tests
{
    public class CompanionsTests
    {
        readonly Values defaults = Values.Defaults;

        [Test]
        public void OriginalTuningSurvivesValidation()
        {
            var settings = Values.Validate(defaults);
            Assert.AreEqual(defaults, settings);
            Assert.AreEqual(8, settings.ShotRange);
            Assert.AreEqual(16, settings.BulletSpeed);
            Assert.AreEqual(.08f, settings.ShotInterval);
            Assert.AreEqual(.16f, settings.Radius * 2);
            Assert.AreEqual(1.5f, settings.ShotCooldown);
            Assert.AreEqual(4, settings.HeavyCooldown);
            Assert.AreEqual(2.5f, settings.Reach);
            Assert.AreEqual(1.5f, settings.StrikeHeight);
            Assert.AreEqual(.75f, Windup + Active + Recovery);
        }

        [Test]
        public void RejectsInvalidTimesAndKeepsWindowInCycle()
        {
            var s = defaults;
            s.BulletSpeed = float.NaN;
            s.ShotInterval = -1;
            s.ShotRange = float.PositiveInfinity;
            s.ShotCooldown = s.HeavyCooldown = -1;
            s.Period = .1f;
            s.ChargeDelay = 5;
            s.PerfectAt = float.NaN;
            s.Tolerance = 1;
            s.NormalBreak = -100;
            s.PerfectDamage = float.NegativeInfinity;
            var v = Values.Validate(s);
            Assert.AreEqual(16, v.BulletSpeed);
            Assert.AreEqual(8, v.ShotRange);
            Assert.Greater(v.ShotInterval, 0);
            Assert.AreEqual(0, v.ShotCooldown + v.HeavyCooldown);
            Assert.GreaterOrEqual(v.PerfectAt - v.Tolerance, v.ChargeDelay - .00001f);
            Assert.LessOrEqual(v.PerfectAt + v.Tolerance, v.Period + .00001f);
            Assert.AreEqual(0, v.NormalBreak);
            Assert.AreEqual(4.5f, v.PerfectDamage);
            Assert.IsTrue(float.IsNaN(s.BulletSpeed));
        }

        [TestCase(5f)]
        [TestCase(8f)]
        public void ExcessiveChargeDelayNeverInvertsBounds(float period)
        {
            var s = defaults;
            s.Period = period;
            s.ChargeDelay = 99f;
            var v = Values.Validate(s);
            Assert.Greater(v.PerfectAt, v.ChargeDelay);
            Assert.Less(v.PerfectAt, v.Period);
            Assert.IsTrue(Perfect(v.PerfectAt, v));
            Assert.AreEqual(v, Values.Validate(v));
        }

        [Test]
        public void CustomInputsDriveBothPoseAndRelease()
        {
            var v = defaults;
            v.Period = 2;
            v.PerfectAt = .95f;
            v.Tolerance = .05f;
            v.ChargeDelay = .32f;
            v.ShotInterval = .15f;
            v.ShotRange = 5;
            v.BulletSpeed = 10;
            v.CancelDistance = 2;
            v.NormalDamage = 4;
            v.PerfectDamage = 6;
            v.FailedRockCooldown = .75f;
            v = Values.Validate(v);
            Assert.IsFalse(Perfect(.6f, v));
            Assert.IsTrue(Perfect(2.95f, v));
            Assert.AreEqual(1, RingScale(2.95f, v), .00001f);
            Assert.AreEqual(36, HoldFrame(2.95f, v));
            Assert.AreEqual(0, Travel(.29f, 2, v));
            Assert.AreEqual(1, Travel(.4f, 2, v), .00001f);
            Assert.AreEqual(5, Travel(5, 0, v));
            Assert.IsFalse(InRange(4.1f, 1, v));
            Assert.AreEqual(8, Damage(2, false, v));
            Assert.AreEqual(12, Damage(2, true, v));
            Assert.AreEqual(.75f, HeavyDelay(true, false, false, v));
        }

        [Test]
        public void PerfectWindowIncludesBothEdgesAndRepeats()
        {
            for (int i = 0; i < 5; i++)
            {
                float offset = i * 1.2f;
                Assert.IsFalse(Perfect(offset + .479f, defaults));
                Assert.IsTrue(Perfect(offset + .48f, defaults));
                Assert.IsTrue(Perfect(offset + .72f, defaults));
                Assert.IsFalse(Perfect(offset + .721f, defaults));
                Assert.AreEqual(1, RingScale(offset + .6f, defaults), .00001);
                Assert.AreEqual(36, HoldFrame(offset + .6f, defaults));
            }
            Assert.Greater(RingScale(.45f, defaults), 1);
            Assert.Less(RingScale(.75f, defaults), 1);
        }

        [Test]
        public void HeavyTimelineAndSkippedFrames()
        {
            Assert.AreEqual(.25f, StrikeAt(.06f, defaults));
            Assert.AreEqual(.6f + 5f / 60, StrikeAt(.6f, defaults));
            Assert.IsFalse(SamplesStrike(0, .24f, .25f));
            Assert.IsTrue(SamplesStrike(.24f, .49f, .25f));
            Assert.IsFalse(SamplesStrike(.49f, .55f, .25f));
            Assert.AreEqual(112, HeavyFrame(15, true));
            Assert.AreEqual(142, HeavyFrame(15, false));
            Assert.AreEqual(137, HeavyFrame(40, true));
            Assert.AreEqual(167, HeavyFrame(40, false));
            for (int i = 0; i < 6000; i++)
                if (HoldFrame(i / 60f, defaults) is < 0 or >= 108) Assert.Fail($"蓄力越界，第 {i} 帧");
        }

        [Test]
        public void BlastTimingAndSweptCircle()
        {
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(0, Travel(i * .08f, i, defaults), .0001f);
                Assert.AreEqual(1.6f, Travel(i * .08f + .1f, i, defaults), .0001f);
                Assert.AreEqual(8, Travel(i * .08f + .8f, i, defaults));
            }
            Assert.AreEqual(3.17f, Entry(3.6f, 0, .35f + .08f), .0001f);
            Assert.AreEqual(0, Entry(-.05f, 0, .38f));
            Assert.IsTrue(float.IsPositiveInfinity(Entry(-2, 0, .38f)));
            Assert.IsTrue(float.IsPositiveInfinity(Entry(1, .17f, .38f)));
        }

        [Test]
        public void EightDirectionsDoNotQuantizeBallistics()
        {
            for (int i = 0; i < 8; i++) Assert.AreEqual(i, Octant(i * 45 - 360));
            Assert.AreEqual(0, Octant(22.49f));
            Assert.AreEqual(1, Octant(22.5f));
            Assert.AreEqual(7, Octant(-30));
            Assert.IsTrue(WithinAssist(.8660254f, defaults.AssistAngle));
            Assert.IsFalse(WithinAssist(.865f, defaults.AssistAngle));
            Assert.IsFalse(WithinAssist(1, 0));
            float h = 131f / 96;
            Assert.IsTrue(InRange((3.5f*h)*(3.5f*h), h, defaults));
            Assert.IsFalse(InRange((3.51f*h)*(3.51f*h), h, defaults));
        }

        [Test]
        public void WallBlocksEvenIfEnemyBoxProtrudes()
        {
            Assert.IsTrue(HitsEnemy(2.7f, .9f, .25f, .25f, 2.5f, false, 1.5f));
            Assert.IsFalse(HitsEnemy(1.01f, .9f, .25f, .25f, 1, true, 1.5f));
            Assert.IsFalse(HitsEnemy(-1, .9f, .25f, .25f, 2, false, 1.5f));
            Assert.IsFalse(HitsEnemy(1, 1.8f, .25f, .25f, 2, false, 1.5f));
            Assert.IsTrue(HitsSide(1.35f, .35f, 0, 2.25f, 1.5f));
            Assert.IsFalse(HitsSide(-1, .35f, 0, 2.25f, 1.5f));
            Assert.IsFalse(HitsSide(0, .35f, -2.25f, 0, 1.5f));
            Assert.AreEqual(.5f, HeavyDelay(true, false, false, defaults));
            Assert.AreEqual(4, HeavyDelay(true, false, true, defaults));
            Assert.AreEqual(4, HeavyDelay(true, true, false, defaults));
        }

        [Test]
        public void BothPunchesUseFirstHitAndEnemyArmor()
        {
            var enemy = new CombatReceiver();
            enemy.Reset(30, 2);
            Assert.AreEqual(6, Damage(2, false, defaults));
            Assert.AreEqual(9, Damage(2, true, defaults));
            Assert.AreEqual(5, enemy.Receive(Damage(2, false, defaults), defaults.NormalBreak));
            Assert.AreEqual(1, enemy.Armor);
            Assert.AreEqual(9, enemy.Receive(Damage(2, true, defaults), defaults.PerfectBreak));
            Assert.AreEqual(0, enemy.Armor);
            Assert.AreEqual(1.5f, defaults.NormalPush);
            Assert.Greater(defaults.PerfectPush, defaults.NormalPush);
        }

        [Test]
        public void RockAndSelectedCompanionRoundTripWithoutOpeningBridge()
        {
            var s = new CoreSession();
            s.Player.RecruitCompanion();
            s.Player.SelectHeavy(true);
            Assert.IsFalse(s.Player.HeavySelected);
            s.Player.RecruitHeavy();
            s.Player.SelectHeavy(true);
            s.World.Set(ModelWorld.Flag.F14PracticeRock);
            s.Checkpoint.Set("F14", "Companion", default);
            Assert.IsTrue(SaveRecord.TryParse(SaveRecord.Encode(s), out var record));
            s.Reset();
            Assert.IsFalse(s.World.Has(ModelWorld.Flag.F14PracticeRock));
            record.Restore(s);
            Assert.IsTrue(s.Player.RangedCompanion && s.Player.HeavyCompanion && s.Player.HeavySelected);
            Assert.IsTrue(s.World.Has(ModelWorld.Flag.F14PracticeRock));
            Assert.IsFalse(s.World.Has(ModelWorld.Flag.F14Bridge));
        }
    }
}
