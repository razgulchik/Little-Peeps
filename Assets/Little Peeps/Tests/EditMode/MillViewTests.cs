using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // The crates in the mill's yard as numbers (MillView.CratesFor): as many crates as the art has room for mean
    // a full mill, the first sack already brings one, and the last crate comes only with the last sack.
    public class MillViewTests
    {
        private const int Capacity = 5;

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 2)]
        [TestCase(5, 3)]
        public void ThreeCrates_FillWithTheSacks(int stored, int expected)
        {
            Assert.That(MillView.CratesFor(stored, Capacity, 3), Is.EqualTo(expected));
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 3)]
        [TestCase(5, 4)]
        public void FourCrates_FillWithTheSacks(int stored, int expected)
        {
            Assert.That(MillView.CratesFor(stored, Capacity, 4), Is.EqualTo(expected));
        }

        [Test]
        public void EveryCrate_OnlyWhenFull()
        {
            for (int crates = 2; crates <= 8; crates++)
            {
                Assert.That(MillView.CratesFor(Capacity, Capacity, crates), Is.EqualTo(crates), $"{crates} crates, full");
                Assert.That(MillView.CratesFor(Capacity - 1, Capacity, crates), Is.LessThan(crates),
                            $"{crates} crates, one sack short");
            }
        }

        [Test]
        public void NeverMoreThanTheYardHolds()
        {
            Assert.That(MillView.CratesFor(99, Capacity, 3), Is.EqualTo(3));
            Assert.That(MillView.CratesFor(1, 1, 3), Is.EqualTo(3), "a one-sack mill is full with its one sack");
        }

        [Test]
        public void MoreCratesThanSacks_StillFillsInOrder()
        {
            int previous = 0;
            for (int stored = 0; stored <= Capacity; stored++)
            {
                int now = MillView.CratesFor(stored, Capacity, 8);
                Assert.That(now, Is.GreaterThanOrEqualTo(previous), $"{stored} sacks");
                previous = now;
            }
            Assert.That(previous, Is.EqualTo(8));
        }
    }
}
