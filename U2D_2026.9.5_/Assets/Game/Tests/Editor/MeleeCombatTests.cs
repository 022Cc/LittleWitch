using System;
using LittleWitch.Game.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class MeleeCombatTests
    {
        internal sealed class Target : IMeleeTarget
        {
            readonly int id;
            public bool Enabled = true;
            public Bounds Box = new(new Vector3(.5f, .8f), Vector3.one);
            public int Calls;
            public Action OnHit;
            public MeleeAttack Last;
            public MeleeResult Result = new(1);

            public Target(int id) => this.id = id;
            public bool TryGetHurtbox(out int key, out Bounds area)
            {
                key = id;
                area = Box;
                return Enabled;
            }

            public MeleeResult Receive(in MeleeAttack attack)
            {
                Calls++;
                Last = attack;
                OnHit?.Invoke();
                return Result;
            }
        }

        static MeleeAttack Strike(uint id = 1, float x = 0, int frame = 11) =>
            new(id, false, frame, -1, new Bounds(new Vector3(x, 1), Vector3.one));

        [Test]
        public void OneSwingHitsAllOverlapsAndDeduplicatesSharedIdentity()
        {
            var combat = new MeleeCombat();
            var a = new Target(1);
            var b = new Target(2);
            var duplicate = new Target(1);
            combat.Bind(new IMeleeTarget[] { a, duplicate, b, a });
            Assert.AreEqual(2, combat.Resolve(Strike()).Damage);
            Assert.IsFalse(combat.Resolve(Strike(frame: 12)).Hit);
            Assert.AreEqual(1, a.Calls);
            Assert.AreEqual(0, duplicate.Calls);
            Assert.AreEqual(1, b.Calls);
            Assert.AreEqual(11, b.Last.Frame);
            Assert.AreEqual(-1, b.Last.Facing);
            Assert.AreEqual(2, combat.Resolve(Strike(2)).Damage);
        }

        [Test]
        public void MissThenMovingTargetEntersSameSwing()
        {
            var combat = new MeleeCombat();
            var target = new Target(1);
            combat.Bind(new[] { target });
            Assert.IsFalse(combat.Resolve(Strike(x: -3)).Hit);
            Assert.AreEqual(0, target.Calls);
            target.Box = new Bounds(new Vector3(-3, 1), Vector3.one);
            Assert.IsTrue(combat.Resolve(Strike(x: -3, frame: 12)).Hit);
            Assert.AreEqual(1, target.Calls);
        }

        [Test]
        public void NullInactiveAndRejectedTargetsDoNotSpendHitOrRewardMana()
        {
            var combat = new MeleeCombat();
            var target = new Target(1) { Enabled = false, Result = default };
            combat.Bind(new IMeleeTarget[] { null, target });
            Assert.IsFalse(combat.Resolve(Strike()).Hit);
            Assert.AreEqual(0, target.Calls);
            target.Enabled = true;
            Assert.IsFalse(combat.Resolve(Strike()).Hit);
            target.Result = new MeleeResult(1, mana: .5f);
            Assert.AreEqual(.5f, combat.Resolve(Strike()).Mana);
            Assert.AreEqual(0, combat.Resolve(Strike()).Mana);
            Assert.AreEqual(2, target.Calls);
        }

        [Test]
        public void FeedbackAggregatesWithoutOverwritingFinisher()
        {
            var combat = new MeleeCombat();
            combat.Bind(new[] {
                new Target(1) { Result = new MeleeResult(2, finisher: true) },
                new Target(2) { Result = new MeleeResult(1, mana: .5f) }
            });
            var hit = combat.Resolve(Strike());
            Assert.AreEqual(3, hit.Damage);
            Assert.IsTrue(hit.Finisher);
            Assert.AreEqual(.5f, hit.Mana);
            Assert.IsFalse(combat.Resolve(Strike()).Finisher);
        }

        [Test]
        public void RebindingRestoresForestAndReleasesPreviousGroup()
        {
            var combat = new MeleeCombat();
            var forest = new Target(1);
            var boss = new Target(1);
            Assert.IsFalse(combat.Resolve(Strike()).Hit);
            combat.Bind(new[] { forest });
            combat.Resolve(Strike());
            combat.Bind(new[] { boss });
            combat.Resolve(Strike());
            combat.Bind(new[] { forest });
            combat.Resolve(Strike());
            combat.Bind(null);
            Assert.IsFalse(combat.Resolve(Strike(2)).Hit);
            Assert.AreEqual(2, forest.Calls);
            Assert.AreEqual(1, boss.Calls);
        }

        [Test]
        public void RebindingInsideReceiverStopsOldBatchAndDropsItsFeedback()
        {
            var combat = new MeleeCombat();
            var next = new Target(1);
            var skipped = new Target(2);
            var first = new Target(1) { OnHit = () => combat.Bind(new[] { next }) };
            combat.Bind(new[] { first, skipped });
            Assert.IsFalse(combat.Resolve(Strike()).Hit);
            Assert.AreEqual(0, skipped.Calls);
            Assert.AreEqual(0, next.Calls);
            Assert.IsTrue(combat.Resolve(Strike(2)).Hit);
            Assert.AreEqual(1, next.Calls);
        }
    }
}
