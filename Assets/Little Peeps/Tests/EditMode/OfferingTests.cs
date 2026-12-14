using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The schedule's rules: which quota a cycle asks for, how it grows past the authored list, how long a
    // cycle lasts, which cycles are special. Pure statics on plain lists, so these run in the offline
    // harness too.
    public class OfferingScheduleTests
    {
        private static OfferingQuota Q(params (ResourceType type, float amount)[] entries)
        {
            var q = new OfferingQuota();
            foreach (var (type, amount) in entries)
                q.resources.Add(new ResourceCost { resourceType = type, amount = amount });
            return q;
        }

        private static readonly List<OfferingQuota> Cycles = new()
        {
            Q((ResourceType.Wood, 10)),
            Q((ResourceType.Wood, 20), (ResourceType.Food, 10)),
        };

        [Test]
        public void InsideTheList_TheCycleGetsItsOwnEntry()
        {
            var first = OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 1);
            Assert.That(first.Count, Is.EqualTo(1));
            Assert.That(first[0].resourceType, Is.EqualTo(ResourceType.Wood));
            Assert.That(first[0].amount, Is.EqualTo(10f));

            var second = OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 2);
            Assert.That(second.Count, Is.EqualTo(2));
            Assert.That(second[1].resourceType, Is.EqualTo(ResourceType.Food));
        }

        [Test]
        public void PastTheList_TheLastSetRepeats_GrowingOncePerCycle()
        {
            var third = OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 3);    // one past: × 1.5
            Assert.That(third[0].amount, Is.EqualTo(30f));
            Assert.That(third[1].amount, Is.EqualTo(15f));

            var fourth = OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 4);   // two past: × 2.25
            Assert.That(fourth[0].amount, Is.EqualTo(45f));
            Assert.That(fourth[1].amount, Is.EqualTo(23f), "rounded UP to whole units");
        }

        [Test]
        public void TheQuotaIsACopy_ChangingItLeavesTheScheduleAlone()
        {
            var quota = OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 1);
            quota[0].amount = 999f;

            Assert.That(Cycles[0].resources[0].amount, Is.EqualTo(10f));
        }

        [Test]
        public void NothingAuthored_OrNoCycleYet_AsksForNothing()
        {
            Assert.That(OfferingScheduleDef.QuotaFor(new List<OfferingQuota>(), 1.5f, 1), Is.Empty);
            Assert.That(OfferingScheduleDef.QuotaFor(null, 1.5f, 1), Is.Empty);
            Assert.That(OfferingScheduleDef.QuotaFor(Cycles, 1.5f, 0), Is.Empty);
        }

        // An empty or zero line is a half-finished row in the table, not a demand for nothing.
        [Test]
        public void EmptyLines_AreSkipped()
        {
            var cycles = new List<OfferingQuota> { Q((ResourceType.Wood, 0), (ResourceType.Food, 5)) };
            cycles[0].resources.Add(null);

            var quota = OfferingScheduleDef.QuotaFor(cycles, 1.5f, 1);
            Assert.That(quota.Count, Is.EqualTo(1));
            Assert.That(quota[0].resourceType, Is.EqualTo(ResourceType.Food));
        }

        private static OfferingQuota Lasting(int segments) => new OfferingQuota { segments = segments };

        [Test]
        public void RepeatedResources_AreOneFullDemand_WithoutChangingTheAsset()
        {
            var cycles = new List<OfferingQuota>
            {
                Q((ResourceType.Food, 15), (ResourceType.Wood, 5), (ResourceType.Food, 15)),
            };
            var quota = OfferingScheduleDef.QuotaFor(cycles, 1.25f, 1);

            Assert.That(quota.Count, Is.EqualTo(2));
            Assert.That(quota[0].resourceType, Is.EqualTo(ResourceType.Food));
            Assert.That(quota[0].amount, Is.EqualTo(30f));
            Assert.That(quota[1].amount, Is.EqualTo(5f));
            Assert.That(cycles[0].resources[0].amount, Is.EqualTo(15f));
        }

        [Test]
        public void RepeatedResources_GrowAndRoundAfterCombining()
        {
            var cycles = new List<OfferingQuota> { Q((ResourceType.Food, 1), (ResourceType.Food, 1)) };
            var quota = OfferingScheduleDef.QuotaFor(cycles, 1.25f, 2);

            Assert.That(quota.Count, Is.EqualTo(1));
            Assert.That(quota[0].amount, Is.EqualTo(3f), "ceil(2 x 1.25), not two separately rounded rows");
        }

        [Test]
        public void EachCycle_LastsItsOwnSegments_AndPastTheList_TheLastLengthRepeats()
        {
            var cycles = new List<OfferingQuota> { Lasting(6), Lasting(10) };

            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 1), Is.EqualTo(6));
            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 2), Is.EqualTo(10));
            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 3), Is.EqualTo(10), "only the quota grows past the list");
            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 7), Is.EqualTo(10));
        }

        // One segment is one fixed stretch of time, so the strip moves at one speed whatever the cycle.
        [Test]
        public void ACycleLasts_ItsSegments_TimesTheSegmentLength()
        {
            var cycles = new List<OfferingQuota> { Lasting(6), Lasting(10) };

            Assert.That(OfferingScheduleDef.SecondsFor(cycles, 10f, 1), Is.EqualTo(60f));
            Assert.That(OfferingScheduleDef.SecondsFor(cycles, 10f, 2), Is.EqualTo(100f));
        }

        [Test]
        public void NothingAuthored_OrNoCycleYet_LastsNothing()
        {
            Assert.That(OfferingScheduleDef.SegmentsFor(new List<OfferingQuota>(), 1), Is.EqualTo(0));
            Assert.That(OfferingScheduleDef.SegmentsFor(null, 1), Is.EqualTo(0));
            Assert.That(OfferingScheduleDef.SegmentsFor(new List<OfferingQuota> { Lasting(6) }, 0), Is.EqualTo(0));
        }

        // The strip's years run on from the run's start: a cycle starts where all the ones before it ended.
        [Test]
        public void ACycleStarts_WhereTheOnesBeforeItEnded_PastTheListToo()
        {
            var cycles = new List<OfferingQuota> { Lasting(6), Lasting(10) };

            Assert.That(OfferingScheduleDef.StartSegmentFor(cycles, 1), Is.EqualTo(0));
            Assert.That(OfferingScheduleDef.StartSegmentFor(cycles, 2), Is.EqualTo(6));
            Assert.That(OfferingScheduleDef.StartSegmentFor(cycles, 3), Is.EqualTo(16));
            Assert.That(OfferingScheduleDef.StartSegmentFor(cycles, 5), Is.EqualTo(36), "the last length repeats");
            Assert.That(OfferingScheduleDef.StartSegmentFor(null, 3), Is.EqualTo(0));
        }

        // A cycle of no time would be over the moment it began — every frame, for ever.
        [Test]
        public void AZeroLengthCycle_LastsOneSegment()
        {
            var cycles = new List<OfferingQuota> { Lasting(0), Lasting(-3) };

            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 1), Is.EqualTo(1));
            Assert.That(OfferingScheduleDef.SegmentsFor(cycles, 2), Is.EqualTo(1));
        }

        [Test]
        public void EveryThirdCycle_IsSpecial()
        {
            Assert.That(OfferingScheduleDef.IsSpecialCycle(1, 3), Is.False);
            Assert.That(OfferingScheduleDef.IsSpecialCycle(2, 3), Is.False);
            Assert.That(OfferingScheduleDef.IsSpecialCycle(3, 3), Is.True);
            Assert.That(OfferingScheduleDef.IsSpecialCycle(6, 3), Is.True);
        }

        [Test]
        public void ZeroEvery_MeansNoSpecialCycles()
        {
            Assert.That(OfferingScheduleDef.IsSpecialCycle(3, 0), Is.False);
            Assert.That(OfferingScheduleDef.IsSpecialCycle(0, 3), Is.False);
        }
    }

    // The cycle clock against the run's play time. A run can only end where a cycle ends, and a cycle may end
    // exactly on a paid interval: the two clocks count the same frames, so the cycle must never be over while
    // the play time is still a moment short. A float cycle clock was, at these frame rates.
    public class OfferingClockTests
    {
        private GameObject go;
        private OfferingScheduleDef schedule;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Offering clock test");
            schedule = ScriptableObject.CreateInstance<OfferingScheduleDef>();
            schedule.segmentSeconds = 10f;
            foreach (int segments in new[] { 9, 12, 15, 12, 12 })   // ten minutes in all
                schedule.cycles.Add(new OfferingQuota { segments = segments });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(schedule);
        }

        [TestCase(57)]
        [TestCase(60)]
        [TestCase(75)]
        [TestCase(144)]
        [TestCase(324)]
        public void ARunThatEndsOnAnInterval_IsPaidForIt(int framesPerSecond)
        {
            var run = new RunContext();
            var offerings = go.AddComponent<OfferingSystem>();
            offerings.UseSchedule(schedule);
            offerings.Initialize(run);

            // Frame by frame, both clocks on the same delta time — GameplayContainerState's Tick.
            float deltaTime = 1f / framesPerSecond;
            while (run.offeringCycle <= schedule.cycles.Count)
            {
                run.playSeconds += deltaTime;
                offerings.Advance(deltaTime);
                if (offerings.IsOver) offerings.NextCycle();
            }

            var formula = new PrestigeFormula { minutesPerInterval = 5f, pointsPerInterval = 1 };
            Assert.That(formula.TimePoints(run), Is.EqualTo(2), $"{run.playSeconds:0.0000} s played");
        }

        // The first run holds a short offering at its last moment (IPlayRules.OfferingMayEnd): however long it
        // is held, the cycle is not over, and it ends on the first frame it is let go.
        [Test]
        public void AHeldCycle_NeverEnds_UntilItIsLetGo()
        {
            var run = new RunContext();
            var offerings = go.AddComponent<OfferingSystem>();
            offerings.UseSchedule(schedule);
            offerings.Initialize(run);

            for (int frame = 0; frame < 3000; frame++) offerings.Advance(0.1f, mayEnd: false);   // 300 s; the cycle is 90

            Assert.That(offerings.IsOver, Is.False);
            Assert.That(offerings.Held, Is.True);

            offerings.Advance(0.1f);

            Assert.That(offerings.IsOver, Is.True);
            Assert.That(offerings.Held, Is.False);
        }

        // The first run starts its first cycle late (TutorialDirector): the clock is moved on to the time asked
        // for, and the cycle then runs out that much later.
        [Test]
        public void LeaveAtMost_MovesTheClockOn_ToTheTimeLeftAskedFor()
        {
            var run = new RunContext();
            var offerings = go.AddComponent<OfferingSystem>();
            offerings.UseSchedule(schedule);
            offerings.Initialize(run);

            offerings.LeaveAtMost(45f);

            Assert.That(offerings.TimeLeft, Is.EqualTo(45f).Within(1e-3f));
            Assert.That(offerings.IsOver, Is.False);
        }

        // A run picked up again with less time left keeps it: the clock is never turned back.
        [Test]
        public void LeaveAtMost_NeverTurnsTheClockBack()
        {
            var run = new RunContext();
            var offerings = go.AddComponent<OfferingSystem>();
            offerings.UseSchedule(schedule);
            offerings.Initialize(run);
            offerings.Advance(70f);

            offerings.LeaveAtMost(45f);

            Assert.That(offerings.TimeLeft, Is.EqualTo(offerings.Duration - 70f).Within(1e-3f));
        }
    }

    // The end-of-cycle window freezes the game and waits, so a path that reaches it with no way to answer
    // is a softlock — and one that ends the run unasked is worse. Only the refusal paths are pinned, for
    // PerkSelectionStateTests' reason: the rest hangs off RunManager.CurrentRun, which only StartNewRun fills.
    public class OfferingEndStateTests
    {
        private float originalTimeScale;

        [SetUp]
        public void SetUp() => originalTimeScale = Time.timeScale;

        [TearDown]
        public void TearDown() => Time.timeScale = originalTimeScale;

        private static OfferingEndState Build(StateMachine fsm, PlayingState playing) =>
            new OfferingEndState(fsm, null, null, null, null, playing, null, null);

        [Test]
        public void WithNothingWired_ItHandsControlBackToPlaying_WithoutFreezing()
        {
            Time.timeScale = 1f;
            var fsm = new StateMachine();
            var playing = new PlayingState();
            var end = Build(fsm, playing);

            fsm.ChangeState(end);
            Assert.That(fsm.Current, Is.SameAs(end), "Enter must not change state from inside itself.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Enter froze the game on a path it cannot finish.");

            fsm.Tick();
            Assert.That(fsm.Current, Is.SameAs(playing));
        }

        [Test]
        public void LeavingAlwaysUnfreezesTheGame()
        {
            var fsm = new StateMachine();
            var playing = new PlayingState();
            var end = Build(fsm, playing);

            fsm.ChangeState(end);
            Time.timeScale = 0f;            // as if the window had gone up normally

            fsm.ChangeState(playing);

            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
