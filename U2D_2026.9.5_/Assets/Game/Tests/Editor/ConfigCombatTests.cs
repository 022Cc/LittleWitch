using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class ConfigCombatTests
    {
        [Test]
        public void DefaultsPreserveQueenAndForest()
        {
            var staff = ConfigCombat.Values.Validate(ConfigCombat.Values.Defaults);
            var queen = ConfigMushroomBoss.Values.Validate(ConfigMushroomBoss.Values.Defaults);
            var enemy = ConfigEnemy.Values.Validate(ConfigEnemy.Values.Defaults);
            Assert.AreEqual(2, staff.FirstDamage);
            Assert.AreEqual(3, staff.SecondDamage);
            Assert.AreEqual(4, staff.FirstDamage * queen.DizzyMultiplier);
            Assert.AreEqual(6, staff.SecondDamage * queen.DizzyMultiplier);
            Assert.AreEqual(172, queen.MaxHealth);
            Assert.AreEqual(86f, queen.MaxHealth * queen.FrenzyThreshold);
            Assert.AreEqual(1.05f, queen.Invulnerability);
            Assert.AreEqual(1.12f, queen.SpinRadius);
            Assert.AreEqual(1.52f, queen.DiveRadius);
            Assert.AreEqual(5.6f, queen.WaveRange);
            Assert.AreEqual(1.4f, queen.ElegantInterval);
            Assert.AreEqual(.8f, queen.FranticInterval);
            Assert.AreEqual(5f, queen.FranticSpinSpeed);
            Assert.AreEqual(2, queen.ElegantDizzyLoops);
            Assert.AreEqual(1, enemy.Health);
            Assert.AreEqual(1, enemy.GuardHealth);
            Assert.AreEqual(0, enemy.Armor + enemy.GuardArmor);
            Assert.AreEqual(.46f, enemy.PatrolRange);
            Assert.AreEqual(1.65f, enemy.PatrolRate);
            Assert.AreEqual(.5f, enemy.RespawnProtection);
            Assert.AreEqual(1.3f, enemy.ContactProtection);
        }

        [Test]
        public void ConfiguredMovementAndZeroStopKeepBothActionWindows()
        {
            var staff = ConfigCombat.Values.Defaults;
            staff.FirstWindupSpeed = .25f;
            staff.SecondSwingSpeed = .4f;
            staff.FirstStop = 0;
            staff.SecondStop = .1f;
            staff.FinisherStop = .2f;
            var combo = new PlayerCombo(_ => 10, () => false, null, staff);
            combo.Read(true, false);
            Assert.AreEqual(.25f, combo.GroundSpeed);
            combo.Advance(.1f);
            Assert.IsTrue(combo.Active);
            combo.StopOnHit(false);
            Assert.IsFalse(combo.Stopped);
            combo.Advance(.14f);
            combo.Read(true, false);
            combo.Advance(.08f);
            Assert.IsTrue(combo.Second && combo.Active);
            Assert.AreEqual(.4f, combo.GroundSpeed);
            combo.StopOnHit(false);
            Assert.AreEqual(.1f, combo.StopLeft);
            combo.StopOnHit(true);
            Assert.AreEqual(.2f, combo.StopLeft);
        }

        [Test]
        public void ValidationIsFiniteBoundedAndDoesNotMutateSource()
        {
            var staff = ConfigCombat.Values.Defaults;
            staff.FirstStop = float.NaN;
            staff.SecondDamage = 0;
            staff.FirstSwingSpeed = -1;
            var safe = ConfigCombat.Values.Validate(staff);
            Assert.AreEqual(.035f, safe.FirstStop);
            Assert.AreEqual(1, safe.SecondDamage);
            Assert.AreEqual(0f, safe.FirstSwingSpeed);
            Assert.IsTrue(float.IsNaN(staff.FirstStop));

            var queen = ConfigMushroomBoss.Values.Defaults;
            queen.FranticSpinSpeed = float.PositiveInfinity;
            queen.ElegantSpinLoops = int.MaxValue;
            queen.FrenzyThreshold = 2;
            queen.Invulnerability = -1;
            var valid = ConfigMushroomBoss.Values.Validate(queen);
            Assert.AreEqual(5f, valid.FranticSpinSpeed);
            Assert.AreEqual(6, valid.ElegantSpinLoops);
            Assert.AreEqual(.9f, valid.FrenzyThreshold);
            Assert.Greater(valid.Invulnerability, 0f);

            var enemy = ConfigEnemy.Values.Validate(new ConfigEnemy.Values
                { GuardArmor = -1, Protection = float.NegativeInfinity });
            Assert.AreEqual(0, enemy.GuardArmor);
            Assert.AreEqual(.04f, enemy.Protection);
            Assert.Greater(enemy.PushTime, 0f);
            Assert.Greater(enemy.ReturnTime, 0f);
        }
    }
}
