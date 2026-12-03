using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // The lit house's two rules that are pure numbers: where the candle burns for a noise value
    // (HouseView.FlickerLevel), and how far under the house sprite its shadow goes once the windows are cut out
    // and the light and the insides are drawn under it (SpriteShadow.OrdersBehind).
    public class HouseViewTests
    {
        // Four light levels, the candle flickering over the top three: brightest 3, dimmest flicker level 1.
        private const int Brightest = 3;
        private const int FirstFlicker = 1;

        [Test]
        public void Flicker_AtOrAboveTheSteadyShare_BurnsAtTheBrightest()
        {
            Assert.AreEqual(Brightest, HouseView.FlickerLevel(0.5f, Brightest, FirstFlicker, 0.5f));
            Assert.AreEqual(Brightest, HouseView.FlickerLevel(0.9f, Brightest, FirstFlicker, 0.5f));
            Assert.AreEqual(Brightest, HouseView.FlickerLevel(1.1f, Brightest, FirstFlicker, 0.5f), "noise past 1");
        }

        [Test]
        public void Flicker_BelowTheSteadyShare_DipsDeeperAsTheNoiseFalls()
        {
            Assert.AreEqual(2, HouseView.FlickerLevel(0.49f, Brightest, FirstFlicker, 0.5f), "just under: one level");
            Assert.AreEqual(2, HouseView.FlickerLevel(0.25f, Brightest, FirstFlicker, 0.5f), "halfway: still one");
            Assert.AreEqual(1, HouseView.FlickerLevel(0.24f, Brightest, FirstFlicker, 0.5f), "past halfway: two");
            Assert.AreEqual(1, HouseView.FlickerLevel(0f, Brightest, FirstFlicker, 0.5f), "bottom: the dimmest flicker level");
        }

        [Test]
        public void Flicker_NeverLeavesTheFlickerLevels()
        {
            for (float noise = -0.2f; noise <= 1.2f; noise += 0.01f)
            {
                int level = HouseView.FlickerLevel(noise, Brightest, FirstFlicker, 0.7f);
                Assert.That(level, Is.InRange(FirstFlicker, Brightest), $"noise {noise}");
            }
        }

        [Test]
        public void Flicker_FullySteady_NeverDips()
        {
            Assert.AreEqual(Brightest, HouseView.FlickerLevel(0f, Brightest, FirstFlicker, 1f));
        }

        [Test]
        public void Flicker_OneFlickerLevel_StaysOnIt()
        {
            Assert.AreEqual(Brightest, HouseView.FlickerLevel(0f, Brightest, Brightest, 0.5f));
        }

        [Test]
        public void Shadow_WhereTheSpriteIsTheLowestArt_IsOneStepUnder()
        {
            Assert.AreEqual(1, SpriteShadow.OrdersBehind(0, 0), "outside a group, or the group's base");
            Assert.AreEqual(1, SpriteShadow.OrdersBehind(5, 5));
        }

        [Test]
        public void Shadow_OverLayersInTheGroup_GoesUnderAllOfThem()
        {
            // The house: insides 0, light 1, the house with its cut-outs 2 — the shadow lands at -1.
            Assert.AreEqual(3, SpriteShadow.OrdersBehind(2, 0));
            Assert.AreEqual(-1, 2 - SpriteShadow.OrdersBehind(2, 0));
        }
    }
}
