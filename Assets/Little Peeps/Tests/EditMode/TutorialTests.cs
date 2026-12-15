using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The first run's sums and wording (TutorialLayout): what several copies of a structure cost together, whether
    // the stock covers it, how a price reads on the goal line. Runs offline too — no scene, no native call.
    public class TutorialLayoutTests
    {
        private static StructureDef Priced(ResourceType type, float amount, float stepFlat, float stepPercent)
        {
            var def = ScriptableObject.CreateInstance<StructureDef>();
            def.cost = new List<ResourceCost> { new() { resourceType = type, amount = amount } };
            def.costStepFlat = stepFlat;
            def.costStepPercent = stepPercent;
            return def;
        }

        // Each copy at its own price: the second is dearer than the first, so two do not cost twice the first.
        [Test]
        public void ThePriceOfSeveral_GrowsWithEachOfThem()
        {
            var wheat = Priced(ResourceType.Wood, 2f, 0.5f, 0.12f);
            var price = new List<ResourceCost>();

            TutorialLayout.AddPrice(price, wheat, standing: 0, more: 2);

            Assert.That(price.Count, Is.EqualTo(1));
            Assert.That(price[0].amount, Is.EqualTo(wheat.CostAt(0, 0) + wheat.CostAt(0, 1)));
            Assert.That(price[0].amount, Is.GreaterThan(2f * wheat.CostAt(0, 0)));
        }

        [Test]
        public void ThePrice_HasOneRowForAResource_InTheirOrder()
        {
            var price = new List<ResourceCost>();

            TutorialLayout.AddPrice(price, Priced(ResourceType.Wood, 2f, 0f, 0f), 0, 1);
            TutorialLayout.AddPrice(price, Priced(ResourceType.Food, 3f, 0f, 0f), 0, 1);
            TutorialLayout.AddPrice(price, Priced(ResourceType.Wood, 4f, 0f, 0f), 0, 1);
            TutorialLayout.AddPrice(price, Priced(ResourceType.Stone, 4f, 0f, 0f), 0, 0);

            Assert.That(price.ConvertAll(c => (c.resourceType, c.amount)),
                        Is.EqualTo(new[] { (ResourceType.Food, 3f), (ResourceType.Wood, 6f) }));
        }

        [Test]
        public void TheStock_CoversAPrice_OnlyWithAllOfIt()
        {
            var asked = new List<ResourceCost>
            {
                new() { resourceType = ResourceType.Food, amount = 5f },
                new() { resourceType = ResourceType.Wood, amount = 5f },
            };

            Assert.That(TutorialLayout.Covers(asked, _ => 5f), Is.True);
            Assert.That(TutorialLayout.Covers(asked, t => t == ResourceType.Food ? 9f : 4.5f), Is.False);
            Assert.That(TutorialLayout.Covers(new List<ResourceCost>(), _ => 0f), Is.True);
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

    // The plots the first run's fields go on: how many are left, what they cost, which cells take them.
    public class TutorialPlotsTests
    {
        private static readonly Vector2Int[] WheatCells = { new(0, 1), new(0, 0) };
        private static readonly Vector2Int[] BambooCells = { new(1, 1), new(1, 0) };

        private IslandGrid grid;
        private StructureDef wheat, bamboo;
        private Dictionary<StructureDef, int> standing;
        private TutorialPlots plots;

        [SetUp]
        public void SetUp()
        {
            grid = new IslandGrid(1f);
            for (int x = 0; x < 4; x++)
                for (int y = 0; y < 2; y++) grid.SetCell(new Vector2Int(x, y), TerrainType.Grass);

            wheat = Field(ResourceType.Wood);
            bamboo = Field(ResourceType.Food);
            standing = new Dictionary<StructureDef, int> { [wheat] = 0, [bamboo] = 0 };
            plots = new TutorialPlots(() => grid, def => standing[def]);
            plots.Add(wheat, WheatCells, Color.yellow);
            plots.Add(bamboo, BambooCells, Color.green);
        }

        private static StructureDef Field(ResourceType paidIn)
        {
            var def = ScriptableObject.CreateInstance<StructureDef>();
            def.size = Vector2Int.one;
            def.cost = new List<ResourceCost> { new() { resourceType = paidIn, amount = 2f } };
            def.costStepFlat = 1f;
            return def;
        }

        private void Build(StructureDef def, Vector2Int cell)
        {
            grid.Place(cell, def.Footprint, new StructureInstance { Def = def, Cell = cell });
            standing[def]++;
        }

        [Test]
        public void AllThePlots_ArePricedTogether()
        {
            Assert.That(plots.Price.Select(c => (c.resourceType, c.amount)),
                        Is.EqualTo(new[] { (ResourceType.Food, 5f), (ResourceType.Wood, 5f) }));
        }

        [Test]
        public void AField_GoesOnItsOwnPlotsOnly()
        {
            foreach (var cell in WheatCells) Assert.That(plots.Allows(wheat, cell), Is.True);
            foreach (var cell in BambooCells) Assert.That(plots.Allows(wheat, cell), Is.False);
            Assert.That(plots.Allows(wheat, new Vector2Int(3, 0)), Is.False);
            Assert.That(plots.Allows(null, new Vector2Int(3, 0)), Is.True, "no business of the plots");
        }

        [Test]
        public void ABuiltPlot_LeavesTheOthers()
        {
            int before = plots.Version;
            Assert.That(plots.Version, Is.EqualTo(before), "nothing new");

            Build(wheat, WheatCells[0]);

            Assert.That(plots.Version, Is.Not.EqualTo(before));
            Assert.That(plots.Built(wheat), Is.EqualTo(1));
            Assert.That(plots.IsLeft(wheat), Is.True);
            Assert.That(plots.Next(wheat), Is.EqualTo(WheatCells[1]));
            Assert.That(plots.First(wheat), Is.EqualTo(WheatCells[0]), "the peep is aimed by the same cell all along");
            Assert.That(plots.Allows(wheat, WheatCells[0]), Is.False);
            Assert.That(plots.Price.Single(c => c.resourceType == ResourceType.Wood).amount, Is.EqualTo(3f));
        }

        // Paid for and placed within one frame, and the house asks right then whether the stock still covers the rest
        // (TutorialDirector.HouseLaunches): the price must be the rest's already, or the peep is let out early.
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void TheRestOfThePlots_StaysCovered_TheMomentAFieldIsPaidFor(bool buildWheat, bool buildBamboo)
        {
            var stock = new Dictionary<ResourceType, float> { [ResourceType.Food] = 5f, [ResourceType.Wood] = 5f };
            bool Covered() => TutorialLayout.Covers(plots.Price, type => stock[type]);
            Assert.That(Covered(), Is.True);

            foreach (int i in new[] { 0, 1 })
            {
                if (buildWheat) { stock[ResourceType.Wood] -= wheat.CostAt(0, i); Build(wheat, WheatCells[i]); }
                Assert.That(Covered(), Is.True, $"wheat {i}");
                if (buildBamboo) { stock[ResourceType.Food] -= bamboo.CostAt(0, i); Build(bamboo, BambooCells[i]); }
                Assert.That(Covered(), Is.True, $"bamboo {i}");
            }
        }

        [Test]
        public void WithEveryPlotBuilt_NothingIsLeftToAskFor()
        {
            foreach (var cell in WheatCells) Build(wheat, cell);
            foreach (var cell in BambooCells) Build(bamboo, cell);

            Assert.That(plots.AllTaken, Is.True);
            Assert.That(plots.IsLeft(wheat) || plots.IsLeft(bamboo), Is.False);
            Assert.That(plots.Price, Is.Empty);
            Assert.That(plots.Marks(1f), Is.Empty);
        }

        // An island that is not as it was drawn: a plot taken by something else must not shut the step for good.
        [Test]
        public void WithTooFewPlotsFree_TheFieldMayGoAnywhere()
        {
            grid.Place(WheatCells[0], Footprint.Rect(1, 1), new StructureInstance { Def = bamboo, Cell = WheatCells[0] });
            plots.Forget();

            Assert.That(plots.Allows(wheat, new Vector2Int(3, 0)), Is.True);
            Assert.That(plots.Allows(bamboo, new Vector2Int(3, 0)), Is.False, "the bamboo's are all there");
        }
    }

    // The first run as it ships: its drawing reads, makes a valid start, marks the plots, and leads to the zone the
    // guide asks for. Loads the assets, so it runs in the Test Runner only.
    public class TutorialAssetTests
    {
        private const string Root = "Assets/Little Peeps/ScriptableObjects/";

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path + ".asset");
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        [Test]
        public void TheFirstRunsIsland_IsAValidStart_WithItsPlots_AndOffersItsZone()
        {
            var tutorial = Load<TutorialDef>("Tutorial/Tutorial");
            var start = tutorial.startConfig;
            var layout = start.ReadLayout(out string problem);
            Assert.That(layout, Is.Not.Null, problem ?? "the start config has no drawing");

            foreach (var (def, mark) in new[] { (tutorial.wheat, tutorial.wheatMark), (tutorial.bamboo, tutorial.bambooMark) })
            {
                Assert.That(layout.CellsOf(mark[0]), Is.Not.Empty, def.name);
                Assert.That(layout.CellsOf(mark[0]).Any(layout.Objects.ContainsKey), Is.False, "a mark grows nothing");
                Assert.That(IslandGrid.IsTerrainAllowed(start.startBiome.profile.terrain, def.allowedTerrain), Is.True, def.name);
            }

            var generator = new IslandGenerator(start.islandRules, start.islandSeed);
            Assert.That(generator.TryStartFrom(layout.Land, out var candidate, out problem), Is.True, problem);
            var content = IslandContent.FromLayout(layout, start.startBiome.profile, start.house.Footprint,
                                                   start.pier.Footprint, null, out problem);
            Assert.That(content, Is.Not.Null, problem);
            generator.Commit(candidate, content);
            Assert.DoesNotThrow(() => IslandContent.ValidateAll(generator.Sections));

            var offered = new List<BiomeDef> { Load<BiomeDef>("Biomes/Meadow"), Load<BiomeDef>("Biomes/Forest"), Load<BiomeDef>("Biomes/Desert") };
            var offers = ZoneOffers.Build(generator, offered.ConvertAll(b => b.profile));
            Assert.That(offers.Any(o => offered[o.biome] == tutorial.zone), Is.True, "the zone the guide asks for is not offered");
        }

        // Nothing to gather before the gathering step, and nothing in stock: the bar comes up empty.
        [Test]
        public void TheFirstRun_StartsWithNothing()
        {
            Assert.That(Load<TutorialDef>("Tutorial/Tutorial").startConfig.startingResources, Is.Empty);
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
            Assert.That(rules.HouseLaunches, Is.True, "a rested unit leaves the house");
            Assert.That(rules.TryLaunchDirection(Vector2Int.zero, out _), Is.False, "the house launches at random");
            Assert.That(rules.IsBuildCardShown(null), Is.True);
            Assert.That(rules.IsBuildable(null), Is.True);
            Assert.That(rules.IsBuildTabPickable(new BuildTab()), Is.True, "an empty tab included");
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
