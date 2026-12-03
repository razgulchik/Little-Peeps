using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // The lit house's rule that is pure numbers: how far under the house sprite its shadow goes once the windows
    // are cut out and the light and the insides are drawn under it (SpriteShadow.OrdersBehind). Where the candle
    // burns for a noise value is the shared flicker rule — SpriteFlickerTests.
    public class HouseViewTests
    {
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
