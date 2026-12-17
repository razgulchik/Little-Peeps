using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LittlePeeps.Tests
{
    public class BuildPaletteTierTests
    {
        private const string CanvasPath = "Assets/Little Peeps/Prefabs/Elements/Canvas.prefab";
        private const string DataRoot = "Assets/Little Peeps/ScriptableObjects/";

        [Test]
        public void AllFourTierButtonsOpenTheBuildingsForTheirAges()
        {
            var canvas = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath);
            var bar = Object.Instantiate(canvas.GetComponentInChildren<BuildTabBar>(true));
            BuildTab openTab = null;
            void TrackTab(BuildTabChangedEvent e) => openTab = e.Tab;

            EventBus<BuildTabChangedEvent>.Subscribe(TrackTab);
            try
            {
                InvokeLifecycle(bar, "OnEnable");
                InvokeLifecycle(bar, "Start");
                var names = new[] { "Tier I", "Tier II", "Tier III", "Tier IV" };
                var ageRanges = new[] { (1, 1), (2, 3), (4, 6), (7, 20) };
                var buttons = bar.GetComponentsInChildren<BuildTabUI>();
                Assert.That(buttons.Length, Is.EqualTo(names.Length));
                Assert.That(openTab?.name, Is.EqualTo(names[0]));

                EventBus<BuildTabRequestedEvent>.Publish(new BuildTabRequestedEvent { Index = 3 });
                Assert.That(openTab.name, Is.EqualTo(names[3]));

                var seen = new List<StructureDef>();
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i].GetComponent<Button>().onClick.Invoke();
                    Assert.That(openTab.name, Is.EqualTo(names[i]));
                    var (firstAge, lastAge) = ageRanges[i];
                    foreach (var def in openTab.structures)
                    {
                        Assert.That(def, Is.Not.Null, openTab.name);
                        int unlockAge = Mathf.Max(RunContext.FirstAge, def.requiredAge);
                        Assert.That(unlockAge, Is.InRange(firstAge, lastAge), def.name);
                        Assert.That(seen.Contains(def), Is.False, $"Duplicate build card for {def.name}");
                        seen.Add(def);
                    }
                }
                var bridge = seen.Single(def => def.id == "bridge");
                Assert.That(bridge.requiredAge, Is.EqualTo(2));
                Assert.That(bridge.LockState(1, null), Is.EqualTo(StructureLock.Age));
                Assert.That(bridge.LockState(2, null), Is.EqualTo(StructureLock.None));
                var regularUnlocks = seen.Where(def => !def.lockedUntilPerk)
                    .ToLookup(def => Mathf.Max(RunContext.FirstAge, def.requiredAge), def => def.id);
                var byAge = new[]
                {
                    new[] { "house", "wheat", "bamboo", "fence" },
                    new[] { "farmer_rack", "lumberjack_rack", "bridge", "quarry" },
                    new[] { "miner_rack", "hunter_rack", "market", "goose_coop", "mine" },
                    new[] { "mill", "sawmill", "bloomery" },
                    new[] { "smithy", "stable", "sluice" },
                    new[] { "blacksmith_rack", "tavern" },
                    new[] { "church" },
                };
                Assert.That(regularUnlocks.Count, Is.EqualTo(byAge.Length));
                for (int i = 0; i < byAge.Length; i++)
                    Assert.That(regularUnlocks[i + 1], Is.EqualTo(byAge[i]), $"Age {i + 1}");
                Assert.That(seen.Where(def => def.lockedUntilPerk).Select(def => def.id),
                    Is.EquivalentTo(new[] { "rice_paddy" }));
            }
            finally
            {
                EventBus<BuildTabChangedEvent>.Unsubscribe(TrackTab);
                InvokeLifecycle(bar, "OnDisable");
                Object.DestroyImmediate(bar.gameObject);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void RicePaddyAppearsInTierIOnlyOnceTheRunHasItsPerk(int tabDuringPick)
        {
            var canvas = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath);
            var tiers = AssetDatabase.LoadAssetAtPath<BuildPaletteDef>(DataRoot + "BuildMode/Build Palette Def.asset").tabs;
            var perk = AssetDatabase.LoadAssetAtPath<UnlockStructurePerkDef>(DataRoot + "Perks/090 Unlock Rice Paddy.asset");
            var palette = Object.Instantiate(canvas.GetComponentInChildren<BuildPaletteUI>(true));
            var perks = palette.gameObject.AddComponent<PerkSystem>();
            var row = palette.GetComponentInChildren<BuildCardRow>(true);
            var run = new RunContext();

            void Open(BuildTab tab) => EventBus<BuildTabChangedEvent>.Publish(new BuildTabChangedEvent { Tab = tab });
            void StartRun(RunContext next) => EventBus<RunStartedEvent>.Publish(new RunStartedEvent { Run = next });
            BuildCardUI[] VisibleCards() => row.GetComponentsInChildren<BuildCardUI>();

            try
            {
                InvokeLifecycle(palette, "OnEnable");
                StartRun(run);
                Open(tiers[0]);
                var beforeUnlock = tiers[0].structures.Where(def => def != perk.structure).ToArray();
                Assert.That(VisibleCards().Select(card => card.Def), Is.EqualTo(beforeUnlock));
                float widthBeforeUnlock = row.preferredWidth;

                Open(tiers[tabDuringPick]);
                EventBus<UIModeChangedEvent>.Publish(new UIModeChangedEvent { Mode = UIMode.PerkPick });
                perks.ApplyPerk(perk, run);
                EventBus<UIModeChangedEvent>.Publish(new UIModeChangedEvent { Mode = UIMode.Playing });
                Assert.That(VisibleCards().Select(card => card.Def), Is.EqualTo(tiers[tabDuringPick].structures));

                Open(tiers[0]);
                Assert.That(VisibleCards().Select(card => card.Def), Is.EqualTo(tiers[0].structures));
                Assert.That(VisibleCards().Single(card => card.Def == perk.structure).IsLocked, Is.False);
                Assert.That(row.preferredWidth, Is.GreaterThan(widthBeforeUnlock));

                StartRun(new RunContext());
                Assert.That(VisibleCards().Select(card => card.Def), Is.EqualTo(beforeUnlock));
                Assert.That(row.preferredWidth, Is.EqualTo(widthBeforeUnlock));
                StartRun(run);
                Assert.That(VisibleCards().Select(card => card.Def), Is.EqualTo(tiers[0].structures));
            }
            finally
            {
                InvokeLifecycle(palette, "OnDisable");
                Object.DestroyImmediate(palette.gameObject);
            }
        }

        // Edit Mode does not run these play-mode callbacks.
        private static void InvokeLifecycle(MonoBehaviour component, string method) =>
            component.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
    }
}
