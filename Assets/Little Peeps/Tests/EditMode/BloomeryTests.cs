using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The bloomery as pure rules: what a working hit does by the charges held and the fuel beside it
    // (Bloomery.Decide), which look the furnace shows and which live embers burn (BloomeryView.LookIndex,
    // EmberLit), the ring of cells around a footprint (Surroundings) and the placement rule built on it — a tree
    // beside it, diagonals included (StructureDef.needsNeighbour through IslandGrid.CanPlace).
    //
    // The bloomery stands 1x2 at (-3,-2): cells (-3,-2) and (-3,-1). Negative, as half of every island is.
    public class BloomeryTests
    {
        private static readonly Vector2Int Origin = new Vector2Int(-3, -2);
        private static readonly Footprint Furnace = Footprint.Rect(1, 2);

        // --- a hit -------------------------------------------------------------------------------------

        [TestCase(0, true, Bloomery.Step.Stoke, TestName = "Cold, fuel beside: burns a log")]
        [TestCase(1, true, Bloomery.Step.Stoke, TestName = "One charge, fuel beside: burns a log")]
        [TestCase(0, false, Bloomery.Step.Wait, TestName = "Cold, no fuel: waits")]
        [TestCase(1, false, Bloomery.Step.Wait, TestName = "One charge, no fuel: keeps it and waits")]
        [TestCase(2, true, Bloomery.Step.Smelt, TestName = "Full, fuel beside: smelts, burns nothing")]
        [TestCase(2, false, Bloomery.Step.Smelt, TestName = "Full, no fuel: smelts all the same")]
        public void Decide_ByChargesAndFuel(int charges, bool hasFuel, Bloomery.Step expected)
        {
            Assert.AreEqual(expected, Bloomery.Decide(charges, 2, hasFuel));
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 2)]
        [TestCase(-1, 0)]
        public void Look_OnePerCharge_AndTheLastOneHolds(int charges, int expected)
        {
            Assert.AreEqual(expected, BloomeryView.LookIndex(charges, 3));
        }

        [TestCase(0, 0, false, TestName = "Cold: the first ember is out")]
        [TestCase(0, 1, true, TestName = "One charge: the first ember burns")]
        [TestCase(1, 1, false, TestName = "One charge: the second ember is out")]
        [TestCase(1, 2, true, TestName = "Two charges: the second ember burns")]
        [TestCase(0, 2, true, TestName = "Two charges: the first keeps burning")]
        public void Ember_LightsWithItsCharge(int index, int charges, bool expected)
        {
            Assert.AreEqual(expected, BloomeryView.EmberLit(index, charges));
        }

        // --- the ring ----------------------------------------------------------------------------------

        [Test]
        public void Ring_OfA1x2_IsTheTenCellsAroundIt()
        {
            var ring = Surroundings.Cells(Origin, Furnace).ToList();

            var expected = new List<Vector2Int>();
            for (int x = -4; x <= -2; x++)
                for (int y = -3; y <= 0; y++)
                    if (x != -3 || (y != -2 && y != -1)) expected.Add(new Vector2Int(x, y));

            CollectionAssert.AreEquivalent(expected, ring);
        }

        [Test]
        public void Ring_OfAShape_HugsIt()
        {
            // An L: the bottom row two wide, the top only on the left. The cell in the notch (top right) is
            // around it; the far top-right corner, two king's moves from the bottom-right cell, is not.
            var shape = Footprint.Parse("#.", "##");
            var ring = Surroundings.Cells(Vector2Int.zero, shape).ToList();

            CollectionAssert.Contains(ring, new Vector2Int(1, 1));
            CollectionAssert.DoesNotContain(ring, new Vector2Int(0, 0));
            CollectionAssert.DoesNotContain(ring, new Vector2Int(2, 2));
            Assert.AreEqual(ring.Count, ring.Distinct().Count(), "each cell once");
        }

        // --- on the grid -------------------------------------------------------------------------------

        // StructureDefs are ScriptableObjects, so they are tracked and destroyed rather than leaked into
        // the editor session.
        private readonly List<StructureDef> defs = new();

        [SetUp]
        public void ClearDefs() => defs.Clear();

        [TearDown]
        public void DestroyCreatedDefs()
        {
            foreach (var def in defs)
                if (def != null) Object.DestroyImmediate(def);
            defs.Clear();
        }

        private StructureDef Def(Vector2Int size, params StructureDef[] needsNeighbour)
        {
            var def = ScriptableObject.CreateInstance<StructureDef>();
            def.size = size;
            def.needsNeighbour = needsNeighbour;
            defs.Add(def);
            return def;
        }

        private static void Occupy(IslandGrid grid, StructureDef def, Vector2Int cell)
            => grid.Place(cell, def.Footprint, new StructureInstance { Def = def, Cell = cell });

        [Test]
        public void CanPlace_WithATreeAlongside()
        {
            var grid = TestIsland.Square(-6, 3);
            var tree = Def(Vector2Int.one);
            Occupy(grid, tree, new Vector2Int(-4, -1));   // west of the top cell

            Assert.IsTrue(grid.CanPlace(Origin, Def(new Vector2Int(1, 2), tree)));
        }

        [Test]
        public void CanPlace_WithATreeOnTheDiagonal()
        {
            var grid = TestIsland.Square(-6, 3);
            var tree = Def(Vector2Int.one);
            Occupy(grid, tree, new Vector2Int(-2, -3));   // below-right of the bottom cell

            Assert.IsTrue(grid.CanPlace(Origin, Def(new Vector2Int(1, 2), tree)));
        }

        [Test]
        public void CannotPlace_WithNoTreeAround()
        {
            var grid = TestIsland.Square(-6, 3);
            var tree = Def(Vector2Int.one);
            Occupy(grid, tree, new Vector2Int(-5, -1));   // two cells off: not around it

            Assert.IsFalse(grid.CanPlace(Origin, Def(new Vector2Int(1, 2), tree)));
        }

        [Test]
        public void CannotPlace_BesideSomethingElse()
        {
            var grid = TestIsland.Square(-6, 3);
            var tree = Def(Vector2Int.one);
            Occupy(grid, Def(Vector2Int.one), new Vector2Int(-4, -1));   // a rock, not a tree

            Assert.IsFalse(grid.CanPlace(Origin, Def(new Vector2Int(1, 2), tree)));
        }

        [Test]
        public void AnyOfTheListed_WillDo()
        {
            var grid = TestIsland.Square(-6, 3);
            var tree = Def(Vector2Int.one);
            var birch = Def(Vector2Int.one);
            Occupy(grid, birch, new Vector2Int(-2, 0));   // above-right of the top cell

            Assert.IsTrue(grid.CanPlace(Origin, Def(new Vector2Int(1, 2), tree, birch)));
        }

        [Test]
        public void NothingListed_NeedsNothing()
        {
            var grid = TestIsland.Square(-6, 3);

            Assert.IsTrue(grid.CanPlace(Origin, Def(new Vector2Int(1, 2))));
        }

        [Test]
        public void Neighbours_ABigOneAlongside_ComesOnce()
        {
            var grid = TestIsland.Square(-6, 3);
            var field = Def(new Vector2Int(1, 3));
            Occupy(grid, field, new Vector2Int(-2, -3));   // a 1x3 along the whole east side

            Assert.AreEqual(1, Surroundings.Neighbours(grid, Origin, Furnace).Count());
        }
    }
}
