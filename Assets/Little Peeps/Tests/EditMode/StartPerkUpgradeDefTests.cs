using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LittlePeeps.Tests
{
    // The meta perk that starts every run with one named perk. What is pinned: the perk lands in the run the
    // way a picked one does (perksChosen, its level, its effect), so a later roll offers its next level and a
    // save replays it — and the text the Ancestral Wisdom tip shows when nobody worded it.
    // ScriptableObjects, so these run in the Test Runner (and in the offline harness with the patched core).
    public class StartPerkUpgradeDefTests
    {
        private readonly List<Object> created = new();
        private RunContext run;

        [SetUp]
        public void SetUp()
        {
            created.Clear();
            run = new RunContext();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        private StatPerkDef TapPerk(int levels)
        {
            var perk = ScriptableObject.CreateInstance<StatPerkDef>();
            perk.id = "peep_talk";
            perk.title = "Peep Talk";
            perk.levels = levels;

            // +50% a level, as Peep Talk.
            var steps = new List<float>();
            for (int i = 0; i < levels; i++) steps.Add(0.5f);
            perk.modifiers = new List<LevelledModifier>
            {
                new LevelledModifier { id = StatId.TapBoostMultiplier, kind = ModifierKind.Percent, steps = steps },
            };
            created.Add(perk);
            return perk;
        }

        private StartPerkUpgradeDef Upgrade(PerkDef perk)
        {
            var upgrade = ScriptableObject.CreateInstance<StartPerkUpgradeDef>();
            upgrade.id = "start_" + perk.id;
            upgrade.perk = perk;
            created.Add(upgrade);
            return upgrade;
        }

        [Test]
        public void TheRunStartsWithThePerk_AtLevelOne_AndItsEffect()
        {
            var perk = TapPerk(3);

            run.Grant(Upgrade(perk));

            Assert.That(run.perksChosen, Is.EqualTo(new[] { perk }));
            Assert.That(run.PerkLevel(perk), Is.EqualTo(1));
            Assert.That(run.stats.Apply(2f, StatId.TapBoostMultiplier), Is.EqualTo(3f).Within(1e-4f));
        }

        // Two meta perks naming the same perk are two levels of it, as two picks would be.
        [Test]
        public void TwoSuchUpgrades_OnOnePerk_TakeItsFirstTwoLevels()
        {
            var perk = TapPerk(3);

            run.Grant(Upgrade(perk));
            run.Grant(Upgrade(perk));

            Assert.That(run.PerkLevel(perk), Is.EqualTo(2));
        }

        // A one-level perk already in the run is not taken twice.
        [Test]
        public void APerkAtItsLastLevel_IsNotTakenAgain()
        {
            var perk = TapPerk(1);
            run.TakePerk(perk);

            run.Grant(Upgrade(perk));

            Assert.That(run.PerkLevel(perk), Is.EqualTo(1));
        }

        [Test]
        public void NoPerk_GivesNothing()
        {
            var upgrade = ScriptableObject.CreateInstance<StartPerkUpgradeDef>();
            created.Add(upgrade);

            run.Grant(upgrade);

            Assert.That(run.perksChosen, Is.Empty);
            Assert.That(upgrade.GeneratedDescription(), Is.Empty);
        }

        // A continued run gets the perk back from the saved perksChosen, so the stat sheet rebuilt from the meta
        // perks alone must not hold it a second time.
        [Test]
        public void AddStats_AddsNothing()
        {
            var stats = new RunStats();

            Upgrade(TapPerk(3)).AddStats(stats);

            Assert.That(stats.Apply(2f, StatId.TapBoostMultiplier), Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void Description_NamesThePerk_AndItsLevelOnlyWhenItHasLevels()
        {
            Assert.That(Upgrade(TapPerk(3)).GeneratedDescription(), Is.EqualTo("START WITH PEEP TALK I"));
            Assert.That(Upgrade(TapPerk(1)).GeneratedDescription(), Is.EqualTo("START WITH PEEP TALK"));
        }
    }
}
