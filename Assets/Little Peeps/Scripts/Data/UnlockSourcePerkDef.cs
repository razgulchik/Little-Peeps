using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // A perk that opens a resource source for the rest of the run — berries on every fence (Bramble Rails).
    // The source twin of UnlockStructurePerkDef: opening is a GATE, not a stat, so it lands in
    // RunContext.unlockedSources, and each ResourceSource of the def asks there (ResourceSystem.IsOpen). Only
    // a def marked lockedUntilPerk is shut in the first place; on any other this perk changes nothing (its
    // inspector says so). What the source pays and how fast it regrows stay on its def, like every source's:
    // the perk only opens it.
    //
    // A source def has no player-facing name to build a line from, so the card is worded by hand
    // (Description).
    [CreateAssetMenu(menuName = "LittlePeeps/Perks/Unlock Source Perk")]
    public class UnlockSourcePerkDef : PerkDef
    {
        [Tooltip("The resource source this perk opens. Tick 'Locked Until Perk' on it, or it pays from the " +
                 "start and this perk does nothing.")]
        public ResourceSourceDef source;

        // What the source pays: Bramble → Food.
        protected override void AddResources(List<ResourceType> into)
        {
            if (source != null) into.Add(source.resource);
        }

        // One level: a source is either open or not. Every source of the def already standing sees it at once
        // (ResourceSource listens for PerkAppliedEvent).
        public override void ApplyPerk(RunContext context, int level)
        {
            if (context != null && source != null) context.unlockedSources.Add(source);
        }
    }
}
