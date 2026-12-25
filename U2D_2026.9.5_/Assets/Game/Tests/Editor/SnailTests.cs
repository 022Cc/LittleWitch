using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Enemy;
using NUnit.Framework;
using static LittleWitch.Game.Entity.Enemy.EnemySnailCycle;

namespace LittleWitch.Tests
{
    public sealed class SnailTests
    {
        readonly EnemySnailCycle snail = new();
        readonly ConfigEnemy.Values settings = ConfigEnemy.Values.Validate(ConfigEnemy.Values.Defaults);
        readonly ConfigCombat.Values staff = ConfigCombat.Values.Defaults;

        [SetUp]
        public void Restart() => snail.Reset(settings);

        void Step(int n)
        {
            for (int i = 0; i < n; i++) snail.Step();
        }

        [Test]
        public void NormalCycleHasOneBiteAndNoBuriedTarget()
        {
            for (int lap = 0; lap < 2; lap++)
            for (int f = 0; f < 204; f++)
            {
                Assert.AreEqual(f, snail.Frame);
                Assert.AreEqual(f >= 26 && f < 130, snail.ShellOpen);
                Assert.AreEqual(f < 26 || f >= 47 && f <= 94 || f >= 138 && f < 155 || f >= 171, snail.Exposed);
                Assert.AreEqual(f == 67, snail.Bite(true));
                Assert.IsFalse(snail.Bite(true));
                snail.Step();
            }
        }

        [Test]
        public void LateBiteAndMissingPlayerDoNotLeakIntoClosedMouth()
        {
            Step(67);
            for (int i = 67; i <= 83; i++)
            {
                Assert.IsTrue(snail.Biting);
                Assert.IsFalse(snail.Bite(false));
                snail.Step();
            }
            Assert.IsFalse(snail.Bite(true));
        }

        [Test]
        public void TwoStaffHitsLeaveOneUntilInside()
        {
            Assert.AreEqual(2, snail.Hit(false, staff.FirstDamage, 0, 1));
            Assert.AreEqual(0, snail.Hit(false, 2, .01, 2));
            Assert.AreEqual(0, snail.Hit(false, 2, .1, 1));
            Assert.AreEqual(3, snail.Hit(false, staff.SecondDamage, .25, 2));
            Assert.AreEqual(0, snail.Hit(true, 4, .26, 2));
            Step(105);
            Assert.AreEqual(0, snail.Hit(false, 10, 4));
            Step(49);
            Assert.AreEqual(1, snail.Health);
            Step(1);
            Assert.AreEqual(6, snail.Health);
            Assert.IsFalse(snail.Exposed);
        }

        [TestCase(2,2)]
        [TestCase(3,1)]
        public void ShellDamageStaysSeparateAcrossMultipleSamples(int damage, int left)
        {
            Step(72);
            Assert.AreEqual(damage, snail.Hit(true, damage, 3, 1));
            Assert.AreEqual(left, snail.Durability);
            Assert.AreEqual(0, snail.Hit(true, damage, 3.2, 1));
            Step(7);
            Assert.AreEqual(7, snail.ShellAge);
            Assert.AreEqual(left, snail.Hit(true, 3, 3.3, 2));
            Assert.IsTrue(snail.Biting);
            Assert.IsFalse(snail.ShellOpen);
            Assert.AreEqual(6, snail.Health);
            Assert.AreEqual(0, snail.Hit(true, 6, 3.5));
            Step(51);
            Assert.AreEqual(Pose.Return,snail.Action);
            Assert.AreEqual(2,snail.Health);
            Assert.IsFalse(snail.Exposed);
            Step(67 + 48);
            Assert.AreEqual(Pose.Escape,snail.Action);
            Assert.AreEqual(0,snail.Frame);
            Assert.IsFalse(snail.Bite(true));
            Assert.AreEqual(2,snail.Hit(false,2,12));
            Assert.AreEqual(Pose.Death,snail.Action);
            Step(61);
            Assert.IsTrue(snail.Finished);
        }

        [Test]
        public void LastFrameBreakCarriesDebrisAndNeverHealsWoundedBody()
        {
            snail.Hit(false,5,0);
            Step(129);
            Assert.AreEqual(4,snail.Hit(true,1,5,punch:true));
            Step(1);
            Assert.AreEqual(1,snail.Health);
            Assert.AreEqual(1,snail.ShellAge);
            Step(66);
            Assert.AreEqual(1,snail.Health);
            Assert.AreEqual(40,snail.ShellAge);
            Step(500);
            Assert.AreEqual(Pose.Escape,snail.Action);
            Assert.IsFalse(snail.Dead);
            Restart();
            Assert.AreEqual(4,snail.Durability);
            Assert.AreEqual(6,snail.Health);
            Assert.AreEqual(-1,snail.ShellAge);
        }

        [TestCase(74,245.63f,0f,14,15)]
        [TestCase(82,196.72f,-49f,9,10)]
        public void InterruptBothBranchesAtDifferentHeights(int f,float y,float angle,int survive,int die)
        {
            foreach(bool broken in new[]{false,true})
            foreach(bool lethal in new[]{false,true})
            {
                Restart();
                Step(f);
                if (broken) snail.Hit(true,9,1);
                Assert.IsTrue(snail.Biting);
                int n = FallFrames(y,angle,lethal,false);
                Assert.AreEqual(lethal ? die : survive,n);
                Assert.AreEqual(lethal ? 6 : 2,snail.Hit(false,lethal ? 10 : 2,2,fallFrames:n));
                Assert.IsFalse(snail.Bite(true));
                Assert.AreEqual(!broken && !lethal,snail.ShellOpen);
                Step(n-1);
                Assert.AreEqual(lethal ? Pose.Drop : Pose.Dive,snail.Action);
                Step(1);
                Assert.AreEqual(0,snail.Frame);
                if (lethal)
                {
                    Assert.AreEqual(Pose.LandDead,snail.Action);
                    Assert.Greater(snail.ShellFade,0);
                    Step(32);
                    Assert.AreEqual(0,snail.BodyFade);
                    Step(22);
                    Assert.IsTrue(snail.Finished);
                }
                else
                {
                    Assert.AreEqual(Pose.Dig,snail.Action);
                    Step(9);
                    Assert.AreEqual(Pose.Tunnel,snail.Action);
                    Assert.IsFalse(snail.Exposed);
                    Step(34);
                    Assert.AreEqual(broken ? Pose.Return : Pose.Home,snail.Action);
                    Assert.AreEqual(broken ? 2 : 4,snail.Health);
                    Step(25);
                    Assert.AreEqual(broken ? 2 : 6,snail.Health);
                }
            }
        }

        [Test]
        public void CanDieDuringExtendedFallOrReturnBeforeHealing()
        {
            Step(74);
            snail.Hit(false,2,3,fallFrames:28);
            Step(17);
            Assert.AreEqual(Pose.HurtFall,snail.Action);
            snail.Hit(false,4,3.8,fallFrames:6);
            Assert.IsTrue(snail.Dead);
            Step(6);
            Assert.AreEqual(Pose.LandDead,snail.Action);
            Restart();
            Step(143);
            Assert.AreEqual(6,snail.Hit(false,6,6));
            Step(16);
            Assert.AreEqual(Pose.Death,snail.Action);
            Assert.AreEqual(0,snail.Health);
        }
    }
}
