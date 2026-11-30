using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // RunStats is the bonuses layer of the stat system: it aggregates authored modifiers and owns the
    // one stacking formula, (base + Sum(flat)) * (1 + Sum(percent)).
    //
    // The part worth guarding is the scope normalisation in MakeKey. A modifier authored with a scope
    // its stat does not use must still be found by a query that passes no scope — otherwise the failure
    // is silent and user-visible as "the perk was bought and nothing happened".
    //
    // Every scope test below uses NON-ZERO enum values on purpose. Unassigned, Food and Grass are all 0, so
    // the same test written on them would pass even if MakeKey did nothing at all.
    public class RunStatsTests
    {
        private const float Tolerance = 1e-4f;

        private static StatModifier Mod(StatId id, float flat = 0f, float percent = 0f,
                                        UnitType unit = default, ResourceType res = default,
                                        bool anyProfession = false)
            => new StatModifier
            {
                id = id,
                unitScope = unit,
                anyProfession = anyProfession,
                resourceScope = res,
                kind = percent != 0f ? ModifierKind.Percent : ModifierKind.Flat,
                value = percent != 0f ? percent : flat,
            };

        // --- the formula ---------------------------------------------------------------------------

        [Test]
        public void Apply_ReturnsTheBaseValue_WhenNothingModifiesTheStat()
        {
            var stats = new RunStats();

            Assert.That(stats.Apply(7f, StatId.ProductionGlobal), Is.EqualTo(7f).Within(Tolerance));
        }

        [Test]
        public void Apply_AddsFlatBeforeApplyingPercent()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ProductionGlobal, flat: 2f));
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.5f));

            // (10 + 2) * 1.5 = 18. The other reading, 10 * 1.5 + 2 = 17, is the bug this pins.
            Assert.That(stats.Apply(10f, StatId.ProductionGlobal), Is.EqualTo(18f).Within(Tolerance));
        }

        [Test]
        public void Add_AccumulatesSeveralModifiersIntoOneKey()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ProductionGlobal, flat: 1f));
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.1f));
            stats.Add(Mod(StatId.ProductionGlobal, flat: 3f));
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.4f));

            // Percents stack ADDITIVELY into one bucket: (10 + 4) * (1 + 0.5) = 21, not
            // (10 + 4) * 1.1 * 1.4 = 21.56.
            Assert.That(stats.Apply(10f, StatId.ProductionGlobal), Is.EqualTo(21f).Within(Tolerance));
        }

        [Test]
        public void Add_AppliesEveryModifierInAList()
        {
            var stats = new RunStats();
            stats.Add(new List<StatModifier>
            {
                Mod(StatId.ProductionGlobal, flat: 1f),
                Mod(StatId.ProductionGlobal, percent: 0.5f),
                Mod(StatId.UnitSpeed, flat: 5f, unit: UnitType.Miner),
            });

            Assert.That(stats.Apply(1f, StatId.ProductionGlobal), Is.EqualTo(3f).Within(Tolerance));
            Assert.That(stats.Apply(1f, StatId.UnitSpeed, UnitType.Miner), Is.EqualTo(6f).Within(Tolerance));
        }

        [Test]
        public void Add_IgnoresANullList()
        {
            var stats = new RunStats();

            // AgeDef.modifiers and friends are authored fields that can legitimately be left empty.
            Assert.DoesNotThrow(() => stats.Add((IReadOnlyList<StatModifier>)null));
        }

        [Test]
        public void Multiplier_IsApplyOnABaseOfOne()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.25f));

            Assert.That(stats.Multiplier(StatId.ProductionGlobal), Is.EqualTo(1.25f).Within(Tolerance));
        }

        // --- scope normalisation -------------------------------------------------------------------

        [Test]
        public void GlobalStat_AuthoredWithStrayScopes_IsFoundByAnUnscopedQuery()
        {
            var stats = new RunStats();
            // ProductionGlobal has StatScope.None, so both scopes here are meaningless data — exactly
            // what an author leaves behind in a perk asset by accident. MakeKey must zero them out on
            // the way in, or this modifier becomes unreachable.
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.25f,
                          unit: UnitType.Miner, res: ResourceType.Metal));

            Assert.That(stats.Multiplier(StatId.ProductionGlobal), Is.EqualTo(1.25f).Within(Tolerance));
        }

        [Test]
        public void GlobalStat_AuthoredUnscoped_IsFoundByAQueryThatPassesScopes()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ProductionGlobal, percent: 0.25f));

            // The mirror case: normalisation has to happen on the READ side too, not just on Add.
            Assert.That(stats.Multiplier(StatId.ProductionGlobal, UnitType.Miner, ResourceType.Metal),
                        Is.EqualTo(1.25f).Within(Tolerance));
        }

        [Test]
        public void UnitScopedStat_DropsAStrayResourceScope_ButKeepsTheUnit()
        {
            var stats = new RunStats();
            // UnitSpeed is Unit-only: the Metal must be discarded, the Miner must NOT be.
            stats.Add(Mod(StatId.UnitSpeed, percent: 0.5f, unit: UnitType.Miner, res: ResourceType.Metal));

            Assert.That(stats.Apply(2f, StatId.UnitSpeed, UnitType.Miner),
                        Is.EqualTo(3f).Within(Tolerance));
        }

        [Test]
        public void UnitScopedStat_DoesNotLeakToAnotherUnit()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.UnitSpeed, percent: 0.5f, unit: UnitType.Miner));

            Assert.That(stats.Apply(2f, StatId.UnitSpeed, UnitType.Lumberjack),
                        Is.EqualTo(2f).Within(Tolerance), "a Miner buff must not reach a Lumberjack");
        }

        [Test]
        public void FullyScopedStat_KeepsBothDimensionsApart()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ResourceYield, flat: 1f, unit: UnitType.Miner, res: ResourceType.Stone));

            Assert.That(stats.Apply(1f, StatId.ResourceYield, UnitType.Miner, ResourceType.Stone),
                        Is.EqualTo(2f).Within(Tolerance), "exact scope match");
            Assert.That(stats.Apply(1f, StatId.ResourceYield, UnitType.Lumberjack, ResourceType.Stone),
                        Is.EqualTo(1f).Within(Tolerance), "wrong unit");
            Assert.That(stats.Apply(1f, StatId.ResourceYield, UnitType.Miner, ResourceType.Metal),
                        Is.EqualTo(1f).Within(Tolerance), "wrong resource");
        }

        [Test]
        public void DifferentStats_DoNotShareABucket()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ProductionGlobal, flat: 100f));

            Assert.That(stats.Apply(1f, StatId.UnitSpeed, UnitType.Miner),
                        Is.EqualTo(1f).Within(Tolerance));
        }

        // --- any profession ---------------------------------------------------------------------------
        //
        // The unit axis' open value. Unassigned is a real profession (it harvests trees and alpacas), so
        // the enum's zero cannot double as "anyone" the way an empty source does; the flag carries it.

        [Test]
        public void AnyProfession_ReachesEveryProfession_AndIgnoresTheOneUnderneath()
        {
            var stats = new RunStats();
            // Miner underneath on purpose: a leftover profession under Any must not narrow it back.
            stats.Add(Mod(StatId.ResourceYield, percent: 1f, unit: UnitType.Miner, res: ResourceType.Wood,
                          anyProfession: true));

            Assert.That(stats.Apply(2f, StatId.ResourceYield, UnitType.Lumberjack, ResourceType.Wood),
                        Is.EqualTo(4f).Within(Tolerance), "a lumberjack on wood");
            Assert.That(stats.Apply(2f, StatId.ResourceYield, UnitType.Unassigned, ResourceType.Wood),
                        Is.EqualTo(4f).Within(Tolerance), "an unassigned villager on wood");
            Assert.That(stats.Apply(2f, StatId.ResourceYield, UnitType.Lumberjack, ResourceType.Stone),
                        Is.EqualTo(2f).Within(Tolerance), "the resource still narrows it");
        }

        [Test]
        public void AnyProfession_AndASpecificOne_StackAdditively()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ResourceYield, percent: 1f, res: ResourceType.Wood, anyProfession: true));
            stats.Add(Mod(StatId.ResourceYield, percent: 0.5f, unit: UnitType.Lumberjack, res: ResourceType.Wood));

            // One formula over both buckets: 10 * (1 + 1.5) = 25, not 10 * 2 * 1.5 = 30.
            Assert.That(stats.Apply(10f, StatId.ResourceYield, UnitType.Lumberjack, ResourceType.Wood),
                        Is.EqualTo(25f).Within(Tolerance));
            Assert.That(stats.Apply(10f, StatId.ResourceYield, UnitType.Miner, ResourceType.Wood),
                        Is.EqualTo(20f).Within(Tolerance), "everyone else gets the open half only");
        }

        [Test]
        public void AnyProfession_WorksOnEveryProfessionScopedStat_NotJustYield()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.UnitSpeed, percent: 0.5f, anyProfession: true));

            Assert.That(stats.Apply(2f, StatId.UnitSpeed, UnitType.Miner), Is.EqualTo(3f).Within(Tolerance));
            Assert.That(stats.Apply(2f, StatId.UnitSpeed, UnitType.Unassigned), Is.EqualTo(3f).Within(Tolerance));
        }

        // On a stat with no unit dimension the flag is a stray value like any other scope: MakeKey drops
        // it into the one global bucket, and Apply must not read that bucket a second time as "any".
        [TestCase(StatId.UnitStamina)]
        [TestCase(StatId.ProductionGlobal)]
        public void AnyProfession_IsNotCountedTwice_OnAStatWithoutAUnitDimension(StatId id)
        {
            var stats = new RunStats();
            stats.Add(Mod(id, flat: 1f, anyProfession: true));
            stats.Add(Mod(id, percent: 1f, anyProfession: true));

            // (3 + 1) * 2 = 8. Read twice it would be (3 + 2) * 3 = 15.
            Assert.That(stats.Apply(3f, id), Is.EqualTo(8f).Within(Tolerance));
            Assert.That(stats.Apply(3f, id, UnitType.Miner), Is.EqualTo(8f).Within(Tolerance));
        }

        // --- durations ------------------------------------------------------------------------------

        // Durations run on the SAME formula as everything else: the modifier scales the seconds, so a
        // shorter wait is a negative percent. There is no second code path and no rate arithmetic — the
        // sign in the asset is the whole mechanism.
        [Test]
        public void ADurationStat_IsScaledByTheOrdinaryFormula()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.SpawnerRecharge, percent: -0.25f));

            Assert.That(stats.Apply(4f, StatId.SpawnerRecharge),
                        Is.EqualTo(3f).Within(Tolerance), "-25% means three seconds, not five");
        }

        [Test]
        public void ADurationStat_GoesNegativeRatherThanBlowingUp_PastMinusOneHundredPercent()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.SpawnerRecharge, percent: -1.5f));

            // Deliberately NOT clamped here. A negative timer is already <= 0 at the consumer, so the
            // worst an over-tuned stack can do is fire instantly — never Infinity, never NaN.
            Assert.That(stats.Apply(4f, StatId.SpawnerRecharge),
                        Is.LessThan(0f));
        }

        // The house-side stats carry NO unit scope, by design rather than by the `_ => None` default:
        // a house rests and launches whoever comes home, and stamina is resolved at launch, before a
        // villager has crossed a rack and has a profession to key on. So a modifier authored with a
        // unit scope (an old asset, a slip in the inspector) is not lost — it applies to everyone,
        // and a query that happens to pass a profession gets the same answer as one that doesn't.
        [TestCase(StatId.SpawnerRecharge)]
        [TestCase(StatId.UnitStamina)]
        [TestCase(StatId.HouseCapacity)]
        public void AHouseSideStat_IgnoresAUnitScope_OnBothSides(StatId id)
        {
            var stats = new RunStats();
            stats.Add(Mod(id, percent: 1f, unit: UnitType.Miner));

            Assert.That(stats.Apply(3f, id),
                        Is.EqualTo(6f).Within(Tolerance), "an unscoped query finds the modifier");
            Assert.That(stats.Apply(3f, id, UnitType.Lumberjack),
                        Is.EqualTo(6f).Within(Tolerance), "so does a query for another profession");
        }

        // The counterpart: the stats a unit resolves while OUT WORKING do key on its profession — see
        // UnitScopedStat_DoesNotLeakToAnotherUnit for UnitSpeed. This one pins that the mask split is
        // per stat, not per "unit-ish" name: UnitStamina ignores the unit, UnitSpeed keeps it.
        [Test]
        public void UnitSpeed_KeepsItsProfessionScope_WhereUnitStaminaDropsIt()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.UnitSpeed, percent: 1f, unit: UnitType.Miner));
            stats.Add(Mod(StatId.UnitStamina, percent: 1f, unit: UnitType.Miner));

            Assert.That(stats.Apply(2f, StatId.UnitSpeed, UnitType.Lumberjack),
                        Is.EqualTo(2f).Within(Tolerance), "a Miner's speed perk is not a Lumberjack's");
            Assert.That(stats.Apply(2f, StatId.UnitStamina, UnitType.Lumberjack),
                        Is.EqualTo(4f).Within(Tolerance), "stamina is one number for every villager");
        }

        // The bow's radius is keyed by profession too. Fails if ShootRadius ever loses its ScopeOf line:
        // the `_ => None` default would hand "hunters see further" to every profession.
        [Test]
        public void ShootRadius_IsScopedToItsProfession()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ShootRadius, percent: 0.5f, unit: UnitType.Hunter));

            Assert.That(stats.Apply(3f, StatId.ShootRadius, UnitType.Hunter), Is.EqualTo(4.5f).Within(Tolerance));
            Assert.That(stats.Apply(3f, StatId.ShootRadius, UnitType.Farmer), Is.EqualTo(3f).Within(Tolerance),
                        "another profession is left alone");
        }

        // A percent the caller worked out (the per-building yield bonus) joins the stat's own percents and
        // is taken off the base with them: 2 × (1 + 0.5 + 0.15), not 2 × 1.5 × 1.15.
        [Test]
        public void ExtraPercent_IsSummedWithTheStatsOwn_NotMultipliedOnTop()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.ResourceYield, percent: 0.5f, unit: UnitType.Farmer, res: ResourceType.Food));

            Assert.That(stats.Apply(2f, StatId.ResourceYield, UnitType.Farmer, ResourceType.Food, extraPercent: 0.15f),
                        Is.EqualTo(3.3f).Within(Tolerance));
        }

        [Test]
        public void PercentOf_ReadsThePercentAlone_AndKeepsTheResourceScope()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.YieldPerStructure, percent: 0.05f, res: ResourceType.Food));
            stats.Add(Mod(StatId.YieldPerStructure, flat: 1f, res: ResourceType.Food));

            Assert.That(stats.PercentOf(StatId.YieldPerStructure, res: ResourceType.Food),
                        Is.EqualTo(0.05f).Within(Tolerance), "the flat value is not a percent and is not read");
            Assert.That(stats.PercentOf(StatId.YieldPerStructure, res: ResourceType.Wood),
                        Is.EqualTo(0f).Within(Tolerance), "another resource is left alone");
        }

        // Both are keyed by the resource alone. Fails if either ever loses its ScopeOf line: the `_ => None`
        // default would hand "20% of the Food back" to every resource offered.
        [TestCase(StatId.OfferingRefund)]
        [TestCase(StatId.ExpansionDelivery)]
        public void AnOfferingOrExpansionStat_IsScopedToItsResource(StatId id)
        {
            var stats = new RunStats();
            stats.Add(Mod(id, flat: 6f, res: ResourceType.Stone));
            stats.Add(Mod(id, percent: 0.2f, res: ResourceType.Food));

            Assert.That(stats.Apply(0f, id, res: ResourceType.Stone), Is.EqualTo(6f).Within(Tolerance));
            Assert.That(stats.PercentOf(id, res: ResourceType.Food), Is.EqualTo(0.2f).Within(Tolerance));
            Assert.That(stats.Apply(0f, id, res: ResourceType.Wood), Is.EqualTo(0f).Within(Tolerance),
                        "another resource is left alone");
            Assert.That(stats.PercentOf(id, res: ResourceType.Stone), Is.EqualTo(0f).Within(Tolerance),
                        "the percent stays with its own resource too");
        }

        // A refund is a share of what was paid, never more than all of it and never a charge.
        [TestCase(0.2f, 10f, 2f)]
        [TestCase(1.5f, 10f, 10f)]
        [TestCase(-0.5f, 10f, 0f)]
        public void OfferingRefund_IsAShareOfThePaidAmount_BetweenNoneAndAll(float share, float paid, float back)
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.OfferingRefund, percent: share, res: ResourceType.Food));

            Assert.That(OfferingSystem.RefundOf(stats, ResourceType.Food, paid), Is.EqualTo(back).Within(Tolerance));
            Assert.That(OfferingSystem.RefundOf(stats, ResourceType.Wood, paid), Is.EqualTo(0f).Within(Tolerance),
                        "a resource with no refund gets nothing back");
        }

        // Flat means nothing on a share: twenty "Food" back would be a payout, not a refund.
        [Test]
        public void OfferingRefund_IgnoresAFlatValue()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.OfferingRefund, flat: 20f, res: ResourceType.Food));

            Assert.That(OfferingSystem.RefundOf(stats, ResourceType.Food, 10f), Is.EqualTo(0f).Within(Tolerance));
        }

        // --- Changed ---------------------------------------------------------------------------------
        //
        // The one push in an otherwise pull-only layer: HouseCapacity is materialised into slots at
        // warmup, so the houses have to be told when the sheet moves. What is pinned is the CADENCE —
        // once per Add call — because a listener re-resolves every live spawner on each raise, and an
        // age's list firing per modifier would do that work N times for one change.

        [Test]
        public void Changed_FiresOncePerSingleAdd()
        {
            var stats = new RunStats();
            int raised = 0;
            stats.Changed += () => raised++;

            stats.Add(Mod(StatId.UnitSpeed, percent: 0.1f));

            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void Changed_FiresOncePerListAdd_NotOncePerModifier()
        {
            var stats = new RunStats();
            int raised = 0;
            stats.Changed += () => raised++;

            stats.Add(new List<StatModifier>
            {
                Mod(StatId.UnitSpeed, percent: 0.1f),
                Mod(StatId.SpawnerRecharge, percent: -0.1f),
                Mod(StatId.HouseCapacity, flat: 1f),
            });

            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void Changed_IsSilent_ForANullOrEmptyList()
        {
            var stats = new RunStats();
            int raised = 0;
            stats.Changed += () => raised++;

            stats.Add((IReadOnlyList<StatModifier>)null);
            stats.Add(new List<StatModifier>());

            Assert.That(raised, Is.EqualTo(0), "nothing landed, so nothing changed");
        }

        [Test]
        public void Changed_FiresAfterTheModifierHasLanded()
        {
            var stats = new RunStats();
            float seen = -1f;
            stats.Changed += () => seen = stats.Apply(1f, StatId.HouseCapacity);

            stats.Add(Mod(StatId.HouseCapacity, flat: 1f));

            Assert.That(seen, Is.EqualTo(2f).Within(Tolerance),
                        "a listener that re-resolves inside the callback must see the new value");
        }

        // --- ApplyCount ------------------------------------------------------------------------------
        //
        // Apply for whole-number stats (house slots, hits per visit). Rounding DOWN is the design —
        // "+1" is flat, a percent on a small base has to earn the next whole — and the epsilon is
        // the one thing that keeps that design from robbing the player: percents are summed in
        // single precision, and a penalty stack can land a hair under the whole it exactly equals.

        [Test]
        public void ApplyCount_RoundsDown()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.MarketVisitHits, percent: 0.5f));

            Assert.That(stats.ApplyCount(3, StatId.MarketVisitHits), Is.EqualTo(4), "4.5 is four");
            Assert.That(stats.ApplyCount(1, StatId.MarketVisitHits), Is.EqualTo(1), "1.5 is still one");
        }

        [Test]
        public void ApplyCount_DoesNotLoseAWholeToFloatNoise()
        {
            // Three -20% on a base of 10: exactly 4, but the float sum of the percents makes it
            // 3.9999998. Negative stacks are where this happens; positive ones round up on their own.
            var stats = new RunStats();
            for (int i = 0; i < 3; i++) stats.Add(Mod(StatId.MarketVisitHits, percent: -0.2f));

            Assert.That(stats.ApplyCount(10, StatId.MarketVisitHits), Is.EqualTo(4));
        }

        [Test]
        public void ApplyCount_DoesNotClamp_TheFloorBelongsToTheCaller()
        {
            var stats = new RunStats();
            stats.Add(Mod(StatId.MarketVisitHits, flat: -5f));

            Assert.That(stats.ApplyCount(3, StatId.MarketVisitHits), Is.EqualTo(-2),
                        "a house needs one slot and a visit one hit, but that is their rule, not the sheet's");
        }
    }

    // The source axis (StatScope.Source) is the third scope dimension on ResourceYield. It exists
    // because ResourceType cannot tell two sources of the same resource apart — Market and Alpaka are
    // both Coins, Wheat and Boar are both Food — so without it a perk on alpaca silently buffs the
    // market as well.
    //
    // Unlike the enum dimensions, this one has a meaningful EMPTY value: an unset source means "any
    // source", so one modifier covers a village-wide bonus. That rule is what the bulk of these tests
    // pin, because the read side ALWAYS passes a concrete source — a modifier that only matched an
    // empty one could never fire at all.
    //
    // Separate class on purpose: these need real ResourceSourceDef instances, so they run in the
    // Editor's Test Runner and are skipped by the offline reflection harness. A [SetUp] calling
    // ScriptableObject.CreateInstance in the class above would take the pure arithmetic tests down
    // with it offline, where there is no native Unity to call into.
    public class RunStatsSourceScopeTests
    {
        private const float Tolerance = 1e-4f;

        // Non-zero on purpose, same reasoning as RunStatsTests: Unassigned and Food are both 0, so a test
        // written on them would pass even if the scope were dropped entirely.
        private const UnitType Worker = UnitType.Miner;
        private const ResourceType Res = ResourceType.Stone;

        private ResourceSourceDef quarry;
        private ResourceSourceDef cave;

        [SetUp]
        public void SetUp()
        {
            // Both fakes must actually PRODUCE Res, not just be paired with it in the modifiers below.
            // MakeKey derives the resource from the source, so a fake left on the enum's default would
            // key every source-scoped modifier under Food while the source-less ones stayed on Res, and
            // the "any source" bucket would stop matching — failing these tests for a reason that has
            // nothing to do with what they are pinning.
            quarry = ScriptableObject.CreateInstance<ResourceSourceDef>();
            quarry.resource = Res;
            cave = ScriptableObject.CreateInstance<ResourceSourceDef>();
            cave.resource = Res;
        }

        [TearDown]
        public void TearDown()
        {
            if (quarry != null) Object.DestroyImmediate(quarry);
            if (cave != null) Object.DestroyImmediate(cave);
        }

        private static StatModifier Yield(float flat = 0f, float percent = 0f,
                                          ResourceSourceDef source = null)
            => new StatModifier
            {
                id = StatId.ResourceYield,
                unitScope = Worker,
                resourceScope = Res,
                sourceScope = source,
                kind = percent != 0f ? ModifierKind.Percent : ModifierKind.Flat,
                value = percent != 0f ? percent : flat,
            };

        [Test]
        public void SourceScopedModifier_AppliesToItsOwnSource()
        {
            var stats = new RunStats();
            stats.Add(Yield(percent: 1f, source: quarry));

            Assert.That(stats.Apply(2f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void SourceScopedModifier_DoesNotLeakToAnotherSourceOfTheSameResource()
        {
            var stats = new RunStats();
            stats.Add(Yield(percent: 1f, source: quarry));

            // The entire reason the axis exists: same worker, same ResourceType, different source.
            Assert.That(stats.Apply(2f, StatId.ResourceYield, Worker, Res, cave),
                        Is.EqualTo(2f).Within(Tolerance),
                        "a bonus authored for one source must not reach another sharing its resource");
        }

        [Test]
        public void AResourceThatDisagreesWithItsSource_IsCorrectedToTheSourcesOwn()
        {
            var stats = new RunStats();
            stats.Add(new StatModifier
            {
                id = StatId.ResourceYield,
                unitScope = Worker,
                // A resource the source does not produce. Reachable by hand-editing YAML, by code, or
                // by an asset authored before the source axis existed. Taken at face value it would key
                // the modifier under (Coins, quarry) while the read side always asks for
                // (quarry.resource, quarry) — bought, saved, and silently dead.
                resourceScope = ResourceType.Coins,
                sourceScope = quarry,
                kind = ModifierKind.Percent, value = 1f,
            });

            Assert.That(stats.Apply(2f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(4f).Within(Tolerance), "the source's own resource wins");
            Assert.That(stats.Apply(2f, StatId.ResourceYield, Worker, Res, cave),
                        Is.EqualTo(2f).Within(Tolerance),
                        "and correcting it must not turn the modifier into a source-agnostic one");
        }

        [Test]
        public void ModifierWithNoSource_ReachesEverySource()
        {
            var stats = new RunStats();
            stats.Add(Yield(flat: 1f));   // sourceScope left empty — "any source"

            // This is the shape of every AgeDef modifier authored before the axis existed: Age 3 grants
            // (Farmer, Wood, flat 1) with no source, because there was no source field to fill in. If an
            // empty source meant "its own bucket" rather than "any", that bonus would go silently dead
            // the moment a real source appears in the query — and one always does.
            Assert.That(stats.Apply(1f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(2f).Within(Tolerance));
            Assert.That(stats.Apply(1f, StatId.ResourceYield, Worker, Res, cave),
                        Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void ModifierWithNoSource_IsNotCountedTwice_WhenTheQueryHasNoSourceEither()
        {
            var stats = new RunStats();
            stats.Add(Yield(flat: 1f));
            stats.Add(Yield(percent: 0.5f));

            // With no source in the query, the exact key and the "any source" key are the SAME key, so
            // a naive "always read both buckets" adds this modifier to itself: (1+2) * 2 = 6, not 3.
            Assert.That(stats.Apply(1f, StatId.ResourceYield, Worker, Res),
                        Is.EqualTo(3f).Within(Tolerance));
        }

        [Test]
        public void SourceSpecificAndSourceAgnostic_StackAdditively_LikeEveryOtherPair()
        {
            var stats = new RunStats();
            stats.Add(Yield(percent: 0.5f));                  // +50% from anything
            stats.Add(Yield(percent: 0.5f, source: quarry));  // +50% more from this one

            // The buckets are summed and the formula runs ONCE: (10 + 0) * (1 + 1.0) = 20. Running it
            // per bucket would multiply instead — 10 * 1.5 * 1.5 = 22.5 — breaking the additive-percent
            // contract the rest of the balance is built on.
            Assert.That(stats.Apply(10f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(20f).Within(Tolerance));

            Assert.That(stats.Apply(10f, StatId.ResourceYield, Worker, Res, cave),
                        Is.EqualTo(15f).Within(Tolerance),
                        "the other source still gets the agnostic half and nothing more");
        }

        [Test]
        public void FlatFromBothBuckets_IsSummedBeforeThePercent()
        {
            var stats = new RunStats();
            stats.Add(Yield(flat: 1f));
            stats.Add(Yield(flat: 2f, source: quarry));
            stats.Add(Yield(percent: 0.5f, source: quarry));

            // (10 + 1 + 2) * 1.5 = 19.5
            Assert.That(stats.Apply(10f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(19.5f).Within(Tolerance));
        }

        [Test]
        public void SourceRespawn_IsScopedToItsSource_AndNotToAResource()
        {
            var stats = new RunStats();
            stats.Add(new StatModifier
            {
                id = StatId.SourceRespawn,
                sourceScope = quarry,
                // A stray resource scope: SourceRespawn's mask is Source ONLY, because a source already
                // fixes its resource. If Resource were in the mask, authoring just the source would key
                // the modifier under Food (the enum's zero) and it would never be found again.
                resourceScope = ResourceType.Metal,
                kind = ModifierKind.Percent, value = -0.5f,
            });

            Assert.That(stats.Apply(4f, StatId.SourceRespawn, source: quarry),
                        Is.EqualTo(2f).Within(Tolerance), "-50% halves the regrow delay");
            Assert.That(stats.Apply(4f, StatId.SourceRespawn, source: cave),
                        Is.EqualTo(4f).Within(Tolerance), "and leaves every other source alone");
        }

        [Test]
        public void SourceRespawn_WithNoSource_SpeedsUpEverything()
        {
            var stats = new RunStats();
            stats.Add(new StatModifier { id = StatId.SourceRespawn, kind = ModifierKind.Percent, value = -0.5f });

            Assert.That(stats.Apply(4f, StatId.SourceRespawn, source: quarry),
                        Is.EqualTo(2f).Within(Tolerance));
            Assert.That(stats.Apply(4f, StatId.SourceRespawn, source: cave),
                        Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void AllFourBuckets_MeetInOneFormula()
        {
            var stats = new RunStats();
            stats.Add(Yield(percent: 0.1f, source: quarry));                     // this worker, this source
            stats.Add(Yield(percent: 0.2f));                                     // this worker, any source
            var any = Yield(percent: 0.3f, source: quarry);
            any.anyProfession = true;
            stats.Add(any);                                                      // anyone, this source
            any = Yield(percent: 0.4f);
            any.anyProfession = true;
            stats.Add(any);                                                      // anyone, any source

            Assert.That(stats.Apply(10f, StatId.ResourceYield, Worker, Res, quarry),
                        Is.EqualTo(20f).Within(Tolerance), "all four: 10 * (1 + 1.0)");
            Assert.That(stats.Apply(10f, StatId.ResourceYield, Worker, Res, cave),
                        Is.EqualTo(16f).Within(Tolerance), "this worker elsewhere: 0.2 + 0.4");
            Assert.That(stats.Apply(10f, StatId.ResourceYield, UnitType.Lumberjack, Res, quarry),
                        Is.EqualTo(17f).Within(Tolerance), "someone else here: 0.3 + 0.4");
            Assert.That(stats.Apply(10f, StatId.ResourceYield, UnitType.Lumberjack, Res, cave),
                        Is.EqualTo(14f).Within(Tolerance), "someone else elsewhere: 0.4 only");
        }

        // The den's count is keyed by the ANIMAL's source. Fails if DenCapacity ever loses its ScopeOf
        // line: the `_ => None` default would turn "more boars" into more of every animal.
        [Test]
        public void DenCapacity_IsScopedToItsAnimal()
        {
            var stats = new RunStats();
            stats.Add(new StatModifier { id = StatId.DenCapacity, sourceScope = quarry, kind = ModifierKind.Flat, value = 1f });

            Assert.That(stats.ApplyCount(1, StatId.DenCapacity, source: quarry), Is.EqualTo(2));
            Assert.That(stats.ApplyCount(1, StatId.DenCapacity, source: cave), Is.EqualTo(1),
                        "another animal's den is left alone");
        }

        [Test]
        public void DenCapacity_WithNoSource_ReachesEveryDen()
        {
            var stats = new RunStats();
            stats.Add(new StatModifier { id = StatId.DenCapacity, kind = ModifierKind.Percent, value = 1f });

            Assert.That(stats.ApplyCount(1, StatId.DenCapacity, source: quarry), Is.EqualTo(2));
            Assert.That(stats.ApplyCount(2, StatId.DenCapacity, source: cave), Is.EqualTo(4));
        }

        [Test]
        public void StatWithoutASourceDimension_IgnoresAStraySource()
        {
            var stats = new RunStats();
            // UnitSpeed's mask has no Source, so this reference is meaningless authored data — exactly
            // what gets left behind in a perk asset. It must not make the modifier unreachable.
            stats.Add(new StatModifier
            {
                id = StatId.UnitSpeed,
                unitScope = Worker,
                sourceScope = quarry,
                kind = ModifierKind.Percent, value = 0.5f,
            });

            Assert.That(stats.Apply(2f, StatId.UnitSpeed, Worker), Is.EqualTo(3f).Within(Tolerance));
            Assert.That(stats.Apply(2f, StatId.UnitSpeed, Worker, default, cave),
                        Is.EqualTo(3f).Within(Tolerance),
                        "and a stray source on the QUERY side is just as irrelevant");
        }
    }
}
