using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LittlePeeps.Tests
{
    // The mine: dug into two cells of a mountain's side, its door in the middle (MineSpot), a miner's stamina for
    // Stone (Mine). Pinned here: where the stretch, its door and its ground lie on each side; which sides take a
    // mine and how many fit; which one the cursor gets (MineAim) and which one it points at; who is let in, what a
    // visit costs and pays — a miner that runs out early included — that a blocked door keeps its miners without
    // charging them, and that a sale lets them out with what they have earned.
    //
    // The geometry is plain and runs anywhere; the rest builds GameObjects, so it runs in the Editor's Test Runner
    // only. Edit Mode calls no Awake or Update: the tests do.
    //
    // The mountain is the 2×2 block (-3,-3)…(-2,-2), on the negative side like half of every island: rock from -3
    // to -1 on both axes, its middle at (-2,-2).
    public class MineTests
    {
        private static readonly MineSpot South = new MineSpot(C(-3, -3), MineDoor.South);
        private static readonly MineSpot West = new MineSpot(C(-3, -3), MineDoor.West);
        private static readonly MineSpot East = new MineSpot(C(-2, -3), MineDoor.East);
        private static readonly MineSpot North = new MineSpot(C(-3, -2), MineDoor.North);
        private static readonly MineSpot[] AllFour = { South, West, East, North };

        private const float Visit = 4f;
        private const float PerSecond = 1.5f;
        private const float StonePerStamina = 0.5f;

        private static Vector2Int C(int x, int y) => new Vector2Int(x, y);

        // --- where it lies -----------------------------------------------------------------------------

        [Test]
        public void TheDoor_IsInTheMiddleOfEachSide()
        {
            var grid = new IslandGrid(1f);
            Assert.AreEqual(new Vector2(-2f, -3f), South.Threshold(grid));
            Assert.AreEqual(new Vector2(-3f, -2f), West.Threshold(grid));
            Assert.AreEqual(new Vector2(-1f, -2f), East.Threshold(grid));
            Assert.AreEqual(new Vector2(-2f, -1f), North.Threshold(grid));
        }

        [Test]
        public void TheStretch_IsTheTwoEdges_BetweenItsRockAndItsGround()
        {
            var grid = new IslandGrid(1f);
            CollectionAssert.AreEqual(new[] { C(-3, -4), C(-2, -4) }, Fronts(South));
            CollectionAssert.AreEqual(new[] { C(-4, -3), C(-4, -2) }, Fronts(West));
            CollectionAssert.AreEqual(new[] { C(-1, -3), C(-1, -2) }, Fronts(East));
            CollectionAssert.AreEqual(new[] { C(-3, -1), C(-2, -1) }, Fronts(North));

            foreach (var spot in AllFour)
                for (int i = 0; i < MineSpot.Length; i++)
                {
                    var (a, b) = grid.EdgeCells(spot.EdgeAt(i));
                    CollectionAssert.AreEquivalent(new[] { spot.Rock(i), spot.Front(i) }, new[] { a, b }, $"{spot}, {i}");
                }
        }

        private static Vector2Int[] Fronts(MineSpot spot) => new[] { spot.Front(0), spot.Front(1) };

        [Test]
        public void InFront_IsPastTheLineTheDoorStandsOn_NotBesideTheRock()
        {
            // A body of radius 0.18 against a side is that far off it.
            var grid = new IslandGrid(1f);
            var body = new Dictionary<MineSpot, Vector2>
            {
                [South] = new Vector2(-2.8f, -3.18f), [West] = new Vector2(-3.18f, -1.2f),
                [East] = new Vector2(-0.82f, -2.8f), [North] = new Vector2(-1.2f, -0.82f),
            };

            foreach (var door in AllFour)
                foreach (var at in AllFour)
                    Assert.AreEqual(door.Equals(at), door.IsInFront(grid, body[at]), $"at {at}, asked of {door}");
            Assert.IsFalse(default(MineSpot).IsInFront(grid, body[South]), "no mine, no front");
        }

        // --- the way out -------------------------------------------------------------------------------

        [Test]
        public void ADoor_IsClear_OnlyWithBothItsCellsFree()
        {
            foreach (var spot in AllFour)
                for (int i = 0; i < MineSpot.Length; i++)
                {
                    var grid = TestIsland.Square(-8, 4);
                    Assert.IsTrue(spot.IsClear(grid), $"{spot}: nothing there");

                    grid.Place(spot.Front(i), Footprint.Rect(1, 1), new StructureInstance { Cell = spot.Front(i) });
                    Assert.IsFalse(spot.IsClear(grid), $"{spot}: cell {i} built up");
                }
        }

        [Test]
        public void AFenceRunningOutFromTheDoor_BlocksIt_OneBesideItDoesNot()
        {
            var grid = TestIsland.Square(-8, 4);
            Fence(grid, new Edge(C(-3, -4), false));   // on the far side of the western front cell
            Assert.IsTrue(South.IsClear(grid));

            Fence(grid, new Edge(C(-2, -4), false));   // between the two
            Assert.IsFalse(South.IsClear(grid));
        }

        private static void Fence(IslandGrid grid, Edge edge) => grid.PlaceEdge(edge, new EdgeInstance { Edge = edge });

        // --- on the island -----------------------------------------------------------------------------

        private readonly List<Object> made = new();
        private IslandGrid island;
        private ResourceSystem resources;
        private RunContext run;
        private SpawnSystem spawns;
        private StructureDef mountainDef, mineDef;

        [SetUp]
        public void SetUp()
        {
            island = null;
            resources = null;
            run = null;
            spawns = null;
            mountainDef = mineDef = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in made) if (obj != null) Object.DestroyImmediate(obj);
            made.Clear();
        }

        // The 2×2 mountain on open ground, and the systems a mine pays and sends home through.
        private void MakeIsland()
        {
            resources = Make("ResourceSystem").AddComponent<ResourceSystem>();
            SetField(resources, "logChanges", false);
            run = new RunContext();
            resources.Initialize(run);
            spawns = Make("SpawnSystem").AddComponent<SpawnSystem>();   // no UnitPool: houses stay empty
            spawns.Initialize(run);

            mountainDef = Def();
            mineDef = Def();
            mineDef.placement = PlacementKind.MountainSide;

            island = TestIsland.Square(-8, 4);
            Rock(C(-3, -3), C(-2, -3), C(-3, -2), C(-2, -2));
        }

        private void Rock(params Vector2Int[] cells)
        {
            foreach (var cell in cells)
            {
                var go = Make("Mountain");
                go.AddComponent<MountainVisual>();
                Put(mountainDef, cell, go.AddComponent<Structure>());
            }
        }

        private StructureInstance Put(StructureDef def, Vector2Int cell, Structure built = null)
        {
            var instance = new StructureInstance { Def = def, Cell = cell, RuntimeObject = built };
            island.Place(cell, def.Footprint, instance);
            return instance;
        }

        private StructureInstance Dig(MineSpot spot)
        {
            Assert.IsTrue(island.CanPlaceMine(spot, mineDef), $"room for {spot}");
            var instance = new StructureInstance { Def = mineDef, Cell = spot.Cell, Side = spot.Side };
            island.PlaceMine(instance);
            return instance;
        }

        // How many mines go in one after another, whichever spot comes first.
        private int Fit()
        {
            int count = 0;
            for (int x = -8; x <= 4; x++)
                for (int y = -8; y <= 4; y++)
                    for (var side = MineDoor.South; side <= MineDoor.North; side++)
                    {
                        var spot = new MineSpot(C(x, y), side);
                        if (!island.CanPlaceMine(spot, mineDef)) continue;
                        Dig(spot);
                        count++;
                    }
            return count;
        }

        [Test]
        public void TheSmallestMountain_TakesFour_OneASide_AndStaysWhole()
        {
            MakeIsland();
            var rock = island.GetCell(C(-3, -3)).occupant;

            foreach (var spot in AllFour) Dig(spot);
            Assert.AreEqual(0, Fit(), "and no more");
            Assert.AreSame(rock, island.GetCell(C(-3, -3)).occupant, "the corner two mines share is still a mountain");
            Assert.AreEqual(MountainPiece.BottomLeft, MountainShapes.At(island, C(-3, -3)).Piece);
        }

        [Test]
        public void ThreeByTwo_TakesFour_WhicheverEndTheLongSidesStartFrom()
        {
            MakeIsland();
            Rock(C(-1, -3), C(-1, -2));
            Dig(new MineSpot(C(-2, -3), MineDoor.South));
            Assert.IsFalse(island.CanPlaceMine(South, mineDef), "one cell of it is taken");
            Assert.AreEqual(3, Fit());
        }

        [Test]
        public void AStep_TakesFour_NoneOnItsOneCellEdges()
        {
            MakeIsland();
            Rock(C(-2, -1), C(-1, -2), C(-1, -1));   // two blocks sharing the cell (-2,-2)
            Assert.IsFalse(island.CanPlaceMine(new MineSpot(C(-3, -2), MineDoor.North), mineDef), "the tread is one cell");
            Assert.AreEqual(4, Fit());
        }

        [Test]
        public void FourByFour_TakesTwoASide()
        {
            MakeIsland();
            for (int x = -3; x <= 0; x++)
                for (int y = -3; y <= 0; y++)
                    if (x > -2 || y > -2) Rock(C(x, y));
            Assert.AreEqual(8, Fit());
        }

        [Test]
        public void OnlyTheSideOfAMountain_TakesAMine()
        {
            MakeIsland();
            Assert.IsFalse(island.CanPlaceMine(new MineSpot(C(1, 1), MineDoor.South), mineDef), "open ground");
            Assert.IsFalse(island.CanPlaceMine(new MineSpot(C(-4, -3), MineDoor.South), mineDef), "half of it is");
            Assert.IsFalse(island.CanPlaceMine(new MineSpot(C(-3, -2), MineDoor.South), mineDef), "rock before it");
            Assert.IsFalse(island.CanPlaceMine(new MineSpot(C(-3, -3), MineDoor.None), mineDef), "no side");
            Assert.IsFalse(island.CanPlace(C(1, 1), mineDef), "and it is nothing that stands on cells");
        }

        [Test]
        public void ADoorNeedsOpenGround_BeforeBothCells()
        {
            MakeIsland();
            var river = Def();
            river.isWater = true;
            Put(river, C(-2, -4));
            Assert.IsFalse(island.FitsMine(South, mineDef), "a river is no ground");

            var house = Def();
            Put(house, West.Front(1));
            Assert.IsFalse(island.CanPlaceMine(West, mineDef), "built up");
            Assert.IsTrue(island.FitsMine(West, mineDef), "but a mine that was there before it still fits");

            var field = Def();
            field.passable = true;
            Put(field, East.Front(0));
            Assert.IsTrue(island.CanPlaceMine(East, mineDef), "a field is walked through");

            // The north side on the sea: an island that ends where the mountain does.
            island = TestIsland.Rect(C(-8, -8), C(4, -2));
            Rock(C(-3, -3), C(-2, -3), C(-3, -2), C(-2, -2));
            Assert.IsFalse(island.FitsMine(North, mineDef));
            Assert.IsTrue(island.CanPlaceMine(South, mineDef), "sanity");
        }

        [Test]
        public void AFenceAndAMine_NeverShareAnEdge()
        {
            MakeIsland();
            Fence(island, West.EdgeAt(1));
            Assert.IsFalse(island.CanPlaceMine(West, mineDef));

            var mine = Dig(South);
            Assert.IsFalse(island.CanPlaceEdge(South.EdgeAt(0)));
            Assert.IsFalse(island.CanPlaceEdge(South.EdgeAt(1)));
            Assert.IsTrue(island.CanPlaceEdge(East.EdgeAt(0)), "bare rock round the corner");

            island.RemoveMine(mine);
            Assert.IsTrue(island.CanPlaceEdge(South.EdgeAt(0)));
            Assert.IsTrue(island.CanPlaceMine(South, mineDef));
        }

        // --- what the cursor is on ---------------------------------------------------------------------

        [Test]
        public void TheMineUnderTheCursor_IsTheOneOfTheRockBehindItsDoor()
        {
            MakeIsland();
            var south = Dig(South);
            var west = Dig(West);

            Assert.AreSame(south, island.MineAt(new Vector2(-1.5f, -2.5f)), "either of its cells");
            Assert.AreSame(west, island.MineAt(new Vector2(-2.5f, -1.5f)));
            Assert.AreSame(south, island.MineAt(new Vector2(-2.3f, -2.8f)), "on the corner, the nearer door");
            Assert.AreSame(west, island.MineAt(new Vector2(-2.8f, -2.3f)));
            Assert.IsNull(island.MineAt(new Vector2(-1.5f, -1.5f)), "bare rock");
            Assert.IsNull(island.MineAt(new Vector2(-2.5f, -3.2f)), "the ground before it");

            Assert.AreSame(south, PlacementTarget.Resolve(island, new Vector2(-1.5f, -2.5f)).Instance);
            Assert.AreSame(mountainDef, PlacementTarget.Resolve(island, new Vector2(-1.5f, -1.5f)).Instance.Def);
        }

        [Test]
        public void TheGhost_GoesToTheNearestDoor()
        {
            MakeIsland();
            Assert.AreEqual(South, Aim(new Vector2(-2f, -2.7f)));
            Assert.AreEqual(West, Aim(new Vector2(-2.7f, -2f)));
            Assert.AreEqual(East, Aim(new Vector2(-0.5f, -2.2f)), "from the ground too");
            Assert.AreEqual(North, Aim(new Vector2(-2.9f, -0.5f)));
        }

        private MineSpot Aim(Vector2 cursor)
        {
            Assert.IsTrue(new MineAim().Update(island, cursor, out var spot), $"a side near {cursor}");
            return spot;
        }

        [Test]
        public void TheGhost_HoldsItsSide_InTheMiddleOfTheMountain()
        {
            MakeIsland();
            var aim = new MineAim();
            aim.Update(island, new Vector2(-2f, -2.5f), out _);

            foreach (var twitch in new[] { new Vector2(-2f, -2f), new Vector2(-2.05f, -2f), new Vector2(-1.96f, -1.96f) })
            {
                Assert.IsTrue(aim.Update(island, twitch, out var spot));
                Assert.AreEqual(South, spot, $"at {twitch}");
            }

            aim.Update(island, new Vector2(-2f, -1.5f), out var across);
            Assert.AreEqual(North, across, "well past the middle it goes over");
        }

        [Test]
        public void TheGhost_StaysOnASideThatIsTaken_AndLeavesTheMountainWithTheCursor()
        {
            MakeIsland();
            Dig(South);
            Assert.AreEqual(South, Aim(new Vector2(-2f, -2.9f)), "red there, not on another side");
            Assert.IsFalse(new MineAim().Update(island, new Vector2(1.5f, 1.5f), out _), "far from any mountain");
        }

        // --- who goes in -------------------------------------------------------------------------------

        [Test]
        public void AWorkingMiner_AtTheDoor_GoesIn()
        {
            var mine = MakeMine();
            var miner = Miner(10f);

            Assert.IsTrue(mine.TryEnter(miner));
            Assert.IsFalse(miner.IsOnField);
            Assert.AreEqual(1, mine.Occupied);
        }

        [Test]
        public void EitherHalfOfTheStretch_LetsAMinerIn()
        {
            var mine = MakeMine();
            var atTheWestEnd = Miner(10f);
            atTheWestEnd.transform.position = new Vector3(-2.9f, -3.18f);
            var atTheEastEnd = Miner(10f);
            atTheEastEnd.transform.position = new Vector3(-1.1f, -3.18f);

            Assert.IsTrue(mine.TryEnter(atTheWestEnd));
            Assert.IsTrue(mine.TryEnter(atTheEastEnd));
        }

        [Test]
        public void EveryoneElse_IsRefused()
        {
            var mine = MakeMine();

            var farmer = Worker(UnitType.Farmer, 10f);
            Assert.IsFalse(mine.TryEnter(farmer));
            Assert.IsFalse(mine.Serves(farmer), "a wall to any other worker");

            var tired = Worker(UnitType.Miner, 0f);
            Assert.IsFalse(mine.TryEnter(tired));
            Assert.IsTrue(mine.Serves(tired), "for miners, only not for this one now");

            var beside = Miner(10f);
            beside.transform.position = new Vector3(-3.18f, -2.5f);
            Assert.IsFalse(mine.TryEnter(beside), "round the corner is bare rock");
            Assert.IsFalse(mine.Serves(beside));
        }

        [Test]
        public void AFullMine_RefusesTheNextMiner()
        {
            var mine = MakeMine(capacity: 1);
            Assert.IsTrue(mine.TryEnter(Miner(10f)));
            Assert.IsFalse(mine.TryEnter(Miner(10f)));
        }

        // --- the visit ---------------------------------------------------------------------------------

        [Test]
        public void AFullVisit_CostsItsStamina_AndPaysForIt_AtTheDoor()
        {
            var mine = MakeMine();
            var miner = Miner(10f);
            mine.TryEnter(miner);

            for (int i = 0; i < 7; i++) Tick(mine, 0.5f);
            Assert.AreEqual(0f, Stone, "nothing before it comes out");
            Assert.AreEqual(1, mine.Occupied);

            Tick(mine, 0.5f);
            Assert.AreEqual(0, mine.Occupied);
            Assert.IsTrue(miner.IsOnField);
            Assert.AreEqual(10f - Visit * PerSecond, Stamina(miner), 1e-3f);
            Assert.AreEqual(Visit * PerSecond * StonePerStamina, Stone, 1e-3f);
            Assert.AreEqual(UnitType.Miner, miner.Type, "the outing goes on");
            Assert.IsTrue(South.IsInFront(island, miner.BodyCenter));
            Assert.AreEqual(-2f, miner.BodyCenter.x, 1e-3f, "by the door, in the middle");
            Assert.Less(miner.Velocity.y, 0f, "walking away from the rock");
        }

        [Test]
        public void AMinerThatRunsOut_ComesOutSooner_Tired_WithASmallerBatch()
        {
            var mine = MakeMine();
            var miner = Miner(3f);
            mine.TryEnter(miner);

            for (int i = 0; i < 4; i++) Tick(mine, 0.5f);   // 3 stamina at 1.5 a second: two seconds
            Assert.IsTrue(miner.IsOnField);
            Assert.IsTrue(miner.IsTired);
            Assert.AreEqual(3f * StonePerStamina, Stone, 1e-3f);
        }

        [Test]
        public void OneLongFrame_CostsNoMoreThanTheVisit()
        {
            var mine = MakeMine();
            var miner = Miner(100f);
            mine.TryEnter(miner);

            Tick(mine, 60f);
            Assert.AreEqual(100f - Visit * PerSecond, Stamina(miner), 1e-3f);
            Assert.AreEqual(Visit * PerSecond * StonePerStamina, Stone, 1e-3f);
        }

        [Test]
        public void HalfTheDoorBuiltUp_KeepsTheMiner_AtNoFurtherCost_UntilItIsClear()
        {
            var mine = MakeMine();
            var miner = Miner(10f);
            mine.TryEnter(miner);

            var wall = Def();
            Put(wall, South.Front(1));
            Tick(mine, Visit);
            Tick(mine, 5f);
            Assert.AreEqual(1, mine.Occupied, "shut in");
            Assert.AreEqual(10f - Visit * PerSecond, Stamina(miner), 1e-3f);

            island.Remove(South.Front(1), wall.Footprint);
            Tick(mine, 0.1f);
            Assert.AreEqual(0, mine.Occupied);
            Assert.AreEqual(Visit * PerSecond * StonePerStamina, Stone, 1e-3f);
        }

        [Test]
        public void WhereTheTiredGoHome_ASpentMiner_PaysFirst()
        {
            var mine = MakeMine();
            run.tiredGoHome = true;
            var house = House();
            var miner = Miner(3f);
            miner.SetSpawns(spawns);
            miner.SetBirthHouse(house);
            mine.TryEnter(miner);

            Tick(mine, 2f);
            Assert.AreEqual(3f * StonePerStamina, Stone, 1e-3f);
            Assert.IsFalse(miner.IsOnField);
            Assert.IsFalse(house.HasFreeSlot, "it is at home");
            Assert.AreEqual(0, mine.Occupied);
        }

        // --- sold, and gone from inside ----------------------------------------------------------------

        [Test]
        public void Sold_TheMinersComeOut_PaidForWhatTheyHaveSpent()
        {
            var mine = MakeMine();
            var miner = Miner(10f);
            mine.TryEnter(miner);
            Tick(mine, 2f);

            island.RemoveMine(dug);
            mine.EvictAll();
            Assert.AreEqual(0, mine.Occupied);
            Assert.IsTrue(miner.IsOnField);
            Assert.AreEqual(2f * PerSecond * StonePerStamina, Stone, 1e-3f);
        }

        [Test]
        public void AMinerGoneFromInside_FreesItsPlace_Unpaid()
        {
            var mine = MakeMine(capacity: 1);
            var miner = Miner(10f);
            mine.TryEnter(miner);
            Tick(mine, 1f);

            miner.LeaveBuilding();
            Assert.AreEqual(0, mine.Occupied);
            Assert.AreEqual(0f, Stone);
        }

        // --- plumbing ----------------------------------------------------------------------------------

        private float Stone => resources.GetResource(ResourceType.Stone);

        private StructureInstance dug;

        // Dug in from the south.
        private Mine MakeMine(int capacity = 2)
        {
            MakeIsland();
            dug = Dig(South);

            var source = Keep(ScriptableObject.CreateInstance<ResourceSourceDef>());
            source.resource = ResourceType.Stone;
            source.workerYields = new[] { new WorkerYield { worker = UnitType.Miner, amount = StonePerStamina } };

            var mine = Make("Mine").AddComponent<Mine>();
            SetField(mine, "capacity", capacity);
            SetField(mine, "visitDuration", Visit);
            SetField(mine, "staminaPerSecond", PerSecond);
            SetField(mine, "stoneSource", source);
            mine.Initialize(resources, island, dug);
            return mine;
        }

        private static void Tick(Mine mine, float dt) => Find(typeof(Mine), "Tick").Invoke(mine, new object[] { dt });

        private Unit Miner(float stamina) => Worker(UnitType.Miner, stamina);

        // Out on the field, its body against the south side of the mountain.
        private Unit Worker(UnitType type, float stamina)
        {
            var unitDef = Keep(ScriptableObject.CreateInstance<UnitDef>());
            unitDef.speed = 2f;
            unitDef.stamina = stamina;

            var go = Make($"Unit({type})");
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CircleCollider2D>().radius = 0.18f;
            var unit = go.AddComponent<Unit>();
            unit.def = unitDef;
            Find(typeof(Unit), "Awake").Invoke(unit, null);
            Find(typeof(Unit), "OnEnable").Invoke(unit, null);

            var profession = Keep(ScriptableObject.CreateInstance<ProfessionDef>());
            profession.type = type;
            unit.Launch(Vector2.up);
            unit.Equip(profession, null);
            go.transform.position = new Vector3(-2.5f, -3.18f);
            return unit;
        }

        private static float Stamina(Unit unit) => (float)typeof(Unit).GetField("stamina", AnyInstance).GetValue(unit);

        private Spawner House()
        {
            var house = Make("House").AddComponent<Spawner>();
            house.unitDef = Keep(ScriptableObject.CreateInstance<UnitDef>());
            house.capacity = 1;
            house.Initialize(spawns, null, null);
            house.Warmup();
            return house;
        }

        private StructureDef Def() => Keep(ScriptableObject.CreateInstance<StructureDef>());

        private GameObject Make(string name) => Keep(new GameObject(name));

        private T Keep<T>(T obj) where T : Object
        {
            made.Add(obj);
            return obj;
        }

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static MethodInfo Find(Type type, string method)
            => type.GetMethod(method, AnyInstance) ?? throw new MissingMethodException(type.Name, method);

        private static void SetField(object target, string field, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var info = type.GetField(field, AnyInstance | BindingFlags.DeclaredOnly);
                if (info == null) continue;
                info.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, field);
        }
    }
}
