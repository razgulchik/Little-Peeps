using UnityEngine;

namespace LittlePeeps
{
    // A placed structure — anything that stands on the grid. Collision handling + effect dispatch
    // live in the CollisionTarget base; Structure adds the definition it was built from.
    // Spawner structures add a Spawner component; resource structures (Tree/Wheat/Forge/Church) add
    // a ResourceSource component.
    //
    // Every building also pays, without a line in any prefab, what a perk makes it pay on top:
    //   - on a working hit (AdditionalResourcePerHit — Free Samples, "the market pays a food a hit"): PayExtra
    //     says what. WHEN is CollisionTarget.Work's rule — after the gates, and on a building with a payer of
    //     its own (a rock, the sawmill) only on a hit that payer worked; a house or a fence, with none, pays it
    //     on every working hit;
    //   - for a rested unit it sends back out (ResourcePerLaunch — Taxes, "a coin for every resident who goes
    //     out to work"): PayOnLaunch, which the Spawner calls on a launch. Not on a hit, so a unit bouncing
    //     against a house again and again earns it nothing.
    // A building no modifier names pays nothing and stays the plain wall it was. Only a building
    // StructureSystem has put up is given the ResourceSystem: a construction site is a Structure too, and it
    // pays nothing extra until it stands.
    public class Structure : CollisionTarget
    {
        public StructureDef def;

        [Tooltip("Where the tax leaves from — what a perk makes this building pay on top, on a hit or for a unit " +
                 "it sends out: its pickup effect and floating number. Empty = this transform. Apart from a " +
                 "ResourceSource's own fx anchor: that one belongs to what the source yields, this one to the " +
                 "tax alone.")]
        [SerializeField] private Transform taxFxAnchor;

        private static readonly ResourceType[] ResourceTypes =
            (ResourceType[])System.Enum.GetValues(typeof(ResourceType));

        private ResourceSystem resourceSystem;

        // Injected by StructureSystem on a building it puts up, like ResourceSource.Initialize.
        public void Initialize(ResourceSystem system) => resourceSystem = system;

        // Whether this building pays anything extra at all; only asked when the hit did nothing, to tell a
        // gate's refusal (Blocked) from a wall (Useless).
        protected override bool PaysExtra
        {
            get
            {
                for (int i = 0; i < ResourceTypes.Length; i++)
                    if (Amount(StatId.AdditionalResourcePerHit, ResourceTypes[i]) > 0f) return true;
                return false;
            }
        }

        protected override HitOutcome PayExtra(Unit unit)
            => Pay(StatId.AdditionalResourcePerHit, unit) ? HitOutcome.Worked : HitOutcome.None;

        // The Spawner has just sent `unit` back out, rested. No outcome: a launch is not a hit, and nothing shows
        // it but the pickup effect.
        public void PayOnLaunch(Unit unit) => Pay(StatId.ResourcePerLaunch, unit);

        // Every resource the run's modifiers name for this building under `stat`, through the production gateway
        // like any harvest. Out of the tax anchor, or the building's root without one — the same default a source
        // without an fx anchor uses. True = something was paid.
        private bool Pay(StatId stat, Unit unit)
        {
            if (unit == null) return false;

            bool paid = false;
            Vector3 origin = taxFxAnchor != null ? taxFxAnchor.position : transform.position;
            for (int i = 0; i < ResourceTypes.Length; i++)
            {
                float amount = Amount(stat, ResourceTypes[i]);
                if (amount <= 0f) continue;

                resourceSystem.AddHarvest(ResourceTypes[i], unit.Type, amount, origin);
                paid = true;
            }
            return paid;
        }

        // The base is 0: nothing until a modifier adds a flat amount. Read at the point of use, so a perk taken
        // mid-run reaches every building already standing.
        private float Amount(StatId stat, ResourceType type)
        {
            var stats = resourceSystem != null ? resourceSystem.Stats : null;
            return stats != null ? stats.Apply(0f, stat, res: type, structure: def) : 0f;
        }

        // Debug: fell or regrow every source of this structure at once — all the trees of a forest cell, when
        // picked on the forest itself (right-click the component header, Play Mode). One source at a time is
        // ResourceSource's own menu; this only runs it over the lot.
        [ContextMenu("Deplete Sources")]
        private void DebugDepleteSources()
        {
            if (!DebugInPlayMode()) return;
            foreach (var source in GetComponentsInChildren<ResourceSource>()) source.DepleteForDebug();
        }

        [ContextMenu("Regrow Sources")]
        private void DebugRegrowSources()
        {
            if (!DebugInPlayMode()) return;
            foreach (var source in GetComponentsInChildren<ResourceSource>()) source.RegrowForDebug();
        }

        private bool DebugInPlayMode()
        {
            if (Application.isPlaying) return true;
            Debug.LogWarning($"Structure '{name}': the debug menu works in Play Mode only.", this);
            return false;
        }
    }
}
