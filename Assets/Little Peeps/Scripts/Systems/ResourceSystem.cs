using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LittlePeeps
{
    // Manages resource amounts as ReactiveValues so UI auto-updates on change
    public class ResourceSystem : MonoBehaviour
    {
        [SerializeField] private bool logChanges = true; // debug: dump all resources to console on each change

        private readonly Dictionary<ResourceType, ReactiveValue<float>> resources = new();

        // The run's wallet (RunContext.resources): every change made here is written into it too, so the run
        // holds what the bar shows — the save reads it from there (RunManager.Capture). Bound like `harvested`:
        // a new run brings a new dictionary, and the ReactiveValues above, which outlive runs, carry it to the UI.
        private Dictionary<ResourceType, float> wallet;

        // The run's bonus layer, held so harvest gains can be scaled by yield/production modifiers.
        private RunStats stats;

        // Exposed for scene objects that have no other route to the run's stats — ResourceSource is
        // placed in the scene or spawned from a prefab and only ever gets this system injected. Read it
        // at the point of use and do NOT cache it: a new run brings a new sheet, and Initialize rebinds
        // this field while a cached copy would keep the finished run's bonuses forever.
        public RunStats Stats => stats;

        // The run's production ledger (RunContext.harvested), held so AddHarvest can credit it. Bound the
        // same way as `stats`: the dictionary belongs to the RunContext, so a new run brings a new one and
        // the totals reset with it — nothing here has to remember to zero anything.
        private Dictionary<ResourceType, float> harvested;

        // How many of each building stand (RunContext.standing), for the per-building yield bonus. Bound
        // like `harvested`: it belongs to the run, and StructureSystem keeps it.
        private Dictionary<StructureDef, int> standing;

        // The sources a perk has opened this run (RunContext.unlockedSources). Bound like `harvested`: it belongs
        // to the run, so a new run starts with every locked source shut again.
        private HashSet<ResourceSourceDef> unlockedSources;

        // Whether a source of this def may pay in this run (ResourceSourceDef.IsOpenWith). Asked at the point of
        // use, like Stats, for the same reason.
        public bool IsOpen(ResourceSourceDef def) => def != null && def.IsOpenWith(unlockedSources);

        // Populate ReactiveValues from RunContext starting amounts (one per ResourceType)
        public void Initialize(RunContext context)
        {
            wallet = context.resources;
            stats = context.stats;
            harvested = context.harvested;
            standing = context.standing;
            unlockedSources = context.unlockedSources;

            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            {
                float start = context.resources.TryGetValue(type, out var v) ? v : 0f;

                // REUSE the ReactiveValue; never replace it. The slot belongs to the resource TYPE,
                // which outlives every run — only the amount inside it belongs to the run. Replacing the
                // object on a new run would strand every subscriber on the finished run's instance,
                // which nothing writes to again: ResourcePanel binds once in Start(), so the whole
                // resource bar would freeze at whatever it read the moment the player prestiged, while
                // the real numbers moved on invisibly.
                //
                // Assigning also publishes the reset for free, so the bar visibly drops to the new run's
                // starting amounts instead of needing a second notification path to say so.
                if (resources.TryGetValue(type, out var rv)) rv.Value = start;
                else resources[type] = new ReactiveValue<float>(start);
            }
        }

        // Add (or subtract) delta; clamp to 0; publish ResourceChangedEvent. The one place the wallet changes
        // after Initialize — harvests and spends all come through here — so it is the one place that keeps the
        // run's own copy (`wallet`) equal to it.
        public void AddResource(ResourceType type, float delta)
        {
            if (!resources.TryGetValue(type, out var rv)) return;

            rv.Value = Mathf.Max(0f, rv.Value + delta);
            if (wallet != null) wallet[type] = rv.Value;
            EventBus<ResourceChangedEvent>.Publish(new ResourceChangedEvent
            {
                ResourceType = type,
                NewValue     = rv.Value,
            });

            if (logChanges) LogChange(type, delta);
        }

        // Credit a resource GAIN from a worker harvesting a source: applies the per-(worker, resource,
        // source) yield modifier, then the global production multiplier, then adds the result. This is
        // the one gateway for production — route every resource-generating path through it.
        // AddResource/Spend stay raw for spends, refunds and exact changes (which must NOT be
        // production-boosted).
        //
        // It takes the whole ResourceSourceDef rather than just its ResourceType because the def IS the
        // yield modifier's third scope: Market and Alpaka are both Coins, Wheat and Boar are both Food,
        // so a bonus meant for one would otherwise land on the other as well.
        //
        // `position` is where the harvest physically happened, and it is required rather than optional
        // for the same reason the credit is: this is the ONE place that knows a harvest was credited AND
        // by how much, so it is the only place that can announce it without a second path to keep in
        // sync. Feedback therefore rides the gateway — a future production route added here gets its
        // visuals for free, and one that skipped this method would have no resources either.
        public void AddHarvest(ResourceSourceDef source, UnitType worker, float baseAmount, Vector3 position)
        {
            if (source == null) return;
            Credit(source.resource, source, worker, baseAmount, position);
        }

        // The same gateway for a gain that comes from NO source: a resource a building pays on top of its
        // own (AdditionalResourcePerHit) or for a unit it sends out (ResourcePerLaunch — a house's tax). Only
        // the source-agnostic yield bonuses can reach
        // it, which is exactly right: a bonus scoped to the market is not a bonus on taxes. Its pickup
        // effect is the resource's own (HarvestVfxSystem).
        public void AddHarvest(ResourceType type, UnitType worker, float baseAmount, Vector3 position)
            => Credit(type, null, worker, baseAmount, position);

        private void Credit(ResourceType type, ResourceSourceDef source, UnitType worker, float baseAmount,
                            Vector3 position)
        {
            float amount = stats != null
                ? stats.Apply(stats.Apply(baseAmount, StatId.ResourceYield, worker, type, source,
                                          extraPercent: PerStructurePercent(type)),
                              StatId.ProductionGlobal)
                : baseAmount;

            // Book the run's production for the prestige payout. The CREDITED amount, after both
            // multipliers — a better-built village is worth more prestige, which is the whole point of
            // paying on production rather than on time.
            if (harvested != null)
                harvested[type] = (harvested.TryGetValue(type, out float total) ? total : 0f) + amount;

            AddResource(type, amount);

            // Announced AFTER crediting and with the CREDITED amount: what flies out of the field and
            // what floats up over it must be what actually reached the wallet, bonuses included.
            EventBus<HarvestedEvent>.Publish(new HarvestedEvent
            {
                Source   = source,
                Type     = type,
                Amount   = amount,
                Position = position,
            });
        }

        // The YieldPerStructure bonus for one resource: each kind of building standing, times its count.
        // Asked on every harvest rather than pushed on build and sell, so a mill counts from the moment it
        // is put up and stops the moment it is gone. The loop is over kinds of building, not buildings —
        // a couple of dozen entries at most.
        private float PerStructurePercent(ResourceType type)
        {
            if (standing == null) return 0f;

            float percent = 0f;
            foreach (var pair in standing)
                if (pair.Value > 0)
                    percent += pair.Value * stats.PercentOf(StatId.YieldPerStructure, res: type, structure: pair.Key);
            return percent;
        }

        // Debug: print the changed resource plus all current totals to the console.
        private void LogChange(ResourceType changed, float delta)
        {
            var sb = new StringBuilder();
            foreach (ResourceType t in Enum.GetValues(typeof(ResourceType)))
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(t).Append('=').Append(GetResource(t));
            }
            Debug.Log($"[Resources] {(delta >= 0 ? "+" : "")}{delta} {changed}  →  {sb}");
        }

        // Current amount for a resource type
        public float GetResource(ResourceType type)
        {
            return resources.TryGetValue(type, out var rv) ? rv.Value : 0f;
        }

        // Expose ReactiveValue so UI components can subscribe to OnChanged
        public ReactiveValue<float> GetReactive(ResourceType type)
        {
            return resources.TryGetValue(type, out var rv) ? rv : null;
        }

        // True if every entry in the cost list is currently affordable.
        public bool CanAfford(List<ResourceCost> cost)
        {
            if (cost == null) return true;
            for (int i = 0; i < cost.Count; i++)
                if (GetResource(cost[i].resourceType) < cost[i].amount) return false;
            return true;
        }

        // Deduct every entry in the cost list. Caller is responsible for checking CanAfford first.
        public void Spend(List<ResourceCost> cost)
        {
            if (cost == null) return;
            for (int i = 0; i < cost.Count; i++)
                AddResource(cost[i].resourceType, -cost[i].amount);
        }

        // The same pair for a BUILDING, whose price grows with how many already stand — `standing` is that
        // count (RunContext.CountOf). Entry by entry through StructureDef.CostAt, so no list is built per
        // call: the placement ghost asks this every frame.
        public bool CanAfford(StructureDef def, int standing)
        {
            if (def.cost == null) return true;
            for (int i = 0; i < def.cost.Count; i++)
                if (GetResource(def.cost[i].resourceType) < def.CostAt(i, standing)) return false;
            return true;
        }

        // How many of the next `wanted` the stock pays for if they are bought one after another — each at
        // the price its own place in the count gives it (standing, standing + 1, ...), all from the same
        // purse. Every cost entry is run out on its own, and the scarcest one decides.
        public int AffordableCount(StructureDef def, int standing, int wanted)
        {
            if (def.cost == null) return wanted;
            int count = wanted;
            for (int i = 0; i < def.cost.Count; i++)
            {
                float left = GetResource(def.cost[i].resourceType);
                int n = 0;
                while (n < count)
                {
                    left -= def.CostAt(i, standing + n);
                    if (left < 0f) break;
                    n++;
                }
                count = n;
            }
            return count;
        }

        public void Spend(StructureDef def, int standing)
        {
            if (def.cost == null) return;
            for (int i = 0; i < def.cost.Count; i++)
                AddResource(def.cost[i].resourceType, -def.CostAt(i, standing));
        }
    }
}
