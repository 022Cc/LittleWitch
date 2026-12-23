using LittleWitch.Game.Entity.Player;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class PlayerInputReaderTests
    {
        [Test]
        public void PromptsKeepSlamOnAttackAndSeparateSummonFromCycle()
        {
            Assert.AreEqual(("E", "Q", "↓ + J", "J"), PlayerInputReader.HintsFor(PromptDevice.KeyboardMouse));
            Assert.AreEqual(("RT", "LT", "↓ + X", "X"), PlayerInputReader.HintsFor(PromptDevice.Gamepad));
            Assert.AreEqual(("R2", "L2", "↓ + □", "□"), PlayerInputReader.HintsFor(PromptDevice.PlayStation));
        }
    }
}
