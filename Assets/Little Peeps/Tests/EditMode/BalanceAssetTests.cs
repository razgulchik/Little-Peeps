using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // These checks load the shipped assets, rather than a second set of tuning numbers. They protect
    // against economic dead ends; production speed and player decisions still need a playtest.
    public class BalanceAssetTests
    {
        private const string Root = "Assets/Little Peeps/ScriptableObjects/";

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path + ".asset");
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        [Test]
        public void StartingWoodCanBuyWheatAndAnOrdinaryWorkerCanGrowTheOpeningEconomy()
        {
            var start = Load<StartConfigDef>("StartConfig/Start Config");
            var stock = start.startingResources.ToDictionary(c => c.resourceType, c => c.amount);
            var wheat = Load<StructureDef>("StructureDef/Buildings/Wheat");
            var bamboo = Load<StructureDef>("StructureDef/Buildings/Bamboo");
            Assert.That(wheat.LockState(1, null), Is.EqualTo(StructureLock.None));
            Assert.That(bamboo.LockState(1, null), Is.EqualTo(StructureLock.None));
            Assert.That(wheat.cost.Single().resourceType, Is.EqualTo(ResourceType.Wood));
            Assert.That(wheat.CostAt(0, 0), Is.LessThanOrEqualTo(stock[ResourceType.Wood]));
            Assert.That(bamboo.cost.Single().resourceType, Is.EqualTo(ResourceType.Food));
            foreach (var crop in new[] { wheat, bamboo })
                Assert.That(crop.prefab.GetComponent<ResourceSource>().Def.TryGetYield(UnitType.Unassigned, out float amount)
                            && amount > 0, Is.True, crop.name);
        }

        [Test]
        public void ARunWithoutPerksCanProduceTheResourcesForEachAgeAndOffering()
        {
            var run = new RunContext();
            var supply = new HashSet<ResourceType>();
            var palette = Load<BuildPaletteDef>("BuildMode/Build Palette Def");
            var cards = palette.tabs.SelectMany(tab => tab.structures).ToDictionary(def => def.id);
            var offerings = Load<OfferingScheduleDef>("OfferingDef/Offering Schedule Def");

            void CheckCost(IEnumerable<ResourceCost> cost, string purchase)
            {
                foreach (var row in cost.Where(row => row.amount > 0))
                    Assert.That(supply, Does.Contain(row.resourceType), $"{purchase} in Age {run.currentAge}");
            }

            StructureDef Build(string id)
            {
                var building = cards[id];
                Assert.That(building.LockState(run.currentAge, run), Is.EqualTo(StructureLock.None), id);
                CheckCost(building.cost, id);
                return building;
            }

            void Harvest(StructureDef structure, UnitType worker)
            {
                var source = structure.prefab.GetComponentInChildren<ResourceSource>(true).Def;
                Assert.That(source.TryGetYield(worker, out float amount), Is.True, structure.name);
                Assert.That(amount, Is.Positive, structure.name);
                supply.Add(source.resource);
            }

            void EnterAge(int age)
            {
                CheckCost(Load<AgeDef>($"Ages/Age {age}").resourceCost, $"entry to Age {age}");
                run.currentAge = age;
            }

            void CheckOfferings(int first, int last)
            {
                for (int cycle = first; cycle <= last; cycle++)
                    CheckCost(offerings.QuotaOf(cycle), $"offering {cycle}");
            }

            var startingObjects = Load<StartConfigDef>("StartConfig/Start Config").startBiome.profile.objects;
            foreach (string name in new[] { "Bush", "Birch" })
            {
                var node = Load<StructureDef>("StructureDef/" + name);
                Assert.That(startingObjects.Any(rule => rule.def == node && rule.chance == 1f && rule.minCount > 0), Is.True, name);
                Harvest(node, UnitType.Unassigned);
            }
            CheckOfferings(1, 2);

            EnterAge(2);
            Build("farmer_rack");
            Build("lumberjack_rack");
            var quarry = Build("quarry");
            Harvest(quarry, UnitType.Unassigned);
            var stone = quarry.prefab.GetComponent<ResourceSource>().Def;
            Assert.That(stone.TryGetYield(UnitType.Unassigned, out float ordinaryYield), Is.True);
            Assert.That(ordinaryYield, Is.EqualTo(0.5f));
            CheckOfferings(3, 4);

            EnterAge(3);
            var miner = Build("miner_rack").prefab.GetComponent<ToolRack>().Profession;
            Assert.That(stone.TryGetYield(miner.type, out float minerYield), Is.True);
            Assert.That(minerYield, Is.EqualTo(2f));
            Harvest(Load<StructureDef>("StructureDef/Rock"), miner.type);
            var market = Build("market");
            foreach (var terrain in new[] { TerrainType.Grass, TerrainType.Forest, TerrainType.Desert })
                Assert.That(IslandGrid.IsTerrainAllowed(terrain, market.allowedTerrain), Is.True, $"Market on {terrain}");
            Harvest(market, UnitType.Unassigned);
            CheckOfferings(5, 6);

            EnterAge(4);
            Build("bamboo");   // renewable fuel for the Bloomery
            Harvest(Build("bloomery"), UnitType.Unassigned);
            CheckOfferings(7, 8);

            EnterAge(5);
            Harvest(Build("sluice"), miner.type);
            Harvest(Build("smithy"), UnitType.Unassigned);
            CheckOfferings(9, offerings.cycles.Count);
            for (int age = 6; age <= 20; age++) EnterAge(age);
        }

        [TestCase(UnitType.Unassigned, 0.15f)]
        [TestCase(UnitType.Lumberjack, 0.3f)]
        public void ForestTreesPayTheirWoodYieldInBothLayouts(UnitType worker, float expected)
        {
            var grove = Load<StructureDef>("StructureDef/Forest");
            var trees = grove.prefab.GetComponentsInChildren<ResourceSource>(true);
            Assert.That(trees, Is.Not.Empty);
            foreach (var tree in trees)
            {
                Assert.That(tree.Def.resource, Is.EqualTo(ResourceType.Wood));
                Assert.That(tree.Def.TryGetYield(worker, out float wood), Is.True, tree.name);
                Assert.That(wood, Is.EqualTo(expected), tree.name);
            }
        }

        [TestCase("Meadow")]
        [TestCase("Forest")]
        [TestCase("Desert")]
        public void EveryExpansionChoice_CanSupplyStone_AcrossSeedsAndRepeatedGrowth(string biomeName)
        {
            var start = Load<StartConfigDef>("StartConfig/Start Config");
            var biome = Load<BiomeDef>("Biomes/" + biomeName);
            var rock = Load<StructureDef>("StructureDef/Rock");

            for (int seed = 1; seed <= 20; seed++)
            {
                var generator = new IslandGenerator(start.islandRules, seed);
                var first = generator.GenerateStart();
                var firstContent = generator.Populate(first, start.startBiome.profile,
                    start.house.Footprint, start.pier.Footprint);
                Assert.That(firstContent, Is.Not.Null, $"start, seed {seed}");
                generator.Commit(first, firstContent);

                for (int age = 2; age <= 5; age++)
                {
                    IslandSection grown = null;
                    foreach (var candidate in generator.Propose(3))
                    {
                        var content = generator.Populate(candidate, biome.profile);
                        if (content == null) continue;
                        grown = generator.Commit(candidate, content);
                        break;
                    }
                    string at = $"{biomeName}, seed {seed}, age {age}";
                    Assert.That(grown, Is.Not.Null, at);
                    Assert.That(grown.Content.objects.Values.Count(r => r.def == rock),
                        Is.GreaterThanOrEqualTo(biomeName == "Desert" ? 3 : 1), at);
                    Assert.DoesNotThrow(() => IslandContent.ValidateAll(generator.Sections), at);
                }
            }
        }

        // A start structure a meta perk adds has to fit the start the game ships with, together with all the
        // others: one that does not would leave the player on bare land. Its ground must let it stand there too.
        [Test]
        public void EveryStartStructureOfTheMetaPerks_FitsTheStartIsland()
        {
            var start = Load<StartConfigDef>("StartConfig/Start Config");
            var structures = Load<GlobalUpgradeCatalogueDef>("MetaDefs/Global Upgrade Catalogue Def").upgrades
                .OfType<StartStructureUpgradeDef>().Select(u => u.structure).ToList();
            Assert.That(structures, Is.Not.Empty);
            Assert.That(structures, Has.None.Null);
            foreach (var def in structures)
                Assert.That(def.allowedTerrain == null || def.allowedTerrain.Length == 0 ||
                            def.allowedTerrain.Contains(start.startBiome.profile.terrain), Is.True, def.name);

            var shapes = structures.Select(s => s.Footprint).ToList();
            for (int seed = 1; seed <= 50; seed++)
            {
                var generator = new IslandGenerator(start.islandRules, seed);
                var content = generator.Populate(generator.GenerateStart(), start.startBiome.profile,
                    start.house.Footprint, start.pier.Footprint, shapes);
                Assert.That(content, Is.Not.Null, $"seed {seed}");
                Assert.That(content.extraOrigins.Count, Is.EqualTo(structures.Count), $"seed {seed}");
            }
        }

        [Test]
        public void OfferingIntervalsIncreaseToThreeMinutesStartingWithOfferingSix()
        {
            var schedule = Load<OfferingScheduleDef>("OfferingDef/Offering Schedule Def");
            var openingSeconds = new[] { 90, 120, 150, 120, 120 };
            Assert.That(schedule.segmentSeconds, Is.EqualTo(10f));
            for (int cycle = 1; cycle <= schedule.cycles.Count; cycle++)
            {
                int seconds = cycle <= openingSeconds.Length ? openingSeconds[cycle - 1] : 180;
                Assert.That(schedule.SecondsOf(cycle), Is.EqualTo(seconds), $"Cycle {cycle}");
            }
        }

        [Test]
        public void OfferingMilestonesGrowThroughTheThirtiethCycle()
        {
            var schedule = Load<OfferingScheduleDef>("OfferingDef/Offering Schedule Def");
            var first = schedule.QuotaOf(1).ToDictionary(row => row.resourceType, row => row.amount);
            Assert.That(first.Count, Is.EqualTo(2));
            Assert.That(first[ResourceType.Food], Is.EqualTo(3f));
            Assert.That(first[ResourceType.Wood], Is.EqualTo(4f));

            var milestones = new Dictionary<int, int>
            {
                { 2, 27 }, { 3, 100 }, { 4, 316 }, { 5, 1_000 }, { 6, 1_189 },
                { 10, 7_500 }, { 20, 75_000 }, { 30, 750_000 }
            };
            Assert.That(schedule.cycles.Count, Is.EqualTo(30));
            float previous = 7;
            for (int cycle = 2; cycle <= schedule.cycles.Count; cycle++)
            {
                var quota = schedule.QuotaOf(cycle);
                Assert.That(quota.All(row => row.amount == Mathf.Floor(row.amount)), Is.True, $"Cycle {cycle}");
                float total = quota.Sum(row => row.amount);
                Assert.That(total, Is.GreaterThan(previous), $"Cycle {cycle}");
                if (milestones.TryGetValue(cycle, out int expected))
                    Assert.That(total, Is.EqualTo(expected), $"Cycle {cycle}");
                previous = total;
            }
            Assert.That(schedule.HasCycle(31), Is.False);
            Assert.That(schedule.QuotaOf(31), Is.Empty);
            Assert.That(schedule.SegmentsOf(31), Is.Zero);
        }

        [Test]
        public void OfferingsFollowTheResourceSetsOfTheAgeLadder()
        {
            var schedule = Load<OfferingScheduleDef>("OfferingDef/Offering Schedule Def");
            var earlyCosts = new[]
            {
                new[] { ResourceType.Food, ResourceType.Wood },
                new[] { ResourceType.Food, ResourceType.Wood, ResourceType.Stone },
                new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Coins },
                new[] { ResourceType.Stone, ResourceType.Coins, ResourceType.Metal },
            };
            int cycle = 1;
            for (int age = 2; age <= 20; age++)
            {
                var price = Load<AgeDef>($"Ages/Age {age}").resourceCost;
                var types = price.Select(row => row.resourceType).ToArray();
                Assert.That(types.Distinct().Count(), Is.EqualTo(types.Length));
                Assert.That(price.All(row => row.amount > 0), Is.True, $"Age {age}");
                if (age <= 5) Assert.That(types, Is.EquivalentTo(earlyCosts[age - 2]));
                int count = age <= 12 ? 2 : 1;
                for (int i = 0; i < count; i++, cycle++)
                {
                    var quota = schedule.QuotaOf(cycle);
                    Assert.That(quota.Select(row => row.resourceType), Is.EquivalentTo(types), $"cycle {cycle}");
                    Assert.That(quota.All(row => row.amount > 0), Is.True);
                }
            }
            Assert.That(cycle - 1, Is.EqualTo(schedule.cycles.Count));
        }

        [Test]
        public void ThePlayableSceneCanBuyEveryAgeThroughTwenty()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/SampleScene.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var ages = roots.SelectMany(go => go.GetComponentsInChildren<AgeSystem>(true)).Single();
                var wallet = roots.SelectMany(go => go.GetComponentsInChildren<ResourceSystem>(true)).Single();
                var offerings = roots.SelectMany(go => go.GetComponentsInChildren<OfferingSystem>(true)).Single();
                var schedule = Load<OfferingScheduleDef>("OfferingDef/Offering Schedule Def");
                Assert.That(new SerializedObject(offerings).FindProperty("schedule").objectReferenceValue, Is.SameAs(schedule));
                var run = new RunContext();
                wallet.Initialize(run);
                ages.Initialize(run);
                Assert.That(ages.LastAge, Is.GreaterThanOrEqualTo(20));
                for (int age = 2; age <= ages.LastAge; age++)
                {
                    var next = ages.NextAge;
                    Assert.That(next, Is.SameAs(Load<AgeDef>($"Ages/Age {age}")));
                    Assert.That(ages.CanAdvance, Is.False);
                    foreach (var row in next.resourceCost) wallet.AddResource(row.resourceType, row.amount);
                    Assert.That(ages.CanAdvance, Is.True);
                    new TriggerAgeCmd(wallet, run, next).Execute();
                    Assert.That(run.currentAge, Is.EqualTo(age));
                    Assert.That(next.resourceCost.All(row => wallet.GetResource(row.resourceType) == 0), Is.True);
                }
                Assert.That(ages.NextAge, Is.Null);
                Assert.That(ages.CanAdvance, Is.False);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // A perk that waits for a meta perk nobody can take would silently never be offered.
        [Test]
        public void EveryPerkThatWaitsForAMetaPerk_WaitsForOneTheScreenOffers()
        {
            var offered = Load<GlobalUpgradeCatalogueDef>("MetaDefs/Global Upgrade Catalogue Def").upgrades;
            foreach (var perk in Load<PerkCatalogueDef>("Perks/Perk Catalogue Def").perks)
                if (perk.requiresUpgrade != null)
                    Assert.That(offered, Does.Contain(perk.requiresUpgrade), perk.name);
        }

        [Test]
        public void DuplicateOfferingRows_RequireFullPayment_AndRefusalSpendsNothing()
        {
            var go = new GameObject("Offering payment test");
            var schedule = ScriptableObject.CreateInstance<OfferingScheduleDef>();
            try
            {
                schedule.cycles.Add(new OfferingQuota
                {
                    resources = new List<ResourceCost>
                    {
                        new() { resourceType = ResourceType.Food, amount = 15 },
                        new() { resourceType = ResourceType.Wood, amount = 5 },
                        new() { resourceType = ResourceType.Food, amount = 15 },
                    },
                });
                var run = new RunContext();
                run.resources[ResourceType.Food] = 15;
                run.resources[ResourceType.Wood] = 5;
                var resources = go.AddComponent<ResourceSystem>();
                resources.Initialize(run);
                var offerings = go.AddComponent<OfferingSystem>();
                var serialized = new SerializedObject(offerings);
                serialized.FindProperty("schedule").objectReferenceValue = schedule;
                serialized.FindProperty("resourceSystem").objectReferenceValue = resources;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                offerings.Initialize(run);

                Assert.That(offerings.CanOffer, Is.False);
                Assert.That(offerings.TryOffer(), Is.False);
                Assert.That(resources.GetResource(ResourceType.Food), Is.EqualTo(15));
                Assert.That(resources.GetResource(ResourceType.Wood), Is.EqualTo(5));

                resources.AddResource(ResourceType.Food, 15);
                Assert.That(offerings.TryOffer(), Is.True);
                Assert.That(resources.GetResource(ResourceType.Food), Is.Zero);
                Assert.That(resources.GetResource(ResourceType.Wood), Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(schedule);
                EventBus<ResourceChangedEvent>.Clear();
            }
        }
    }
}
