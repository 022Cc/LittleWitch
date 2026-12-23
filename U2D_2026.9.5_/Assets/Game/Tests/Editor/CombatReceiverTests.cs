using NUnit.Framework;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class CombatReceiverTests
    {
        [Test]
        public void ArmorBreakAppliesBeforeDamageAndProtectionRejectsAllEffects()
        {
            var target = new CombatReceiver();
            target.Reset(20, 4);
            Assert.AreEqual(0, target.Receive(0, 4));
            Assert.AreEqual(0, target.Receive(3, -1));
            Assert.AreEqual(4, target.Armor);
            Assert.AreEqual(1, target.Receive(2));
            Assert.AreEqual(3, target.Receive(6, 1, 1, .125f));
            Assert.IsFalse(target.CanReceive(1.124));
            Assert.AreEqual(0, target.Receive(9, 3, 1.124, 1));
            Assert.AreEqual(3, target.Armor);
            Assert.AreEqual(16, target.Health);
            Assert.AreEqual(9, target.Receive(9, 5, 1.125));
            Assert.AreEqual(0, target.Armor);
            Assert.AreEqual(7, target.Health);
        }

        [Test]
        public void HealthClampsDeathIsFinalAndRespawnRestoresArmorAndClearsImmunity()
        {
            var target = new CombatReceiver();
            target.Reset(1);
            Assert.AreEqual(1, target.Receive(2, now: 5, protection: 1));
            Assert.AreEqual(0, target.Health);
            Assert.AreEqual(0, target.Receive(9, now: 7));
            target.Reset(8, 2);
            Assert.IsTrue(target.CanReceive(5));
            Assert.AreEqual(2, target.Armor);
            Assert.AreEqual(8, target.Health);
        }

        [Test]
        public void DefaultProtectionDoesNotSwallowTheNextArrow()
        {
            var target = new CombatReceiver();
            target.Reset(10);
            for (int i = 0; i < 3; ++i)
                Assert.AreEqual(2, target.Receive(2, now: i * .08, protection: ConfigEnemy.Values.Defaults.Protection));
            Assert.AreEqual(4, target.Health);
        }

        [Test]
        public void KnockbackCanReverseFromCurrentPositionAndReturnsToMovingPatrol()
        {
            CombatKnockback push = default;
            var start = new Vector3(10, 3, 0);
            push.Begin(start, 2, 1, .25f, .5f);
            Assert.AreEqual(start, push.Sample(1, start));
            var mid = push.Sample(1.125, start);
            Assert.AreEqual(11.5f, mid.x);
            Assert.IsTrue(push.Recoiling(1.125));
            push.Begin(mid, -3, 1.125, .25f, .5f);
            Assert.AreEqual(mid, push.Sample(1.125, start));
            Assert.AreEqual(8.5f, push.Sample(1.375, start).x);
            Assert.IsFalse(push.Recoiling(1.375));
            var rest = start + Vector3.right;
            Assert.AreEqual(9.75f, push.Sample(1.625, rest).x);
            Assert.AreEqual(rest, push.Sample(1.875, rest));
            Assert.IsFalse(push.Active);
        }

        [Test]
        public void RebindingSameArrayDuringHitDropsOldFeedback()
        {
            var combat = new CombatMelee();
            var target = new MeleeCombatTests.Target(1);
            var group = new IMeleeTarget[] { target, new MeleeCombatTests.Target(2) };
            var swing = new MeleeAttack(1, false, 10, 1, target.Box);
            combat.Bind(group);
            target.OnHit = () => combat.Bind(group);
            Assert.IsFalse(combat.Resolve(swing).Hit);
            target.OnHit = null;
            Assert.AreEqual(2, combat.Resolve(swing).Damage);
            Assert.IsFalse(combat.Resolve(swing).Hit);
        }
    }
}
