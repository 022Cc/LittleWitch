using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Enemy;
using NUnit.Framework;
using static LittleWitch.Game.Entity.Enemy.EnemyHedgehogCycle;

namespace LittleWitch.Tests
{
    public sealed class HedgehogTests
    {
        [TestCase(false, false, 2)]
        [TestCase(false, true, 2)]
        [TestCase(true, false, 1)]
        public void TwoAcceptedStaffHitsKill(bool firstDown, bool secondDown, int remaining)
        {
            var settings = ConfigEnemy.Values.Validate(ConfigEnemy.Values.Defaults);
            var staff = ConfigCombat.Values.Defaults;
            var receiver = new CombatReceiver();
            receiver.Reset(settings.HedgehogHealth);
            Assert.AreEqual(4, receiver.Health);
            int Damage(bool down) => down ? staff.SecondDamage : staff.FirstDamage;
            receiver.Receive(Damage(firstDown), now: 0, protection: settings.Protection);
            Assert.AreEqual(remaining, receiver.Health);
            Assert.AreEqual(0, receiver.Receive(Damage(secondDown), now: .01));
            Assert.AreEqual(remaining, receiver.Receive(Damage(secondDown), now: .25));
            Assert.AreEqual(0, receiver.Health);
            receiver.Reset(settings.HedgehogHealth);
            Assert.AreEqual(4, receiver.Health);
            Assert.IsTrue(receiver.CanReceive(0));
        }

        [Test]
        public void LegacySettingsUseHedgehogDefaultWithoutChangingOtherEnemies()
        {
            var settings = ConfigEnemy.Values.Validate(new ConfigEnemy.Values { Health = 7, GuardHealth = 12 });
            Assert.AreEqual(4, settings.HedgehogHealth);
            Assert.AreEqual(7, settings.Health);
            Assert.AreEqual(12, settings.GuardHealth);
            settings.HedgehogHealth = 9;
            Assert.AreEqual(9, ConfigEnemy.Values.Validate(settings).HedgehogHealth);
        }

        static int Steps(EnemyHedgehogCycle enemy, int count)
        {
            int volleys = 0;
            for (int i = 0; i < count; i++)
                if (enemy.Tick(.01f)) volleys++;
            return volleys;
        }

        [Test]
        public void OutAndBackEachFireOnceAfterArmorEnds()
        {
            using var enemy = new EnemyHedgehogCycle();
            foreach (int direction in new[] {1,-1})
            {
                Assert.AreEqual(direction, enemy.Direction);
                Assert.AreEqual(Pose.Curl, enemy.Action);
                Assert.IsFalse(enemy.Guarding);
                Steps(enemy, 34);
                Assert.AreEqual(Pose.Roll, enemy.Action);
                Assert.IsTrue(enemy.Guarding);
                Steps(enemy, 84);
                Assert.AreEqual(Pose.Brake, enemy.Action);
                Assert.IsTrue(enemy.Guarding);
                Steps(enemy, 18);
                Assert.AreEqual(Pose.Charge, enemy.Action);
                Assert.IsTrue(enemy.Guarding);
                Steps(enemy, 56);
                Assert.AreEqual(Pose.Volley, enemy.Action);
                Assert.IsFalse(enemy.Guarding);
                enemy.Hit(false, false);
                Assert.AreEqual(0, enemy.Stun);
                Assert.AreEqual(0, Steps(enemy, 7));
                Assert.AreEqual(1, Steps(enemy, 1));
                Assert.AreEqual(0, Steps(enemy, 46));
                Assert.AreEqual(Pose.Rest, enemy.Action);
                Assert.AreEqual(0, Steps(enemy, 100));
            }
        }

        [TestCase(33)]
        [TestCase(345)]
        public void UppercutKeepsComboOpenEvenJustBeforeCurl(int start)
        {
            using var enemy = new EnemyHedgehogCycle();
            Steps(enemy, start);
            enemy.Hit(false, false);
            Assert.AreEqual(.1f, enemy.Stun);
            Steps(enemy, 11);
            Assert.AreEqual(0, enemy.Stun);
            Steps(enemy, 28);
            Assert.IsFalse(enemy.Guarding);
            enemy.Hit(false, true);
            Assert.AreEqual(.15f, enemy.Stun);
            Steps(enemy, 60);
            Assert.IsTrue(enemy.Guarding);
        }

        [Test]
        public void DeathCancelsPendingReleaseAndResetsAfterDissolve()
        {
            using var enemy = new EnemyHedgehogCycle();
            Steps(enemy, 199);
            enemy.Hit(true, true);
            Assert.AreEqual(Pose.Death, enemy.Action);
            Assert.AreEqual(0, enemy.Frame);
            Assert.AreEqual(0, Steps(enemy, 132));
            Assert.AreEqual(0, enemy.Dissolve);
            Steps(enemy, 15);
            Assert.AreEqual(.5f, enemy.Dissolve);
            Steps(enemy, 15);
            Assert.IsTrue(enemy.Finished);
            Assert.AreEqual(1, enemy.Dissolve);
            enemy.Reset();
            Assert.IsFalse(enemy.Dead);
            Assert.AreEqual(1, enemy.Direction);
            Assert.AreEqual(1, Steps(enemy, 200));
        }
    }
}
