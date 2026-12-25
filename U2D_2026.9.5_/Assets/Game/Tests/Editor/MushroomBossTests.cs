using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.World.Region.City;
using NUnit.Framework;
using Move = LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossDecision.Move;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Tests
{
    public sealed class MushroomBossTests
    {
        [Test]
        public void ForestStageKeepsTheQueenAndAttackBoxesOnTheLowerFloor()
        {
            const float floor = -1.2008333f;
            var arena = new MushroomBossArena(floor);
            var attacks = new MushroomBossAttacks(null, null, null, null, arena);
            using var sequence = new MushroomBossChoreography(null, null, new MushroomBossMelee(), attacks, null);
            sequence.Reset(new Act(), new Act(), 86);
            Assert.AreEqual(5.458333f, sequence.X, .0001f);
            Assert.AreEqual(10.916667f, arena.Wall, .0001f);
            Assert.AreEqual(-10.116667f, arena.ClampX(-100), .0001f);
            Assert.AreEqual(10.116667f, arena.ClampX(100), .0001f);
            Assert.AreEqual(9f, arena.ClampX(9f));
            Assert.AreEqual(floor, sequence.Hurtbox.min.y, .0001f);
            Assert.AreEqual(floor, attacks.SpinBox(sequence.X).min.y, .0001f);
            Assert.AreEqual(floor, attacks.DiveBox.min.y, .0001f);
            Assert.AreEqual(floor, attacks.Crest(-1).min.y, .0001f);
            sequence.SetPosition(-8, 2);
            Assert.AreEqual(floor + 2, sequence.Hurtbox.min.y, .0001f);
            Assert.AreEqual(-8, sequence.Hurtbox.center.x);
        }

        [Test]
        public void LiftMeetsTheStageOnBothSidesOfTheRoomBoundary()
        {
            foreach (var room in new[] { 13, 14 })
            {
                var landing = new CityLanding(room);
                Assert.AreEqual(10.22f, landing.Top);
                Assert.AreEqual(16f, landing.Bottom);
                Assert.AreEqual(9.34f, new CityLanding(room, 9.34f).Top);
            }
        }

        [Test]
        public void PracticeRetainsItsOriginalWallsAndGround()
        {
            MushroomBossArena arena = default;
            Assert.AreEqual(0f, arena.Ground);
            Assert.AreEqual(7.35f, arena.Wall);
            Assert.AreEqual(6.55f, arena.ClampX(12), .0001f);
            Assert.AreEqual(3.25f, arena.Start);
        }

        [Test]
        public void PracticeStaysInReadyPhaseUntilRestart()
        {
            // 这里只运行等待状态的入口，无需加载 Unity 场景或动画。
            var receiver = new MushroomBossMelee();
            receiver.Reset(172);
            var attacks = new MushroomBossAttacks(null, null, null, null);
            using var sequence = new MushroomBossChoreography(null, null, receiver, attacks, null);
            var first = new Act();
            var second = new Act();
            sequence.Reset(first, second, 86);
            Assert.IsTrue(sequence.Waiting);
            sequence.Open(true);
            Assert.IsFalse(sequence.Waiting);
            Assert.IsTrue(sequence.CanShowHit);
            sequence.Open(false);
            Assert.AreEqual(Step.Practice, sequence.Current);
            Assert.AreEqual(0, sequence.Used);
            sequence.Reset(first, second, 86);
            sequence.Reset(first, second, 86);
            Assert.AreEqual(Step.Ready, sequence.Current);
            Assert.IsTrue(sequence.Waiting);
            Assert.IsFalse(sequence.Ended);
            Assert.AreEqual(1, sequence.Round);
            Assert.AreEqual(0, sequence.Used);
            Assert.AreEqual(-1, sequence.Direction);
            Assert.AreEqual(3.25f, sequence.X);
        }

        [Test]
        public void OpeningSpendsThreeChoicesThenClosesWithoutUsingAFourth()
        {
            var decision = new MushroomBossDecision();
            decision.Reset();
            decision.NewRound();
            Move Choose() => decision.Choose(false, false, 3f, false, 5.6f, true, 0);
            Assert.AreEqual(Move.Spin, Choose());
            Assert.AreEqual(Move.Stomp, Choose());
            Assert.IsFalse(decision.Closing);
            Assert.AreEqual(Move.Dive, Choose());
            Assert.IsTrue(decision.Closing);
            Assert.AreEqual(Move.Spin, Choose());
            Assert.AreEqual(3, decision.Used);
            decision.Recovered();
            decision.NewRound();
            Assert.AreEqual(2, decision.Round);
            Assert.AreEqual(0, decision.Used);
            Assert.IsFalse(decision.Closing);
        }

        [Test]
        public void FrenzyComboNeedsRoomAndTwoRemainingChoices()
        {
            var decision = new MushroomBossDecision();
            decision.Reset();
            decision.NewRound();
            decision.NewRound();
            Move Choose(bool fits) => decision.Choose(false, false, 3, true, 5.6f, fits, 0);
            Assert.AreEqual(Move.Combo, Choose(true));
            Assert.AreEqual(2, decision.Used);
            Assert.AreEqual(Move.Dive, Choose(true));
            Assert.IsTrue(decision.Closing);
            Assert.AreEqual(Move.Spin, Choose(true));
            Assert.AreEqual(3, decision.Used);

            decision.Recovered();
            decision.NewRound();
            Assert.AreEqual(Move.Spin, Choose(false));
            Assert.AreEqual(Move.Stomp, Choose(false));
            Assert.AreEqual(2, decision.Used);
            Assert.AreEqual(Move.Dive, Choose(true));
            Assert.AreEqual(3, decision.Used);
        }

        [Test]
        public void WallAndForcedStompOverrideNormalOpeningButNotFinisher()
        {
            var decision = new MushroomBossDecision();
            decision.Reset();
            decision.NewRound();
            Assert.AreEqual(Move.Dive, decision.Choose(false, true, 7, false, 5.6f, true, 0));
            Assert.AreEqual(Move.Stomp, decision.Choose(false, true, 7, false, 5.6f, true, 0));
            Assert.AreEqual(Move.Stomp, decision.Choose(true, false, 4, false, 5.6f, true, 0));
            Assert.AreEqual(Move.Spin, decision.Choose(true, true, 7, false, 5.6f, true, 0));
            Assert.AreEqual(3, decision.Used);
        }
    }
}
