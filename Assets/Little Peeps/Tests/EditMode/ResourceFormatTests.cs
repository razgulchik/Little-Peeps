using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // The amount labels: tenths below 100, whole numbers to 9999, then ≤ 4 digits + a suffix. Always
    // floored. A fixed amount (price) drops a trailing ".0", the live balance keeps it.
    public class ResourceFormatTests
    {
        [TestCase(0f, "0")]
        [TestCase(0.5f, "0.5")]
        [TestCase(7.59f, "7.5")]
        [TestCase(42.98f, "42.9")]
        [TestCase(50f, "50")]
        [TestCase(99.99f, "99.9")]
        [TestCase(100f, "100")]
        [TestCase(100.6f, "100")]
        [TestCase(9999.9f, "9999")]
        [TestCase(10000f, "10k")]
        [TestCase(12345f, "12k")]
        [TestCase(1256000f, "1256k")]
        [TestCase(9999999f, "9999k")]
        [TestCase(12000000f, "12M")]
        public void Abbreviate_FixedAmount(float value, string expected)
        {
            Assert.That(ResourceFormat.Abbreviate(value), Is.EqualTo(expected));
        }

        [TestCase(0f, "0.0")]
        [TestCase(7f, "7.0")]
        [TestCase(15f, "15.0")]
        [TestCase(42.98f, "42.9")]
        [TestCase(99.99f, "99.9")]
        [TestCase(100f, "100")]
        [TestCase(12345f, "12k")]
        public void AbbreviateBalance_KeepsZeroTenthBelow100(float value, string expected)
        {
            Assert.That(ResourceFormat.AbbreviateBalance(value), Is.EqualTo(expected));
        }

        // A wallet that has 0.3 after adding 0.1 three times holds a float a hair under 0.3; the label
        // must still say what the player earned, not one tenth less.
        [Test]
        public void AccumulatedTenths_DoNotFloorShort()
        {
            float sum = 0f;
            for (int i = 0; i < 3; i++) sum += 0.1f;

            Assert.That(ResourceFormat.AbbreviateBalance(sum), Is.EqualTo("0.3"));
        }

        // Russian / German system locales use a comma — the label must not change with the player's OS.
        [Test]
        public void DecimalSeparator_IsAlwaysDot()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
                Assert.That(ResourceFormat.Abbreviate(2.5f), Is.EqualTo("2.5"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = saved;
            }
        }
    }
}
