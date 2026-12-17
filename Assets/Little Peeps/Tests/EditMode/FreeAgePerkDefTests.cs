using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The perk that makes the next expansion free: it only adds to the run's count of free ages. How that count
    // pays for an age is pinned in FreeAgeUpgradeDefTests, for the meta perk feeding the same count.
    public class FreeAgePerkDefTests
    {
        private FreeAgePerkDef perk;
        private RunContext run;

        [SetUp]
        public void SetUp()
        {
            perk = ScriptableObject.CreateInstance<FreeAgePerkDef>();
            run = new RunContext();
        }

        [TearDown]
        public void TearDown()
        {
            if (perk != null) Object.DestroyImmediate(perk);
        }

        [Test]
        public void TakingIt_GivesOneFreeAge()
        {
            run.TakePerk(perk);

            Assert.That(run.freeAgesLeft, Is.EqualTo(1));
        }

        // A free age the run still holds from the meta perk is not lost.
        [Test]
        public void ItAddsToTheFreeAgesTheRunHas()
        {
            run.freeAgesLeft = 1;

            run.TakePerk(perk);

            Assert.That(run.freeAgesLeft, Is.EqualTo(2));
        }

        // The age moves when the player buys it: when and where to expand stays their choice.
        [Test]
        public void TakingIt_DoesNotMoveTheAge()
        {
            run.TakePerk(perk);

            Assert.That(run.currentAge, Is.EqualTo(RunContext.FirstAge));
        }

        [Test]
        public void ItIsTakenOnceARun()
        {
            run.TakePerk(perk);
            run.TakePerk(perk);

            Assert.That(run.freeAgesLeft, Is.EqualTo(1));
        }
    }
}
