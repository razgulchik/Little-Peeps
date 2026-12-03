using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // Where a flame burns for a noise value (SpriteFlicker.FlickerLevel) — the rule shared by the house's candle,
    // the forge's overheat and the furnace's embers.
    public class SpriteFlickerTests
    {
        // Four levels, the flame flickering over the top three (the house's candle): brightest 3, dimmest flicker 1.
        private const int Brightest = 3;
        private const int FirstFlicker = 1;

        [Test]
        public void Flicker_AtOrAboveTheSteadyShare_BurnsAtTheBrightest()
        {
            Assert.AreEqual(Brightest, SpriteFlicker.FlickerLevel(0.5f, Brightest, FirstFlicker, 0.5f));
            Assert.AreEqual(Brightest, SpriteFlicker.FlickerLevel(0.9f, Brightest, FirstFlicker, 0.5f));
            Assert.AreEqual(Brightest, SpriteFlicker.FlickerLevel(1.1f, Brightest, FirstFlicker, 0.5f), "noise past 1");
        }

        [Test]
        public void Flicker_BelowTheSteadyShare_DipsDeeperAsTheNoiseFalls()
        {
            Assert.AreEqual(2, SpriteFlicker.FlickerLevel(0.49f, Brightest, FirstFlicker, 0.5f), "just under: one level");
            Assert.AreEqual(2, SpriteFlicker.FlickerLevel(0.25f, Brightest, FirstFlicker, 0.5f), "halfway: still one");
            Assert.AreEqual(1, SpriteFlicker.FlickerLevel(0.24f, Brightest, FirstFlicker, 0.5f), "past halfway: two");
            Assert.AreEqual(1, SpriteFlicker.FlickerLevel(0f, Brightest, FirstFlicker, 0.5f), "bottom: the dimmest flicker level");
        }

        [Test]
        public void Flicker_NeverLeavesTheFlickerLevels()
        {
            for (float noise = -0.2f; noise <= 1.2f; noise += 0.01f)
            {
                int level = SpriteFlicker.FlickerLevel(noise, Brightest, FirstFlicker, 0.7f);
                Assert.That(level, Is.InRange(FirstFlicker, Brightest), $"noise {noise}");
            }
        }

        [Test]
        public void Flicker_FullySteady_NeverDips()
        {
            Assert.AreEqual(Brightest, SpriteFlicker.FlickerLevel(0f, Brightest, FirstFlicker, 1f));
        }

        [Test]
        public void Flicker_OneFlickerLevel_StaysOnIt()
        {
            Assert.AreEqual(Brightest, SpriteFlicker.FlickerLevel(0f, Brightest, Brightest, 0.5f));
        }

        [Test]
        public void Flicker_FromTheFirstFrame_ReachesTheDimmestOnlyAtTheBottom()
        {
            // A fire's frames (the forge's chimney: four, all of them flickering): 0 is the deepest dip.
            Assert.AreEqual(3, SpriteFlicker.FlickerLevel(0.6f, 3, 0, 0.4f), "in the steady share");
            Assert.AreEqual(2, SpriteFlicker.FlickerLevel(0.5f, 3, 0, 0.4f), "just under it");
            Assert.AreEqual(0, SpriteFlicker.FlickerLevel(0.1f, 3, 0, 0.4f), "near the bottom");
        }
    }
}
