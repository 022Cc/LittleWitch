using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Manager.Audio;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public sealed class AudioTests
    {
        [Test]
        public void FootstepsRequireTravelAndResetAtRest()
        {
            var feet = new PlayerFootsteps();
            for (int i = 0; i < 4; i++)
            {
                Assert.IsNull(feet.Sample(true, false, 1, .09f));
                Assert.IsNull(feet.Sample(true, false, 1, 0));
            }
            Assert.AreEqual(AudioCue.Step, feet.Sample(true, false, 1, .13f));
            Assert.IsNull(feet.Sample(true, false, 1, .30f));
            Assert.AreEqual(AudioCue.Step, feet.Sample(true, false, 1, .04f));
        }

        [Test]
        public void OnlySignificantFallsLandAndBufferedJumpTakesPriority()
        {
            var feet = new PlayerFootsteps();
            Assert.IsNull(feet.Sample(false, false, 1, 0));
            Assert.IsNull(feet.Sample(true, false, .9f, 0));
            Assert.AreEqual(AudioCue.Jump, feet.Sample(true, true, .9f, 0));
            Assert.IsNull(feet.Sample(false, false, 1.6f, .2f));
            Assert.AreEqual(AudioCue.Land, feet.Sample(true, false, 1, .2f));
            Assert.IsNull(feet.Sample(true, false, 1, .2f));
            Assert.IsNull(feet.Sample(false, false, 2, 0));
            Assert.AreEqual(AudioCue.Jump, feet.Sample(true, true, 1, 0));
            feet = default; // 重生和下砸落地已由各自动作结算
            Assert.IsNull(feet.Sample(true, false, 0, 0));
        }
    }
}
