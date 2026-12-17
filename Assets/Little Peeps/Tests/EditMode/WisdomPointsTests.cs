using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The HUD's wisdom counter promises what the Ancestral Wisdom screen will open with
    // (PrestigeSystem.PointsWith): the free points and what the run has earned so far. CashIn decides what that
    // really is, so the two are held against each other here.
    //
    // The formula is PrestigeSystem's own default: a point per age, a point per 5 minutes, a harvest of nothing.
    public class WisdomPointsTests
    {
        private GameObject host;
        private PrestigeSystem prestige;
        private MetaContext meta;

        [SetUp]
        public void SetUp()
        {
            meta = new MetaContext { prestigePoints = 10 };
            Assert.That(meta.TryTake("taken", 4), Is.True);   // 6 left free

            host = new GameObject("Prestige");
            prestige = host.AddComponent<PrestigeSystem>();
            prestige.Initialize(meta);
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private static RunContext Run(int agesBought, double minutes) =>
            new() { currentAge = RunContext.FirstAge + agesBought, playSeconds = minutes * 60.0 };

        [Test]
        public void AFreshRunAddsNothingToTheFreePoints() =>
            Assert.That(prestige.PointsWith(Run(0, 0)), Is.EqualTo(6));

        [Test]
        public void WithoutARun_ItIsTheFreePoints() =>
            Assert.That(prestige.PointsWith(null), Is.EqualTo(6));

        [Test]
        public void ItGrowsWithTheAgesAndTheTimePlayed() =>
            Assert.That(prestige.PointsWith(Run(2, 11)), Is.EqualTo(6 + 2 + 2));

        [Test]
        public void AgesAlreadyPaidForAddNothing()
        {
            meta.agePointsAwarded = 2;

            Assert.That(prestige.PointsWith(Run(2, 0)), Is.EqualTo(6));
            Assert.That(prestige.PointsWith(Run(3, 0)), Is.EqualTo(7));
        }

        [Test]
        public void CashingInLeavesFreeExactlyWhatItShowed()
        {
            RunContext run = Run(2, 11);
            int shown = prestige.PointsWith(run);

            Assert.That(prestige.CashIn(run), Is.True);

            Assert.That(prestige.FreePoints, Is.EqualTo(shown));
        }

        // The finished run stays the current one under the meta screen: its time must not be counted twice.
        [Test]
        public void ABankedRunIsNotCountedAgain()
        {
            RunContext run = Run(2, 11);
            prestige.CashIn(run);

            Assert.That(prestige.PointsWith(run), Is.EqualTo(prestige.FreePoints));
            Assert.That(prestige.PointsWith(Run(0, 5)), Is.EqualTo(prestige.FreePoints + 1), "the next run counts");
        }
    }
}
