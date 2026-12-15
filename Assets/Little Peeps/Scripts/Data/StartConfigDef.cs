using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The whole starting state of a run, bundled into one asset: island seed, shape rules and start
    // biome, the house and the pier, resources, and stat modifiers. RunManager reads it in StartNewRun so a run's start is fully
    // data-driven. Keep several assets around (default / debug / test presets) and swap the reference
    // on RunManager to change what a run begins with — no code edits, no scene surgery.
    [CreateAssetMenu(menuName = "LittlePeeps/StartConfig")]
    public class StartConfigDef : ScriptableObject
    {
        [Tooltip("Seed of the island generator. 0 = a fresh random seed every run. The seed actually " +
                 "used is logged at run start, so any island can be reproduced by copying it here.")]
        public int islandSeed = 0;

        [Tooltip("Shape rules of the generated island: start and per-age area, minimum land width, " +
                 "bay limits. Hard constraints — see IslandRules.")]
        public IslandRules islandRules = new();

        [Tooltip("Biome of the starting zone: a gentle profile (no mountains or river, guaranteed food and " +
                 "wood). Empty = bare land.")]
        public BiomeDef startBiome;

        [Tooltip("The start island drawn by hand, the north row first. Empty = the generator shapes it. " +
                 "~ or a space: water. A dot: open land. H: the house, P: the pier, as many cells as they take. " +
                 "Any other letter is land too: one listed in Layout Objects grows that, one that is not only " +
                 "names its cells (the tutorial's plots). The ages' zones are generated either way.")]
        [TextArea(3, 16)] public string layout;

        [Tooltip("What the letters of the drawing grow. Each has to be among the start biome's objects.")]
        public List<LayoutObject> layoutObjects = new();

        [Tooltip("The starting house. The generator keeps a footprint for it in the start's clearing and " +
                 "places it through the normal StructureSystem path.")]
        public StructureDef house;

        [Tooltip("The pier, the way out to prestige. The generator stands it on the start's east coast and " +
                 "keeps the sea in front of it open for the whole run — it never moves.")]
        public StructureDef pier;

        [Tooltip("Resources the run begins with, one entry per type. Types not listed start at 0.")]
        public List<ResourceCost> startingResources = new();

        [Tooltip("Stat modifiers applied at run start (base+modifiers system). Real in-run sources " +
                 "(ages/perks/meta) push their own later; use this for a run's baseline or debug bonuses.")]
        public List<StatModifier> startingModifiers = new();

        [Tooltip("Meta perks every run begins with, as if taken in Ancestral Wisdom — the perks they open are " +
                 "offered too. For a test preset: no prestige points needed. The profile's own come on top; one " +
                 "that is in both counts once.")]
        public List<GlobalUpgradeDef> startingUpgrades = new();

        // The start drawn in `layout`. Null, with `problem` null as well, when there is no drawing — and null with
        // the reason when there is one that cannot be read.
        public IslandLayout ReadLayout(out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(layout)) return null;

            var objectOf = new Dictionary<char, StructureDef>();
            foreach (var entry in layoutObjects)
            {
                if (entry == null || entry.def == null || string.IsNullOrEmpty(entry.letter) || entry.letter.Length != 1)
                {
                    problem = "a Layout Object needs one letter and a structure";
                    return null;
                }
                objectOf[entry.letter[0]] = entry.def;
            }
            return IslandLayout.TryParse(layout, objectOf, out var read, out problem) ? read : null;
        }
    }

    // One letter of StartConfigDef.layout and what grows on its cells.
    [System.Serializable]
    public class LayoutObject
    {
        [Tooltip("One letter, as it stands on the drawing. Not H or P.")]
        public string letter;
        public StructureDef def;
    }
}
