using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // A start drawn by hand: how the drawing is read (IslandLayout), what makes it a valid start, and that the
    // ages' zones grow from it like from a generated one. The island drawn here is the first run's; the defs are
    // bare, only there to be told apart, so the class runs under the offline harness too.
    public class IslandLayoutTests
    {
        private const string Drawing = "~.HH.~\n..HH..\nt.wm.P\n..wm.P\ntb..tP\n~b..b~";

        private static readonly Footprint House = Footprint.Rect(2, 2);
        private static readonly Footprint Pier = Footprint.Rect(1, 3);

        private StructureDef bush, birch;
        private IslandBiome biome;

        [SetUp]
        public void SetUp()
        {
            bush = ScriptableObject.CreateInstance<StructureDef>();
            birch = ScriptableObject.CreateInstance<StructureDef>();
            biome = new IslandBiome
            {
                id = "drawn", terrain = TerrainType.Grass, openPercent = 68, objectPercent = 32,
                objects =
                {
                    new IslandObjectRule { def = bush, chance = 1f, minCount = 3, maxCount = 3 },
                    new IslandObjectRule { def = birch, chance = 1f, minCount = 3, maxCount = 3 },
                },
            };
        }

        private IslandLayout Read(string text)
        {
            var objects = new Dictionary<char, StructureDef> { ['b'] = bush, ['t'] = birch };
            Assert.That(IslandLayout.TryParse(text, objects, out var layout, out string problem), Is.True, problem);
            return layout;
        }

        private static IslandGenerator Generator(int seed = 1) => new(new IslandRules(), seed);

        // --- reading it ------------------------------------------------------------------------------------

        [Test]
        public void TheDrawing_IsReadNorthUp_AndCentred()
        {
            var layout = Read(Drawing);

            Assert.That(layout.Land.Count, Is.EqualTo(32), "a 6 x 6 square without its corners");
            Assert.That(layout.HouseCells.Min(c => c.y), Is.GreaterThan(layout.CellsOf('w').Max(c => c.y)), "the plots are under the house");
            Assert.That(layout.CellsOf('w').All(c => layout.CellsOf('m').All(m => c.x < m.x)), Is.True, "wheat on the left");

            var box = IslandShape.Bounds(layout.Land.ToHashSet());
            Assert.That(Mathf.Abs(box.Min.x + box.Min.x + box.Width - 1), Is.LessThanOrEqualTo(1), "centred across");
            Assert.That(Mathf.Abs(box.Min.y + box.Min.y + box.Height - 1), Is.LessThanOrEqualTo(1), "centred along");
        }

        // Land under a letter is land; one given a structure grows it, one given none is only a name for its cells.
        [Test]
        public void ALetter_GrowsItsStructure_OrMarksItsCells()
        {
            var layout = Read(Drawing);

            Assert.That(layout.Objects.Values.Count(d => ReferenceEquals(d, bush)), Is.EqualTo(3));
            Assert.That(layout.Objects.Values.Count(d => ReferenceEquals(d, birch)), Is.EqualTo(3));
            Assert.That(layout.CellsOf('w').Count, Is.EqualTo(2));
            Assert.That(layout.CellsOf('w').Any(layout.Objects.ContainsKey), Is.False);
            Assert.That(layout.Land, Is.SupersetOf(layout.CellsOf('w')));
            Assert.That(layout.OpenCells, Has.None.Matches<Vector2Int>(c => layout.CellsOf('w').Contains(c)));
            Assert.That(layout.CellsOf('x'), Is.Empty);
        }

        // The order a letter's cells come in: from the north down — the plot nearest the house first.
        [Test]
        public void ALettersCells_ComeFromTheNorthDown()
        {
            var cells = Read(Drawing).CellsOf('m');

            Assert.That(cells[0].y, Is.EqualTo(cells[1].y + 1));
        }

        [TestCase("")]
        [TestCase("~~~\n ~ ")]
        [TestCase(null)]
        public void ADrawingWithNoLand_IsRefused(string text)
        {
            Assert.That(IslandLayout.TryParse(text, null, out var layout, out string problem), Is.False);
            Assert.That(layout, Is.Null);
            Assert.That(problem, Is.Not.Null);
        }

        // A drawing typed on another system: its line ends are no land.
        [Test]
        public void LineEnds_AreNotLand()
        {
            Assert.That(Read(Drawing.Replace("\n", "\r\n")).Land, Is.EquivalentTo(Read(Drawing).Land));
        }

        // --- as a start ---------------------------------------------------------------------------------------

        [Test]
        public void ADrawnShape_HasToKeepTheShapeRules()
        {
            Assert.That(Generator().TryStartFrom(Read(Drawing).Land, out var start, out _), Is.True);
            Assert.That(start.Cells, Is.EquivalentTo(Read(Drawing).Land));

            foreach (string bad in new[] { "......\n......", "...~...\n...~...\n...~...", ".....\n.....\n..~..\n.....\n....." })
            {
                Assert.That(Generator().TryStartFrom(Read(bad).Land, out start, out string problem), Is.False, bad);
                Assert.That(start, Is.Null);
                Assert.That(problem, Is.Not.Null);
            }
        }

        [Test]
        public void TheContent_StandsWhereItIsDrawn_AndTheMarksAreKeptOpen()
        {
            var layout = Read(Drawing);

            var content = IslandContent.FromLayout(layout, biome, House, Pier, null, out string problem);

            Assert.That(content, Is.Not.Null, problem);
            Assert.That(content.house, Is.EquivalentTo(layout.HouseCells));
            Assert.That(content.pier, Is.EquivalentTo(layout.PierCells));
            Assert.That(content.objects.Keys, Is.EquivalentTo(layout.Objects.Keys));
            Assert.That(content.reserved, Is.SupersetOf(layout.CellsOf('w')));
            Assert.That(content.Natural(), Is.EquivalentTo(layout.Objects.Keys));
            Assert.DoesNotThrow(() => IslandContent.Validate(content));
        }

        // A meta perk's start structure goes beside the pier on open land, never on a plot.
        [Test]
        public void AnExtraStructure_TakesOpenLand_NotAMark()
        {
            var layout = Read(Drawing);

            var content = IslandContent.FromLayout(layout, biome, House, Pier, new[] { Footprint.Rect(1, 1) }, out string problem);

            Assert.That(content, Is.Not.Null, problem);
            Assert.That(content.extraOrigins.Count, Is.EqualTo(1));
            Assert.That(layout.OpenCells, Does.Contain(content.extraOrigins[0]));
        }

        [TestCase("~.HH.~\n..H...\nt.wm.P\n..wm.P\ntb..tP\n~b..b~", TestName = "ThreeCellsOfAHouse")]
        [TestCase("~.HH.~\n..HH..\nt.wm..\n..wm.P\ntb..tP\n~b..b~", TestName = "AShortPier")]
        [TestCase("~.HH.~\n..HH..\nt.wm..\n..wP..\ntb.Pt.\n~b.Pb~", TestName = "APierWithLandInFront")]
        public void ADrawingThatBreaksAStartsRule_IsRefusedWithTheReason(string text)
        {
            var content = IslandContent.FromLayout(Read(text), biome, House, Pier, null, out string problem);

            Assert.That(content, Is.Null);
            Assert.That(problem, Is.Not.Null);
        }

        // The ages' zones from the drawn start, every biome, through every check the generator has.
        [Test]
        public void TheAgesGrowFromADrawnStart()
        {
            var layout = Read(Drawing);
            var cycle = TestBiomes.Cycle();

            for (int seed = 1; seed <= 20; seed++)
            {
                var generator = Generator(seed);
                Assert.That(generator.TryStartFrom(layout.Land, out var start, out string problem), Is.True, problem);
                generator.Commit(start, IslandContent.FromLayout(layout, biome, House, Pier, null, out _));

                for (int age = 2; age <= 5; age++)
                {
                    string at = $"seed {seed}, age {age}";
                    IslandSection grown = null;
                    foreach (var candidate in generator.Propose(3))
                    {
                        var content = generator.Populate(candidate, cycle[(seed + age) % cycle.Length]);
                        if (content == null) continue;
                        grown = generator.Commit(candidate, content);
                        break;
                    }
                    Assert.That(grown, Is.Not.Null, at);
                    Assert.DoesNotThrow(() => IslandContent.ValidateAll(generator.Sections), at);
                }
            }
        }
    }
}
