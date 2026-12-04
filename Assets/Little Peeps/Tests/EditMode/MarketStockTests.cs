using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The market's restock clock (MarketStock): an item comes back every secondsPerItem while the stalls have
    // room, a sale doesn't set the clock back, and full stalls restock nothing in advance. The clock is driven by
    // hand (Restock) instead of by frames, and a sale is the Paid the source would send. Builds a GameObject, so
    // Editor Test Runner only.
    public class MarketStockTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float SecondsPerItem = 4f;   // and every time below a sum of halves: exact in floats
        private const int Capacity = 3;

        private GameObject go;
        private MarketStock stock;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Market");
            stock = go.AddComponent<MarketStock>();   // [RequireComponent] pulls in the source
            typeof(MarketStock).GetField("secondsPerItem", PrivateInstance).SetValue(stock, SecondsPerItem);
            typeof(MarketStock).GetField("capacity", PrivateInstance).SetValue(stock, Capacity);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        private void Restock(float seconds)
            => typeof(MarketStock).GetMethod("Restock", PrivateInstance).Invoke(stock, new object[] { seconds });

        private void Sell() => typeof(MarketStock).GetMethod("OnPaid", PrivateInstance).Invoke(stock, null);

        private float Progress => (float)typeof(MarketStock).GetField("progress", PrivateInstance).GetValue(stock);

        [Test]
        public void ANewMarket_OpensWithBareStalls() => Assert.That(stock.Stocked, Is.Zero);

        [Test]
        public void AnItem_ComesBack_EverySecondsPerItem()
        {
            Restock(SecondsPerItem - 0.5f);
            Assert.That(stock.Stocked, Is.Zero);

            Restock(0.5f);
            Assert.That(stock.Stocked, Is.EqualTo(1));
        }

        [Test]
        public void ALongFrame_NeverRestocksPastWhatTheStallsHold()
        {
            Restock(SecondsPerItem * 100f);

            Assert.That(stock.Stocked, Is.EqualTo(Capacity));
            Assert.That(Progress, Is.Zero, "full stalls bank nothing toward the next item");
        }

        // Steady trade still gets an item back every secondsPerItem: the sale leaves the clock where it was.
        [Test]
        public void ASale_DoesNotSetTheClockBack()
        {
            Restock(SecondsPerItem + 2.5f);
            Assert.That(stock.Stocked, Is.EqualTo(1), "sanity");

            Sell();
            Assert.That(stock.Stocked, Is.Zero);
            Assert.That(Progress, Is.EqualTo(2.5f));

            Restock(SecondsPerItem - 2.5f);
            Assert.That(stock.Stocked, Is.EqualTo(1));
        }

        // While full the clock stands, so the first item after a sale from full stalls takes a whole restock.
        [Test]
        public void FullStalls_RestockNothingInAdvance()
        {
            Restock(SecondsPerItem * Capacity);
            Restock(SecondsPerItem * 10f);
            Assert.That(stock.Stocked, Is.EqualTo(Capacity), "sanity");

            Sell();
            Restock(SecondsPerItem - 0.5f);
            Assert.That(stock.Stocked, Is.EqualTo(Capacity - 1));

            Restock(0.5f);
            Assert.That(stock.Stocked, Is.EqualTo(Capacity));
        }

        [Test]
        public void BareStalls_SellNothing()
        {
            Sell();

            Assert.That(stock.Stocked, Is.Zero);
        }
    }
}
