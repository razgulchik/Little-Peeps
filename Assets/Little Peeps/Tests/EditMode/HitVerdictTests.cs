using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LittlePeeps.Tests
{
    // The hit feedback's table, cell by cell: what CollisionTarget reports for a hit — Useful (it worked),
    // Blocked (the target is for this unit, but not now or not here), Useless (nothing on it is for this
    // unit). Real participants (house, tavern, payers, rack, and the forge, mill, market, paddy and sawmill
    // gates) on a real CollisionTarget. A hit goes in through the trigger callback, the way a unit crossing a
    // field arrives: a Collision2D can't be built by hand, and the verdict doesn't depend on the way in — except
    // at the sawmill, whose gate asks which face was struck; there a bounce goes in one step later, with its
    // face already settled (Strike). Edit Mode
    // runs no Awake or OnEnable, so Build calls them once everything is on the object, as a spawn would.
    // Editor Test Runner only — the offline harness skips anything that builds a GameObject.
    public class HitVerdictTests
    {
        private const BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly UnitType[] Everyone = (UnitType[])Enum.GetValues(typeof(UnitType));

        private readonly List<Object> made = new();
        private ResourceSystem resources;
        private SpawnSystem spawns;
        private UnitDef unitDef;

        [SetUp]
        public void SetUp()
        {
            resources = Make("ResourceSystem").AddComponent<ResourceSystem>();
            SetField(resources, "logChanges", false);
            resources.Initialize(new RunContext());

            // No UnitPool: a house warms up with its slots empty and never spawns anyone of its own.
            spawns = Make("SpawnSystem").AddComponent<SpawnSystem>();
            spawns.Initialize(new RunContext());

            unitDef = Keep(ScriptableObject.CreateInstance<UnitDef>());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in made) if (obj != null) Object.DestroyImmediate(obj);
            made.Clear();
        }

        // --- house ----------------------------------------------------------------------------------

        [Test]
        public void House_TiredUnit_GoesIn_Useful() => Expect(HitVerdict.Useful, MakeHouse(1), Tired(UnitType.Farmer));

        [Test]
        public void House_DrunkWorker_GoesIn_Useful() => Expect(HitVerdict.Useful, MakeHouse(1), Drunk(UnitType.Farmer));

        [Test]
        public void House_Full_TiredUnit_Blocked()
        {
            var house = MakeHouse(1);
            Expect(HitVerdict.Useful, house, Tired(UnitType.Farmer));   // takes the only slot

            Expect(HitVerdict.Blocked, house, Tired(UnitType.Miner));
        }

        [Test]
        public void House_Full_DrunkWorker_Blocked()
        {
            var house = MakeHouse(1);
            Expect(HitVerdict.Useful, house, Tired(UnitType.Farmer));

            Expect(HitVerdict.Blocked, house, Drunk(UnitType.Miner));
        }

        [Test]
        public void House_WorkingSoberUnit_Useless() => Expect(HitVerdict.Useless, MakeHouse(1), Worker(UnitType.Farmer));

        // --- the house's tax (ResourcePerLaunch — Taxes): paid on the way out, never on a hit ------------

        // A rested unit sent back out pays it once; going in pays nothing.
        [Test]
        public void LaunchTaxedHouse_PaysOnTheWayOut()
        {
            var house = Taxed(MakeHouse(1), StatId.ResourcePerLaunch);
            var spawner = house.GetComponent<Spawner>();
            SetField(spawner, "restDuration", 0f);

            Expect(HitVerdict.Useful, house, Tired(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f), "going in pays nothing");

            Invoke(spawner, "Update");   // the rest is over: out it goes
            Assert.That(spawner.IsOccupied, Is.False, "sanity: the unit has left");
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // The trap the tax moved for: a working unit bouncing against the house again and again is a wall.
        [Test]
        public void LaunchTaxedHouse_WorkingUnitBouncing_Useless_PaysNothing()
        {
            var house = Taxed(MakeHouse(1), StatId.ResourcePerLaunch);
            var worker = Worker(UnitType.Farmer);

            for (int i = 0; i < 5; i++) Expect(HitVerdict.Useless, house, worker);
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        // --- a building's extra resource per hit (AdditionalResourcePerHit), on a house ------------------
        // No perk taxes a house per hit any more (Taxes pays on the way out), but the stat may name any building,
        // and the house — paying nothing of its own, with a door in front — is the plainest case of its rule.

        [Test]
        public void TaxedHouse_WorkingUnit_PaysTheTax_Useful()
        {
            var house = TaxedHouse(1);

            Expect(HitVerdict.Useful, house, Worker(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // Going in to rest is a door, not a hit: no tax.
        [Test]
        public void TaxedHouse_TiredUnitGoingIn_PaysNoTax()
        {
            Expect(HitVerdict.Useful, TaxedHouse(1), Tired(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        // A drunk worker the full house turns away is a working hit like any other.
        [Test]
        public void TaxedFullHouse_DrunkWorker_PaysTheTax()
        {
            var house = TaxedHouse(1);
            Expect(HitVerdict.Useful, house, Tired(UnitType.Farmer));   // takes the only slot

            Expect(HitVerdict.Useful, house, Drunk(UnitType.Miner));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // The tax names the house, so another building stays the wall it was.
        [Test]
        public void TaxOnTheHouse_LeavesAFence_Useless()
        {
            TaxedHouse(1);
            var fence = MakeFence();
            ((Structure)fence).Initialize(resources);

            Expect(HitVerdict.Useless, fence, Worker(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        // A building nobody put up — a construction site — is never given the ResourceSystem.
        [Test]
        public void TaxedHouse_NotPutUp_PaysNothing()
        {
            var house = (Structure)MakeHouse(1);
            house.def = Keep(ScriptableObject.CreateInstance<StructureDef>());
            Tax(house.def);

            Expect(HitVerdict.Useless, house, Worker(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        // A fence pays nothing of its own either, so like the house every working hit carries the extra.
        [Test]
        public void TaxedFence_WorkingUnit_PaysTheExtra_Useful()
        {
            Expect(HitVerdict.Useful, Taxed(MakeFence()), Worker(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // --- the extra on a building that pays itself: only on a hit it paid -------------------------

        [Test]
        public void TaxedRock_Miner_PaysTheExtra()
        {
            Expect(HitVerdict.Useful, Taxed(MakeRock()), Worker(UnitType.Miner));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // The rock pays a lumberjack nothing, and a hit it doesn't pay doesn't use it up either — an extra
        // on it would pay forever. Hit past the rock's own ten, so a rock that ran out can't pass for it.
        [Test]
        public void TaxedRock_OtherProfession_PaysNoExtra_Useless()
        {
            var rock = Taxed(MakeRock());
            var lumberjack = Worker(UnitType.Lumberjack);

            for (int i = 0; i < 20; i++) Expect(HitVerdict.Useless, rock, lumberjack);
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        [Test]
        public void TaxedSawmill_Lumberjack_PaysTheExtra_OnTheCut()
        {
            var sawmill = Taxed(MakeSawmill(out _, building: true));

            Assert.That(Strike(sawmill, Worker(UnitType.Lumberjack), Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0.1f).Within(1e-4f));
        }

        // A farmer at the awaited end: the gate lets it through, the saw neither pays it nor turns — so the
        // same end would take it again and again. No extra, however often.
        [Test]
        public void TaxedSawmill_OtherProfession_AtTheAwaitedEnd_PaysNoExtra()
        {
            var sawmill = Taxed(MakeSawmill(out var saw, building: true));
            var farmer = Worker(UnitType.Farmer);

            for (int i = 0; i < 5; i++)
                Assert.That(Strike(sawmill, farmer, Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Useless));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left));
        }

        // --- tavern ---------------------------------------------------------------------------------

        [Test]
        public void Tavern_SoberWorker_GoesIn_Useful() => Expect(HitVerdict.Useful, MakeTavern(2, Everyone), Worker(UnitType.Farmer));

        // The service exception: a tired worker may not work, but it is served and pays.
        [Test]
        public void Tavern_TiredSoberWorker_GoesIn_Useful() => Expect(HitVerdict.Useful, MakeTavern(2, Everyone), Tired(UnitType.Farmer));

        [Test]
        public void Tavern_DrunkWorker_Blocked() => Expect(HitVerdict.Blocked, MakeTavern(2, Everyone), Drunk(UnitType.Farmer));

        [Test]
        public void Tavern_Full_Blocked()
        {
            var tavern = MakeTavern(1, Everyone);
            Expect(HitVerdict.Useful, tavern, Worker(UnitType.Farmer));   // takes the only seat

            Expect(HitVerdict.Blocked, tavern, Worker(UnitType.Miner));
        }

        [Test]
        public void Tavern_UnlistedWorker_Useless() => Expect(HitVerdict.Useless, MakeTavern(2, UnitType.Farmer), Worker(UnitType.Miner));

        // --- put at the door by the cursor (CollisionTarget.TryTakeIn) --------------------------------

        [Test]
        public void House_TiredUnitBrought_GoesIn_UsefulAsBrought()
        {
            var house = MakeHouse(1);
            var unit = Tired(UnitType.Farmer);

            var report = Single(house, () => Assert.That(house.TryTakeIn(unit), Is.True));

            Assert.That(report.Unit, Is.SameAs(unit));
            Assert.That(report.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(report.Contact, Is.EqualTo(HitContact.Brought));
        }

        [Test]
        public void House_DrunkWorkerBrought_GoesIn() => ExpectTakenIn(MakeHouse(1), Drunk(UnitType.Farmer));

        [Test]
        public void House_WorkingUnitBrought_IsRefused() => ExpectRefused(MakeHouse(1), Worker(UnitType.Farmer));

        [Test]
        public void House_Full_TiredUnitBrought_IsRefused()
        {
            var house = MakeHouse(1);
            ExpectTakenIn(house, Tired(UnitType.Farmer));   // takes the only slot

            ExpectRefused(house, Tired(UnitType.Miner));
        }

        // Going in is leaving the cursor: nobody carries it any more.
        [Test]
        public void House_CarriedUnitBrought_IsCarriedNoMore()
        {
            var unit = Tired(UnitType.Farmer);
            unit.PickUp(Make("CarrySystem").AddComponent<CarrySystem>(), 0, 0);

            ExpectTakenIn(MakeHouse(1), unit);
            Assert.That(unit.IsCarried, Is.False);
        }

        // The tax is for a working hit, and a unit put at the door has hit nothing.
        [Test]
        public void TaxedHouse_WorkingUnitBrought_PaysNoTax()
        {
            ExpectRefused(TaxedHouse(1), Worker(UnitType.Farmer));
            Assert.That(resources.GetResource(ResourceType.Coins), Is.EqualTo(0f));
        }

        [Test]
        public void Tavern_SoberWorkerBrought_GoesIn() => ExpectTakenIn(MakeTavern(2, Everyone), Worker(UnitType.Farmer));

        [Test]
        public void Tavern_DrunkWorkerBrought_IsRefused() => ExpectRefused(MakeTavern(2, Everyone), Drunk(UnitType.Farmer));

        // No door: not a hit either, so the tree keeps its wood.
        [Test]
        public void Tree_LumberjackBrought_IsRefused_AndTheTreeStands()
        {
            var tree = MakeTree(1);

            ExpectRefused(tree, Worker(UnitType.Lumberjack));
            Assert.That(tree.GetComponent<ResourceSource>().IsReady, Is.True);
        }

        // --- forge ----------------------------------------------------------------------------------

        [Test]
        public void Forge_Smith_Useful() => Expect(HitVerdict.Useful, MakeForge(out _), Worker(UnitType.Blacksmith));

        [Test]
        public void Forge_TiredSmith_Blocked() => Expect(HitVerdict.Blocked, MakeForge(out _), Tired(UnitType.Blacksmith));

        [Test]
        public void Forge_Overheated_SmithIsBlocked()
        {
            var forge = MakeForge(out var heat);
            Overheat(forge, heat);

            Expect(HitVerdict.Blocked, forge, Worker(UnitType.Blacksmith));
        }

        // The heat gate refuses everyone while overheated, a lumberjack too — but the forge was never for it.
        // Whom a target is for is asked of the payer, never read off a gate.
        [Test]
        public void Forge_Overheated_LumberjackIsUseless()
        {
            var forge = MakeForge(out var heat);
            Overheat(forge, heat);

            Expect(HitVerdict.Useless, forge, Worker(UnitType.Lumberjack));
        }

        // --- mill -----------------------------------------------------------------------------------

        [Test]
        public void Mill_WithSacks_Useful()
        {
            var mill = MakeMill(out var store);
            SetField(store, "stored", 2);

            Expect(HitVerdict.Useful, mill, Worker(UnitType.Farmer));
        }

        [Test]
        public void Mill_Empty_Blocked() => Expect(HitVerdict.Blocked, MakeMill(out _), Worker(UnitType.Farmer));

        [Test]
        public void Mill_TiredWorker_Blocked()
        {
            var mill = MakeMill(out var store);
            SetField(store, "stored", 2);

            Expect(HitVerdict.Blocked, mill, Tired(UnitType.Farmer));
        }

        // --- sluice ---------------------------------------------------------------------------------

        [Test]
        public void Sluice_WithSand_MinerUseful()
        {
            var sluice = MakeSluice(out var tray);
            SetField(tray, "stage", 2);

            Expect(HitVerdict.Useful, sluice, Worker(UnitType.Miner));
        }

        [Test]
        public void Sluice_Empty_MinerBlocked() => Expect(HitVerdict.Blocked, MakeSluice(out _), Worker(UnitType.Miner));

        [Test]
        public void Sluice_WithSand_FarmerUseless()
        {
            var sluice = MakeSluice(out var tray);
            SetField(tray, "stage", 2);

            Expect(HitVerdict.Useless, sluice, Worker(UnitType.Farmer));
        }

        [Test]
        public void Sluice_PaidHit_StartsSettlingOver()
        {
            var sluice = MakeSluice(out var tray);
            SetField(tray, "stage", 3);
            SetField(tray, "progress", 0f);

            Hit(sluice, Worker(UnitType.Miner));

            Assert.That(tray.Stage, Is.Zero, "washed out: the tray is empty again");
        }

        [Test]
        public void Sluice_FarmersBounce_LeavesTheSand()
        {
            var sluice = MakeSluice(out var tray);
            SetField(tray, "stage", 2);

            Hit(sluice, Worker(UnitType.Farmer));

            Assert.That(tray.Stage, Is.EqualTo(2), "the sand waits for a Miner");
        }

        // --- market ---------------------------------------------------------------------------------

        [Test]
        public void Market_InsideWithAVisitLeft_Useful()
        {
            var market = MakeMarket(out var passage);
            var trader = Worker(UnitType.Farmer);
            Enter(passage, trader);

            Expect(HitVerdict.Useful, market, trader);
        }

        [Test]
        public void Market_InsideOnceTheVisitIsSpent_Blocked()
        {
            var market = MakeMarket(out var passage);
            var trader = Worker(UnitType.Farmer);
            Enter(passage, trader);

            // However many hits a visit is worth: spend them all.
            int paid = 0;
            while (Hit(market, trader).Verdict == HitVerdict.Useful)
                Assert.That(++paid, Is.LessThan(100), "a visit has to run out");

            Assert.That(paid, Is.GreaterThan(0), "sanity: the visit paid before it ran out");
            Expect(HitVerdict.Blocked, market, trader);
        }

        // Blocked, not Useless: the market is for everyone, so a hit from outside is one that would have paid
        // from inside — the hint to go in.
        [Test]
        public void Market_FromOutside_Blocked() => Expect(HitVerdict.Blocked, MakeMarket(out _), Worker(UnitType.Farmer));

        [Test]
        public void Market_TiredWorkerFromOutside_Blocked() => Expect(HitVerdict.Blocked, MakeMarket(out _), Tired(UnitType.Farmer));

        // From outside the passage refuses the hit, so nothing is sold off the stalls either.
        [Test]
        public void Market_FromOutside_SellsNothing()
        {
            var market = MakeMarket(out _, out var stock);
            SetField(stock, "stocked", 2);

            Hit(market, Worker(UnitType.Farmer));

            Assert.That(stock.Stocked, Is.EqualTo(2));
        }

        // Each paying hit sells ONE item — the mill hands over its whole store, the market an item at a time.
        [Test]
        public void Market_EachPayingHit_SellsOneItem()
        {
            var market = MakeMarket(out var passage, out var stock);
            SetField(stock, "stocked", 2);
            var trader = Worker(UnitType.Farmer);
            Enter(passage, trader);

            Expect(HitVerdict.Useful, market, trader);
            Assert.That(stock.Stocked, Is.EqualTo(1));
            Expect(HitVerdict.Useful, market, trader);
            Assert.That(stock.Stocked, Is.Zero);
        }

        // Bare stalls: Blocked, as anything the market is for but not now. The stock's gate is on the root and
        // asked before the passage's, so hits on bare stalls spend nothing of the visit: stocked again, the whole
        // visit is still there.
        [Test]
        public void Market_BareStalls_Blocked_AndTheVisitIsKept()
        {
            var market = MakeMarket(out var passage, out var stock);
            SetField(passage, "hitsPerVisit", 3);
            var trader = Worker(UnitType.Farmer);
            Enter(passage, trader);

            for (int i = 0; i < 5; i++) Expect(HitVerdict.Blocked, market, trader);

            SetField(stock, "stocked", stock.Capacity);
            int paid = 0;
            while (Hit(market, trader).Verdict == HitVerdict.Useful)
                Assert.That(++paid, Is.LessThan(100), "a visit has to run out");

            Assert.That(paid, Is.EqualTo(3), "the bare stalls took nothing of the visit");
        }

        // --- sawmill -------------------------------------------------------------------------------

        [Test]
        public void Sawmill_New_PaysTheLeftEnd_ThenWaitsForTheRight()
        {
            var sawmill = MakeSawmill(out var saw);

            Assert.That(Strike(sawmill, Worker(UnitType.Lumberjack), Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Right));
        }

        // Blocked, not Useless: the sawmill is for the lumberjack — the other end would have paid.
        [Test]
        public void Sawmill_WrongEnd_Blocked_AndKeepsWaitingForTheSameEnd()
        {
            var sawmill = MakeSawmill(out var saw);
            var lumberjack = Worker(UnitType.Lumberjack);

            Assert.That(Strike(sawmill, lumberjack, Vector2Int.right).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left), "a wrong end resets nothing");
            Assert.That(Strike(sawmill, lumberjack, Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Useful));
        }

        [Test]
        public void Sawmill_EndsTakeTurns_AndEachCutSaysWhichEnd()
        {
            var sawmill = MakeSawmill(out var saw);
            var lumberjack = Worker(UnitType.Lumberjack);
            var cuts = new List<Sawmill.End>();
            saw.Cut += cuts.Add;

            var verdicts = new[]
            {
                Strike(sawmill, lumberjack, Vector2Int.left).Verdict,
                Strike(sawmill, lumberjack, Vector2Int.left).Verdict,
                Strike(sawmill, lumberjack, Vector2Int.right).Verdict,
                Strike(sawmill, lumberjack, Vector2Int.right).Verdict,
                Strike(sawmill, lumberjack, Vector2Int.left).Verdict,
            };

            Assert.That(verdicts, Is.EqualTo(new[]
            {
                HitVerdict.Useful, HitVerdict.Blocked, HitVerdict.Useful, HitVerdict.Blocked, HitVerdict.Useful,
            }));
            Assert.That(cuts, Is.EqualTo(new[] { Sawmill.End.Left, Sawmill.End.Right, Sawmill.End.Left }));
        }

        // The end is the bench's: a second lumberjack finds it where the first one left it.
        [Test]
        public void Sawmill_EndBelongsToTheBench_NotToTheWorker()
        {
            var sawmill = MakeSawmill(out _);
            var first = Worker(UnitType.Lumberjack);
            var second = Worker(UnitType.Lumberjack);

            Strike(sawmill, first, Vector2Int.left);

            Assert.That(Strike(sawmill, second, Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(Strike(sawmill, second, Vector2Int.right).Verdict, Is.EqualTo(HitVerdict.Useful));
        }

        // The end reaches half a cell along the bench (the prefab's End Reach): the top or bottom edge that
        // close to the awaited end strikes it; the middle of a long side does not.
        [Test]
        public void Sawmill_LongEdgeNearTheAwaitedEnd_Useful()
        {
            var sawmill = MakeSawmill(out var saw, endReach: 0.5f);
            var lumberjack = Worker(UnitType.Lumberjack);

            Assert.That(Strike(sawmill, lumberjack, Vector2Int.up, new Vector2(-1.3f, 0.5f)).Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(Strike(sawmill, lumberjack, Vector2Int.down, new Vector2(1.3f, -0.5f)).Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(Strike(sawmill, lumberjack, Vector2Int.up, new Vector2(-0.5f, 0.5f)).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left));
        }

        [Test]
        public void Sawmill_NoReach_LongEdgeNearTheEnd_Blocked()
            => Assert.That(Strike(MakeSawmill(out _, endReach: 0f), Worker(UnitType.Lumberjack), Vector2Int.up,
                                  new Vector2(-1.4f, 0.5f)).Verdict,
                           Is.EqualTo(HitVerdict.Blocked));

        [Test]
        public void Sawmill_LongSides_Blocked()
        {
            var sawmill = MakeSawmill(out var saw);
            var lumberjack = Worker(UnitType.Lumberjack);

            Assert.That(Strike(sawmill, lumberjack, Vector2Int.up).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(Strike(sawmill, lumberjack, Vector2Int.down).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left));
        }

        // A bounce the physics gave no contact point for has no face — nothing to tell the ends apart by.
        [Test]
        public void Sawmill_BounceWithNoFace_Blocked()
            => Assert.That(Strike(MakeSawmill(out _), Worker(UnitType.Lumberjack), Vector2Int.zero).Verdict,
                           Is.EqualTo(HitVerdict.Blocked));

        [Test]
        public void Sawmill_WalkThrough_IsNoStrike() => Expect(HitVerdict.Blocked, MakeSawmill(out _), Worker(UnitType.Lumberjack));

        [Test]
        public void Sawmill_TiredLumberjack_Blocked_AndSwitchesNothing()
        {
            var sawmill = MakeSawmill(out var saw);

            Assert.That(Strike(sawmill, Tired(UnitType.Lumberjack), Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Blocked));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left));
        }

        // The gate lets the awaited end through for anyone; the source refuses whom the def doesn't list, and
        // an unpaid hit switches nothing.
        [Test]
        public void Sawmill_OtherProfession_Useless_AndSwitchesNothing()
        {
            var sawmill = MakeSawmill(out var saw);

            Assert.That(Strike(sawmill, Worker(UnitType.Farmer), Vector2Int.left).Verdict, Is.EqualTo(HitVerdict.Useless));
            Assert.That(saw.Awaited, Is.EqualTo(Sawmill.End.Left));
        }

        // --- goose coop -----------------------------------------------------------------------------
        // No prefab and no grid here, so no bird ever comes out: what is asked is whom the coop is for.

        [Test]
        public void Coop_NoProfessionsListed_IsForEveryone()
        {
            var coop = MakeCoop();

            foreach (var type in Everyone) Expect(HitVerdict.Blocked, coop, Worker(type));
        }

        [Test]
        public void Coop_OneProfessionListed_IsUselessToTheRest()
        {
            var coop = MakeCoop(UnitType.Farmer);

            foreach (var type in Everyone)
                Expect(type == UnitType.Farmer ? HitVerdict.Blocked : HitVerdict.Useless, coop, Worker(type));
        }

        [Test]
        public void Coop_SeveralProfessionsListed_IsForEachOfThem()
        {
            var coop = MakeCoop(UnitType.Unassigned, UnitType.Hunter);

            foreach (var type in Everyone)
                Expect(type == UnitType.Unassigned || type == UnitType.Hunter ? HitVerdict.Blocked : HitVerdict.Useless,
                       coop, Worker(type));
        }

        // --- trees ----------------------------------------------------------------------------------

        [Test]
        public void Tree_OneHit_IsUsefulAndFinal_ReportedOnceTheSourceSettled()
        {
            var tree = MakeTree(1);
            var source = tree.GetComponent<ResourceSource>();
            bool readyWhenReported = true;
            tree.HitResolved += _ => readyWhenReported = source.IsReady;

            var report = Hit(tree, Worker(UnitType.Lumberjack));

            Assert.That(report.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(report.Final, Is.True, "a one-hit tree's only hit is its last");
            Assert.That(readyWhenReported, Is.False, "reported after the source settled the hit");
        }

        [Test]
        public void Birch_FirstHitIsNotFinal_SecondIs()
        {
            var birch = MakeTree(2);
            var lumberjack = Worker(UnitType.Lumberjack);

            var first = Hit(birch, lumberjack);
            var second = Hit(birch, lumberjack);

            Assert.That(first.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(first.Final, Is.False);
            Assert.That(second.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(second.Final, Is.True);
        }

        [Test]
        public void Tree_Unassigned_Useful() => Expect(HitVerdict.Useful, MakeTree(1), Worker(UnitType.Unassigned));

        [Test]
        public void Tree_TiredLumberjack_Blocked() => Expect(HitVerdict.Blocked, MakeTree(1), Tired(UnitType.Lumberjack));

        [Test]
        public void Tree_Farmer_Useless() => Expect(HitVerdict.Useless, MakeTree(1), Worker(UnitType.Farmer));

        // --- walk-through ---------------------------------------------------------------------------

        [TestCase("BaseWheat", "Bush", UnitType.Unassigned, 0.5f)]
        [TestCase("BaseWheat", "Bush", UnitType.Farmer, 1.5f)]
        [TestCase("Bamboo", "Birch", UnitType.Unassigned, 0.5f)]
        [TestCase("Bamboo", "Birch", UnitType.Lumberjack, 1.5f)]
        public void RipeCrop_PaysItsShareOfAnUnassignedWildHarvestInOnePass(
            string crop, string wild, UnitType worker, float share)
        {
            var reference = NodeDef(wild);
            Assert.That(reference.TryGetYield(UnitType.Unassigned, out float wildYield), Is.True);
            var report = Hit(MakeCrop(crop), Worker(worker));

            Assert.That(report.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(report.Final, Is.True);
            Assert.That(report.Contact, Is.EqualTo(HitContact.Pass));
            Assert.That(resources.GetResource(reference.resource), Is.EqualTo(share * wildYield));
        }

        [Test]
        public void Wheat_TiredFarmer_Blocked() => Expect(HitVerdict.Blocked, MakeCrop("BaseWheat"), Tired(UnitType.Farmer));

        [TestCase("BaseWheat", UnitType.Lumberjack)]
        [TestCase("Bamboo", UnitType.Farmer)]
        public void Crop_OtherProfession_Useless(string crop, UnitType worker) =>
            Expect(HitVerdict.Useless, MakeCrop(crop), Worker(worker));

        [Test]
        public void Paddy_Ripe_FarmerIsUsefulAndFinal()
        {
            var paddy = MakePaddy(out var crop);
            Ripen(crop);

            var report = Hit(paddy, Worker(UnitType.Farmer));

            Assert.That(report.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(report.Final, Is.True);
        }

        [Test]
        public void Paddy_Growing_FarmerIsBlocked() => Expect(HitVerdict.Blocked, MakePaddy(out _), Worker(UnitType.Farmer));

        [Test]
        public void Paddy_Ripe_UnlistedUnitIsUseless()
        {
            var paddy = MakePaddy(out var crop);
            Ripen(crop);

            Expect(HitVerdict.Useless, paddy, Worker(UnitType.Swordsman));
        }

        [Test]
        public void Rack_UnassignedTakesTheTool_Useful() => Expect(HitVerdict.Useful, MakeRack(), Worker(UnitType.Unassigned));

        [Test]
        public void Rack_Empty_UnassignedIsBlocked()
        {
            var rack = MakeRack();
            Expect(HitVerdict.Useful, rack, Worker(UnitType.Unassigned));   // takes the one tool

            Expect(HitVerdict.Blocked, rack, Worker(UnitType.Unassigned));
        }

        [Test]
        public void Rack_TiredUnassigned_Blocked() => Expect(HitVerdict.Blocked, MakeRack(), Tired(UnitType.Unassigned));

        [Test]
        public void Rack_EquippedWorker_Useless() => Expect(HitVerdict.Useless, MakeRack(), Worker(UnitType.Farmer));

        // --- the rest -------------------------------------------------------------------------------

        [Test]
        public void Fence_IsUselessToEveryone()
        {
            var fence = MakeFence();

            Expect(HitVerdict.Useless, fence, Worker(UnitType.Farmer));
            Expect(HitVerdict.Useless, fence, Tired(UnitType.Farmer));
            Expect(HitVerdict.Useless, fence, Drunk(UnitType.Farmer));
        }

        // No door and no tired check for an arrow (CollisionTarget.HitFromRange), but the same rule for its
        // verdict — reported as Ranged.
        [Test]
        public void Arrow_IsJudgedTheSameWay_AsRanged()
        {
            var boar = Build(Source(Def("Boar", Depletion.Regrow, 3, UnitType.Unassigned, UnitType.Hunter)));
            var hunter = Worker(UnitType.Hunter);

            var report = Single(boar, () => boar.HitFromRange(hunter));

            Assert.That(report.Verdict, Is.EqualTo(HitVerdict.Useful));
            Assert.That(report.Final, Is.False);
            Assert.That(report.Contact, Is.EqualTo(HitContact.Ranged));
        }

        // --- hitting --------------------------------------------------------------------------------

        private static void Expect(HitVerdict verdict, CollisionTarget target, Unit unit)
            => Assert.That(Hit(target, unit).Verdict, Is.EqualTo(verdict), $"{unit.name} on {target.name}");

        private static void ExpectTakenIn(CollisionTarget target, Unit unit)
        {
            Assert.That(target.TryTakeIn(unit), Is.True, $"{unit.name} at {target.name}");
            Assert.That(unit.IsOnField, Is.False, "whoever is taken in is off the field");
        }

        // Refused at the door: still where it was, and nothing to show for it.
        private static void ExpectRefused(CollisionTarget target, Unit unit)
        {
            int reports = 0;
            void Count(HitReport _) => reports++;

            target.HitResolved += Count;
            try { Assert.That(target.TryTakeIn(unit), Is.False, $"{unit.name} at {target.name}"); }
            finally { target.HitResolved -= Count; }

            Assert.That(reports, Is.EqualTo(0), "a refusal at the door is no hit");
        }

        // One hit, the way a unit crossing the target arrives — and the one report it has to end in.
        private static HitReport Hit(CollisionTarget target, Unit unit)
        {
            var report = Single(target, () => Invoke(target, "OnTriggerEnter2D", unit.GetComponent<Collider2D>()));
            Assert.That(report.Unit, Is.SameAs(unit));
            return report;
        }

        // A bounce off one face of the target — what OnCollisionEnter2D makes of a contact, from the step after:
        // a Collision2D can't be built by hand, so the face goes in already settled.
        // Without a point it lands in the middle of the target.
        private static HitReport Strike(CollisionTarget target, Unit unit, Vector2Int face, Vector2? point = null)
        {
            var bounce = new HitReport
            {
                Contact = HitContact.Bounce, Point = point ?? (Vector2)target.transform.position, Side = face,
            };
            var report = Single(target, () => Invoke(target, "HandleHit", unit, bounce));
            Assert.That(report.Unit, Is.SameAs(unit));
            Assert.That(report.Side, Is.EqualTo(face), "the report carries the face that was struck");
            return report;
        }

        private static HitReport Single(CollisionTarget target, Action hit)
        {
            var reports = new List<HitReport>();
            void Record(HitReport report) => reports.Add(report);

            target.HitResolved += Record;
            try { hit(); }
            finally { target.HitResolved -= Record; }

            Assert.That(reports, Has.Count.EqualTo(1), "a hit ends in exactly one report");
            return reports[0];
        }

        // A smith hammers it until it trips, however many hits the tuning takes.
        private void Overheat(CollisionTarget forge, ForgeHeat heat)
        {
            var smith = Worker(UnitType.Blacksmith);
            for (int i = 0; i < 1000 && !heat.IsOverheated; i++) Hit(forge, smith);
            Assert.That(heat.IsOverheated, Is.True, "sanity: the forge overheats");
        }

        // The unit walks into the passage — what the zone's own trigger hears.
        private static void Enter(VisitZone passage, Unit unit)
            => Invoke(passage, "OnTriggerEnter2D", unit.GetComponent<Collider2D>());

        // Grown the whole grow time, however long that is.
        private static void Ripen(RicePaddy crop) => SetField(crop, "grown", float.MaxValue);

        // --- units ----------------------------------------------------------------------------------

        // Out on the field with stamina: a house launched it.
        private Unit Worker(UnitType type)
        {
            var unit = MakeUnit(type);
            unit.Launch(Vector2.right);
            return unit;
        }

        // Never launched, so no stamina: tired, on its way home.
        private Unit Tired(UnitType type) => MakeUnit(type);

        // Working, and drunk from the tavern.
        private Unit Drunk(UnitType type)
        {
            var unit = Worker(type);
            unit.MakeDrunk(10f, 0.6f);
            return unit;
        }

        private Unit MakeUnit(UnitType type)
        {
            var go = Make($"Unit({type})");
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CircleCollider2D>();
            var unit = go.AddComponent<Unit>();
            unit.def = unitDef;
            Wake(unit);

            // What a rack does, minus the rack. Unassigned is no profession at all.
            if (type != UnitType.Unassigned) unit.Equip(Profession(type), null);
            return unit;
        }

        private ProfessionDef Profession(UnitType type)
        {
            var profession = Keep(ScriptableObject.CreateInstance<ProfessionDef>());
            profession.type = type;
            return profession;
        }

        // --- targets --------------------------------------------------------------------------------

        private CollisionTarget MakeHouse(int capacity)
        {
            var go = Make("House");
            var house = go.AddComponent<Spawner>();   // [RequireComponent] pulls in the Structure
            house.unitDef = unitDef;
            house.capacity = capacity;
            house.Initialize(spawns, null, null);
            house.Warmup();
            return Build(go);
        }

        private CollisionTarget TaxedHouse(int capacity) => Taxed(MakeHouse(capacity));

        // A building put up the way StructureSystem does it, with "+0.1 coin" on its def: a hit (the default) or,
        // with ResourcePerLaunch, a unit it sends out.
        private CollisionTarget Taxed(CollisionTarget target, StatId stat = StatId.AdditionalResourcePerHit)
        {
            var building = (Structure)target;
            building.def = Keep(ScriptableObject.CreateInstance<StructureDef>());
            building.Initialize(resources);
            Tax(building.def, stat);
            return building;
        }

        private void Tax(StructureDef def, StatId stat = StatId.AdditionalResourcePerHit) => resources.Stats.Add(new StatModifier
        {
            id = stat, resourceScope = ResourceType.Coins, structureScope = def,
            kind = ModifierKind.Flat, value = 0.1f,
        });

        private CollisionTarget MakeTavern(int capacity, params UnitType[] served)
        {
            var go = Make("Tavern");
            var tavern = go.AddComponent<Tavern>();   // [RequireComponent] pulls in the Structure
            SetField(tavern, "capacity", capacity);
            SetField(tavern, "coinSource", Def("Coins", Depletion.Never, 0, served));
            // Grid context is all the door asks for; nobody is ever let back out here.
            tavern.Initialize(null, new IslandGrid(1f),
                              new StructureInstance { Def = Keep(ScriptableObject.CreateInstance<StructureDef>()) });
            return Build(go);
        }

        private CollisionTarget MakeTree(int hits)
            => Build(Source(Def("Tree", Depletion.Regrow, hits, UnitType.Unassigned, UnitType.Lumberjack)));

        // Listed like the real rock — no profession and the miner — and a building, like it.
        private CollisionTarget MakeRock()
            => Build(Source(Def("Rock", Depletion.Regrow, 10, UnitType.Unassigned, UnitType.Miner), building: true));

        private static ResourceSourceDef NodeDef(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Little Peeps/Prefabs/Nodes/{name}.prefab");
            Assert.That(prefab, Is.Not.Null, name);
            return prefab.GetComponent<ResourceSource>().Def;
        }

        private CollisionTarget MakeCrop(string name) => Build(Source(NodeDef(name), trigger: true));

        private CollisionTarget MakeForge(out ForgeHeat heat)
        {
            var go = Source(Def("Forge", Depletion.Never, 0, UnitType.Unassigned, UnitType.Blacksmith));
            heat = go.AddComponent<ForgeHeat>();
            return Build(go);
        }

        private CollisionTarget MakeMill(out Mill store)
        {
            var go = Source(Def("Mill", Depletion.Never, 0, Everyone));
            store = go.AddComponent<Mill>();
            return Build(go);
        }

        // Listed like the real sluice — the Miner only.
        private CollisionTarget MakeSluice(out Sluice tray)
        {
            var go = Source(Def("Sluice", Depletion.Never, 0, UnitType.Miner));
            tray = go.AddComponent<Sluice>();
            return Build(go);
        }

        // Listed like the real sawmill — the lumberjack only — with its 3×1 body centred on the origin, so the
        // ends are at x = ±1.5. The default reach is whatever the component ships with. `building` = on a
        // Structure, as the real one stands.
        private CollisionTarget MakeSawmill(out Sawmill saw, float? endReach = null, bool building = false)
        {
            var go = Source(Def("Sawmill", Depletion.Never, 0, UnitType.Lumberjack), building: building);
            go.GetComponent<BoxCollider2D>().size = new Vector2(3f, 1f);
            saw = go.AddComponent<Sawmill>();
            if (endReach.HasValue) SetField(saw, "endReach", endReach.Value);
            return Build(go);
        }

        // The market with full stalls, for the hits that are about the passage and not the stock.
        private CollisionTarget MakeMarket(out VisitZone passage)
        {
            var market = MakeMarket(out passage, out var stock);
            SetField(stock, "stocked", stock.Capacity);
            return market;
        }

        // The market: the payer on the root with its stock (bare, as a new market opens), the passage a trigger
        // child with a body of its own (VisitZone).
        private CollisionTarget MakeMarket(out VisitZone passage, out MarketStock stock)
        {
            var go = Source(Def("Market", Depletion.Never, 0, Everyone));
            stock = go.AddComponent<MarketStock>();
            var passageGo = Make("Passage");
            passageGo.transform.SetParent(go.transform, false);
            passageGo.AddComponent<BoxCollider2D>().isTrigger = true;
            passageGo.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            passage = passageGo.AddComponent<VisitZone>();
            return Build(go);
        }

        // Listed like the real paddy: everyone but the military.
        private CollisionTarget MakePaddy(out RicePaddy crop)
        {
            var def = Def("RicePaddy", Depletion.Regrow, 1, UnitType.Unassigned, UnitType.Farmer, UnitType.Lumberjack,
                          UnitType.Hunter, UnitType.Miner, UnitType.Blacksmith);
            def.keepBodyWhileDepleted = true;
            var go = Source(def, trigger: true);
            crop = go.AddComponent<RicePaddy>();
            return Build(go);
        }

        private CollisionTarget MakeRack()
        {
            var go = Make("Rack");
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var rack = go.AddComponent<ToolRack>();   // [RequireComponent] pulls in the CollisionTarget
            SetField(rack, "profession", Profession(UnitType.Lumberjack));
            return Build(go);
        }

        private CollisionTarget MakeCoop(params UnitType[] releasedBy)
        {
            var go = Make("Coop");
            go.AddComponent<BoxCollider2D>();
            var coop = go.AddComponent<GooseCoop>();   // [RequireComponent] pulls in the Structure
            SetField(coop, "releasedBy", releasedBy);
            return Build(go);
        }

        private CollisionTarget MakeFence()
        {
            var go = Make("Fence");
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<Structure>();
            return Build(go);
        }

        // A payer on its own object, not woken yet — the add-ons go on first. `trigger` = walk-through.
        // `building` = the payer of a building (a rock, the sawmill): the Structure goes on first, so the
        // source's [RequireComponent] finds it instead of pulling in a bare CollisionTarget.
        private GameObject Source(ResourceSourceDef def, bool trigger = false, bool building = false)
        {
            var go = Make(def.name);
            go.AddComponent<BoxCollider2D>().isTrigger = trigger;
            if (building) go.AddComponent<Structure>();
            var source = go.AddComponent<ResourceSource>();   // [RequireComponent] pulls in the CollisionTarget
            SetField(source, "def", def);
            source.Initialize(resources, null, null);   // no regrow here — nobody and no cells for one to wait on
            return go;
        }

        private ResourceSourceDef Def(string name, Depletion depletion, int hits, params UnitType[] workers)
        {
            var def = Keep(ScriptableObject.CreateInstance<ResourceSourceDef>());
            def.name = name;
            def.depletion = depletion;
            def.hitsToDeplete = hits;
            def.workerYields = new WorkerYield[workers.Length];
            for (int i = 0; i < workers.Length; i++)
                def.workerYields[i] = new WorkerYield { worker = workers[i], amount = 1f };
            return def;
        }

        // Everything is on the object: wake it the way a spawn would, children included.
        private static CollisionTarget Build(GameObject go)
        {
            foreach (var component in go.GetComponentsInChildren<MonoBehaviour>(true)) Wake(component);
            return go.GetComponent<CollisionTarget>();
        }

        // --- plumbing -------------------------------------------------------------------------------

        private GameObject Make(string name) => Keep(new GameObject(name));

        private T Keep<T>(T obj) where T : Object
        {
            made.Add(obj);
            return obj;
        }

        // What Unity calls on spawn and Edit Mode doesn't: Awake, then OnEnable, where the component has them.
        private static void Wake(Component component)
        {
            Find(component.GetType(), "Awake")?.Invoke(component, null);
            Find(component.GetType(), "OnEnable")?.Invoke(component, null);
        }

        private static void Invoke(object target, string method, params object[] args)
            => (Find(target.GetType(), method) ?? throw new MissingMethodException(target.GetType().Name, method))
               .Invoke(target, args);

        private static void SetField(object target, string field, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var info = type.GetField(field, AnyInstance);
                if (info == null) continue;
                info.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, field);
        }

        private static MethodInfo Find(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var method = type.GetMethod(name, AnyInstance);
                if (method != null) return method;
            }
            return null;
        }
    }
}
