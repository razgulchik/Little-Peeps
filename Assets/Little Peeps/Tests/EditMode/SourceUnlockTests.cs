using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // A resource source shut behind a perk (ResourceSourceDef.lockedUntilPerk) and the perk that opens it
    // (UnlockSourcePerkDef) — berries on fences, Bramble Rails. The source twin of StructureUnlockTests: the
    // rule lives on the def (IsOpenWith), the run holds what was opened (RunContext.unlockedSources), and a
    // fresh run starts shut again.
    public class SourceUnlockTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private ResourceSourceDef berries;
        private UnlockSourcePerkDef perk;
        private GameObject host;      // the component tests' fence and systems — reset per test
        private GameObject systems;

        [SetUp]
        public void SetUp()
        {
            host = null;
            systems = null;
            berries = ScriptableObject.CreateInstance<ResourceSourceDef>();
            berries.resource = ResourceType.Food;
            berries.workerYields = new[] { new WorkerYield { worker = UnitType.Farmer, amount = 0.25f } };
            perk = ScriptableObject.CreateInstance<UnlockSourcePerkDef>();
            perk.source = berries;
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
            if (systems != null) Object.DestroyImmediate(systems);
            if (berries != null) Object.DestroyImmediate(berries);
            if (perk != null) Object.DestroyImmediate(perk);
        }

        // --- the rule --------------------------------------------------------------------------------

        [Test]
        public void APlainSource_IsOpen_WithOrWithoutARun()
        {
            Assert.That(berries.IsOpenWith(new HashSet<ResourceSourceDef>()), Is.True);
            Assert.That(berries.IsOpenWith(null), Is.True);
        }

        [Test]
        public void ALockedSource_StaysShut_UntilTheRunHasOpenedIt()
        {
            berries.lockedUntilPerk = true;
            var run = new RunContext();

            Assert.That(berries.IsOpenWith(run.unlockedSources), Is.False);
            Assert.That(berries.IsOpenWith(null), Is.False, "no run has opened nothing");

            run.unlockedSources.Add(berries);
            Assert.That(berries.IsOpenWith(run.unlockedSources), Is.True);
        }

        // --- the perk --------------------------------------------------------------------------------

        [Test]
        public void ThePerk_OpensItsSource_ForThatRunOnly()
        {
            berries.lockedUntilPerk = true;
            var run = new RunContext();

            perk.ApplyPerk(run, 1);

            Assert.That(berries.IsOpenWith(run.unlockedSources), Is.True);
            Assert.That(berries.IsOpenWith(new RunContext().unlockedSources), Is.False,
                        "a fresh run (prestige) starts shut again");
        }

        [Test]
        public void APerkWithNoSource_IsInert()
        {
            perk.source = null;
            var run = new RunContext();

            Assert.DoesNotThrow(() => perk.ApplyPerk(run, 1));
            Assert.DoesNotThrow(() => perk.ApplyPerk(null, 1));
            Assert.That(run.unlockedSources, Is.Empty);
        }

        [Test]
        public void ThePerkCard_ShowsTheResourceTheSourcePays()
        {
            var resources = new List<ResourceType>();
            perk.GetResources(resources);

            Assert.That(resources, Is.EqualTo(new[] { ResourceType.Food }));
        }

        [Test]
        public void ThePerkCard_IsWordedByHand()
        {
            Assert.That(perk.DescriptionAt(1), Is.Empty, "a source has no name to build a line from");

            perk.description = "BERRIES GROW ON FENCES";
            Assert.That(perk.DescriptionAt(1), Is.EqualTo("BERRIES GROW ON FENCES"));
        }

        // --- the source on a host (components: Test Runner only) -------------------------------------

        private ResourceSource MakeSource(RunContext run)
        {
            systems = new GameObject("systems");
            var resourceSystem = systems.AddComponent<ResourceSystem>();
            resourceSystem.Initialize(run);

            host = new GameObject("fence");
            var source = host.AddComponent<ResourceSource>();
            typeof(ResourceSource).GetField("def", PrivateInstance).SetValue(source, berries);
            source.Initialize(resourceSystem, null, null);
            return source;
        }

        [Test]
        public void ALockedSource_PaysNobody_UntilTheRunTakesThePerk()
        {
            berries.lockedUntilPerk = true;
            var run = new RunContext();
            var source = MakeSource(run);

            Assert.That(source.IsOpen, Is.False);
            Assert.That(source.Accepts(UnitType.Farmer), Is.False, "shut: the fence is a plain wall");

            perk.ApplyPerk(run, 1);

            Assert.That(source.IsOpen, Is.True);
            Assert.That(source.IsReady, Is.True, "opened, it comes up ripe");
            Assert.That(source.Accepts(UnitType.Farmer), Is.True);
        }

        // Opened tells the view once, on the perk that opens the source — not on every perk taken after it.
        [Test]
        public void Opened_FiresOnce_OnThePerkThatOpensIt()
        {
            berries.lockedUntilPerk = true;
            var run = new RunContext();
            var source = MakeSource(run);
            int opened = 0;
            source.Opened += () => opened++;
            var onPerk = typeof(ResourceSource).GetMethod("OnPerkApplied", PrivateInstance);

            onPerk.Invoke(source, new object[] { new PerkAppliedEvent { Perk = perk, Level = 1 } });
            Assert.That(opened, Is.EqualTo(0), "the perk has not been applied to this run yet");

            perk.ApplyPerk(run, 1);
            onPerk.Invoke(source, new object[] { new PerkAppliedEvent { Perk = perk, Level = 1 } });
            onPerk.Invoke(source, new object[] { new PerkAppliedEvent { Perk = perk, Level = 1 } });
            Assert.That(opened, Is.EqualTo(1));
        }
    }
}
