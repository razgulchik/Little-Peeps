using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The first run's pure geometry and wording (TutorialLayout): which way the house aims its peep, the cells
    // on that line, how a price reads on the goal line. Runs offline too — no scene, no native call.
    public class TutorialLayoutTests
    {
        private const float Reach = 6f;
        private const float Corridor = 1f;

        [Test]
        public void TheAim_IsTheSideWithMostFeaturesAhead()
        {
            var exits = new List<Vector2> { Vector2.right, Vector2.up, Vector2.left };
            var targets = new List<Vector2> { new(0f, 2f), new(0.5f, 4f), new(3f, 0f) };

            Assert.That(TutorialLayout.BestDirection(exits, Vector2.zero, targets, Reach, Corridor), Is.EqualTo(1));
        }

        // Up has one feature too far and one too wide of the line; right has one in its corridor.
        [Test]
        public void TheAim_CountsOnlyWhatIsInReach_AndInTheCorridor()
        {
            var exits = new List<Vector2> { Vector2.right, Vector2.up };
            var targets = new List<Vector2> { new(0f, 7f), new(2f, 3f), new(3f, 0.5f) };

            Assert.That(TutorialLayout.BestDirection(exits, Vector2.zero, targets, Reach, Corridor), Is.EqualTo(0));
        }

        // One feature on each side: neither counts the one behind it, so they tie, and the first side wins.
        [Test]
        public void TheAim_IgnoresWhatIsBehind_AndATieGoesToTheFirstSide()
        {
            var exits = new List<Vector2> { Vector2.right, Vector2.left };
            var targets = new List<Vector2> { new(-2f, 0f), new(2f, 0f) };

            Assert.That(TutorialLayout.BestDirection(exits, Vector2.zero, targets, Reach, Corridor), Is.EqualTo(0));
        }

        [Test]
        public void ASealedInHouse_HasNoAim()
        {
            Assert.That(TutorialLayout.BestDirection(new List<Vector2>(), Vector2.zero, new List<Vector2> { Vector2.one },
                                                     Reach, Corridor), Is.EqualTo(-1));
        }

        [Test]
        public void TheLine_AlongARow_IsItsCells_NearestFirst()
        {
            var grid = new IslandGrid(1f);

            var cells = TutorialLayout.CellsAlong(grid, grid.GridToWorld(Vector2Int.zero), Vector2.right, 0f, 3f);

            Assert.That(cells, Is.EqualTo(new[] { new Vector2Int(0, 0), new(1, 0), new(2, 0), new(3, 0) }));
        }

        // A slanted line: each cell once, and no cell it crosses left out — the next one always touches the last.
        [Test]
        public void TheLine_OnASlant_HasEachCellOnce_AndSkipsNone()
        {
            var grid = new IslandGrid(1f);

            var cells = TutorialLayout.CellsAlong(grid, grid.GridToWorld(Vector2Int.zero), new Vector2(0.6f, 0.8f), 0f, 5f);

            Assert.That(cells[0], Is.EqualTo(Vector2Int.zero));
            Assert.That(cells, Is.Unique);
            for (int i = 1; i < cells.Count; i++)
            {
                var step = cells[i] - cells[i - 1];
                Assert.That(Mathf.Max(Mathf.Abs(step.x), Mathf.Abs(step.y)), Is.EqualTo(1), $"{cells[i - 1]} → {cells[i]}");
            }
        }

        [Test]
        public void TheAmounts_AreWhatIsHeld_OverWhatIsAsked_WholeAndCapped()
        {
            var asked = new List<ResourceCost>
            {
                new() { resourceType = ResourceType.Food, amount = 3f },
                new() { resourceType = ResourceType.Wood, amount = 4f },
            };
            var held = new Dictionary<ResourceType, float> { [ResourceType.Food] = 1.7f, [ResourceType.Wood] = 9f };

            Assert.That(TutorialLayout.Amounts(asked, t => held[t]), Is.EqualTo("Food 1/3, Wood 4/4"));
        }

        [Test]
        public void NothingAsked_ReadsAsNothing()
        {
            Assert.That(TutorialLayout.Amounts(null, _ => 0f), Is.Empty);
            Assert.That(TutorialLayout.Amounts(new List<ResourceCost>(), _ => 0f), Is.Empty);
        }
    }

    // The game's own answers when no first run directs it: everything allowed, nothing aimed, nothing fixed, the
    // whole HUD shown. Every system falls back on these, so a change here changes the normal game.
    public class PlayRulesTests
    {
        [Test]
        public void TheGamesOwnRules_AllowEverything_AndFixNothing()
        {
            var rules = PlayRules.Normal;

            Assert.That(rules.StaminaDrains, Is.True);
            Assert.That(rules.TiredWalkIn, Is.True, "a tired unit goes home by itself");
            Assert.That(rules.TryLaunchDirection(Vector2Int.zero, out _), Is.False, "the house launches at random");
            Assert.That(rules.IsBuildable(null), Is.True);
            Assert.That(rules.AllowsCell(null, Vector2Int.zero), Is.True);
            Assert.That(rules.CanSell, Is.True);
            Assert.That(rules.OfferingClockRuns, Is.True);
            Assert.That(rules.OfferingMayEnd(canOffer: false), Is.True, "a short offering ends on time");
            Assert.That(rules.CanAdvanceAge, Is.True);
            Assert.That(rules.FixedPerkOffer, Is.Null, "the perks are rolled");
            Assert.That(rules.IsPerkPickable(null), Is.True);
            Assert.That(rules.IsZonePickable(null), Is.True);
            Assert.That(rules.CanFaceWrath(canOffer: true), Is.True);
            Assert.That(rules.IsUpgradePickable(null), Is.True);
            Assert.That(rules.CanReturnUpgrade(null), Is.True);
            Assert.That(rules.CanStartNextIsland, Is.True);
            foreach (HudPart part in System.Enum.GetValues(typeof(HudPart)))
                Assert.That(rules.IsHudShown(part), Is.True, part.ToString());
        }
    }

    // The first run hurries a step that drags on: a pace on top of Run and Freeze, which must outlast the
    // screens that freeze the game in between. Time.timeScale is native, so these run in the Test Runner.
    public class GameTimePaceTests
    {
        private float originalScale;

        [SetUp]
        public void SetUp()
        {
            originalScale = Time.timeScale;
            GameTime.SetPace(1f, 0f);
            GameTime.Run();
        }

        [TearDown]
        public void TearDown()
        {
            GameTime.SetPace(1f, 0f);
            GameTime.Run();
            Time.timeScale = originalScale;
        }

        [Test]
        public void APace_OutlastsAFreeze_AndComesBackWithTheRun()
        {
            GameTime.SetPace(2f, 0f);
            Assert.That(Time.timeScale, Is.EqualTo(2f));

            GameTime.Freeze();
            Assert.That(Time.timeScale, Is.Zero);

            GameTime.Run();
            Assert.That(Time.timeScale, Is.EqualTo(2f));
        }

        [Test]
        public void APaceSetWhileFrozen_WaitsForTheRun()
        {
            GameTime.Freeze();
            GameTime.SetPace(2f, 0f);
            Assert.That(Time.timeScale, Is.Zero, "a frozen game stays frozen");

            GameTime.Run();
            Assert.That(Time.timeScale, Is.EqualTo(2f));
            Assert.That(GameTime.Pace, Is.EqualTo(2f));
        }
    }
}
