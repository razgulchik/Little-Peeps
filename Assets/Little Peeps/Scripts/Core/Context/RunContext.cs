using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // Holds all data for a single run; reset on prestige
    public class RunContext
    {
        // The run's seed: the island is generated from it, and every roll the run makes is derived from it and
        // the roll's number — so a game closed on a choice and continued is offered the same choice again. Set
        // by RunManager as the run is built, and carried by its save.
        public int seed;

        // How many perk rolls the run has made: the number the next one is derived from (PerkSystem.RollPerks).
        public int perkRolls;

        // The wallet. Filled with the starting amounts before the run is built (start config, meta perks — or the
        // save, on Continue); from then on ResourceSystem keeps it equal to what the bar shows, so the save takes
        // the wallet as it stands. Change it through ResourceSystem during a run: a write here alone would not
        // reach the bar.
        public Dictionary<ResourceType, float> resources = new();
        public Dictionary<Vector2Int, StructureInstance> structures = new();
        public Dictionary<Edge, EdgeInstance> fences = new();

        // What stands OVER another structure (StructureDef.onWater: a bridge over the river), by its cell. Apart
        // from `structures`, where the river it covers keeps its own entry at that same cell.
        public Dictionary<Vector2Int, StructureInstance> bridges = new();

        // The mines, by the stretch of mountain side each is dug into. They take no cell: the mountain behind one
        // is in `structures` like any other.
        public Dictionary<MineSpot, StructureInstance> mines = new();

        // How many of each structure stand on the island: cells, bridges, mines and fences, generated ones included.
        // Kept by StructureSystem where structures are built and removed; read through
        // CountOf, for the build limit and the growing price (StructureDef.AtLimit / CostAt). Derivable
        // from structures + bridges + mines + fences, so it needs no place in a save.
        public Dictionary<StructureDef, int> standing = new();

        // ReferenceEquals: the dictionary only needs a non-null key, not Unity's "destroyed equals null".
        public int CountOf(StructureDef def) =>
            !ReferenceEquals(def, null) && standing.TryGetValue(def, out int n) ? n : 0;

        // The age NUMBER the player sees: a run starts in the Age I, and every transition bought adds one.
        // Every age-gated field the designer types in (StructureDef.requiredAge, PerkDef.minAge) is on this
        // same scale, so it is compared as it stands — no +1 anywhere. Transitions bought so far =
        // currentAge - FirstAge.
        public const int FirstAge = 1;
        public int currentAge = FirstAge;

        // Every perk level taken this run, in the order taken: a perk at level 3 stands here three times.
        // The one record of perks — the level and the first-taken order are both read off it, so nothing
        // beside it can disagree, and replaying it in order rebuilds the run's perks.
        public List<PerkDef> perksChosen = new();

        // How many levels of `perk` the run has taken: 0 = not taken.
        public int PerkLevel(PerkDef perk)
        {
            int level = 0;
            for (int i = 0; i < perksChosen.Count; i++)
                if (ReferenceEquals(perksChosen[i], perk)) level++;
            return level;
        }

        // Take the next level of `perk`: apply that level's step and record it, in this order, so a perk's own
        // ApplyPerk still sees the levels before it. The one way a perk gets into a run — picked from the cards
        // (PerkSystem.ApplyPerk), replayed from a save (RunManager), given at the start by a meta perk
        // (StartPerkUpgradeDef). Returns the level taken; 0, and nothing done, when the last one is already
        // taken or there is no perk.
        public int TakePerk(PerkDef perk)
        {
            if (perk == null) return 0;

            int level = PerkLevel(perk) + 1;
            if (level > perk.MaxLevel) return 0;

            perk.ApplyPerk(this, level);
            perksChosen.Add(perk);
            return level;
        }

        // The meta perks in effect this run, each once: the ones the profile holds and the ones the start config
        // gives. Put in by Grant and by nothing else. Read by the perks that wait for one
        // (PerkDef.requiresUpgrade). Decided as the run is built and never after, so a save needs no more than the
        // profile and the config.
        public List<GlobalUpgradeDef> upgrades = new();

        // Put a meta perk into the run. Once: one the config gives and the profile holds as well counts once.
        public void Grant(GlobalUpgradeDef upgrade)
        {
            if (upgrade == null || upgrades.Contains(upgrade)) return;

            upgrades.Add(upgrade);
            upgrade.ApplyToRun(this);
        }

        // The offering cycle (OfferingSystem): the cycle the run is in (1-based) and the seconds of play it
        // has run for. Plain numbers, kept here rather than on the system so a save can carry them like the
        // age. A cycle past the last entry means the run has finished a finite schedule. The seconds
        // are a double for playSeconds' sake, see there.
        public int offeringCycle = 1;
        public double offeringElapsed;

        // Seconds of normal play so far — every screen over the game stops it, like the offering clock.
        // Counted by GameplayContainerState, read by PrestigeFormula. A double: it runs for the whole run,
        // and a long float sum of frame times drifts. offeringElapsed must be one too: a run can only end
        // where a cycle ends, which may be exactly on a paid interval, and a cycle clock that had drifted
        // ahead of this one would end it a moment short and lose the point.
        public double playSeconds;

        // Seconds of the whole run: normal play and every screen over it — the picks, the zone, the island
        // rising, the offering's question — but not the pause, and not the meta screen after the run's end.
        // Real time, since those screens stop the game's clock. Counted by GameplayContainerState, sent as the
        // run ends (Statistics); runSeconds − playSeconds is the time spent on the screens. A double, for
        // playSeconds' reason.
        public double runSeconds;

        // Perk picks the run is owed at its start, shown one after another before play begins: one from
        // StartPerkPickUpgradeDef. GameplayContainerState opens the first, PerkSelectionState counts them down
        // and shows the rest in the same sitting. A pick that finds nothing to offer drops what is left — the
        // roll would only come up empty again.
        public int perkPicksOwed;

        // How many ages the run can still enter without paying: from the start by a meta perk (FreeAgeUpgradeDef),
        // or added mid-run by a perk (FreeAgePerkDef). While this is above zero the next age is a free one.
        // TriggerAgeCmd uses them up.
        public int freeAgesLeft;

        // Whether a unit goes home by itself the moment it runs out of stamina, from TiredGoHomeUpgradeDef. Read
        // by the units as they tire (SpawnSystem.TiredGoHome).
        public bool tiredGoHome;

        // The camera view the player picked with + and − this run, as an index into CameraController's zoom
        // levels; NotChosen until the first press. While it is NotChosen the view follows the age instead (close
        // at the start, the default view from the age CameraController names) — so this one number is both the
        // player's view and whether there is one, and a continued run looks the way the left one did.
        public const int NotChosen = -1;
        public int chosenZoom = NotChosen;

        // The first run's guide (TutorialDirector): the step it is on, NoTutorial for a run it does not guide —
        // every run but the first, and the first one once it is skipped or finished. Saved with the run, so a
        // continued run picks the step up again.
        public const int NoTutorial = -1;
        public int tutorialStep = NoTutorial;

        // Whether the run was built from the guide's own start config (its island, RunManager.UseTutorialStart) —
        // kept when the guide lets the run go, since that island is what a saved run is read back with.
        public bool tutorialStart;

        // Structures that stand on the start island beside the house and the pier, from StartStructureUpgradeDef.
        // Read once, as the island is generated (RunManager.StartNewRun).
        public List<StructureDef> startStructures = new();

        // Structures a perk has opened this run (UnlockStructurePerkDef), read by StructureDef.LockState
        // for the ones marked lockedUntilPerk. Derived from perksChosen, so it stays rebuildable like the
        // stat sheet: replaying the chosen perks restores it.
        public HashSet<StructureDef> unlockedStructures = new();

        // Resource sources a perk has opened this run (UnlockSourcePerkDef), read by ResourceSource for the
        // defs marked lockedUntilPerk — berries on fences. Derived from perksChosen like the set above.
        public HashSet<ResourceSourceDef> unlockedSources = new();

        // Everything PRODUCED this run, per type, as credited by ResourceSystem.AddHarvest — the single
        // production gateway. Spends and sell refunds go through AddResource and never land here, so the
        // prestige payout built on this ledger cannot be farmed by cycling build → sell → build.
        // Plain numbers, so it stays inside the "run state must be rebuildable" rule for free.
        public Dictionary<ResourceType, float> harvested = new();

        // Accumulated bonus layer (base+modifiers stat system). Fresh per run → resets on prestige.
        public RunStats stats = new();
    }

    // Runtime pairing of a structure's definition and its live MonoBehaviour
    public class StructureInstance
    {
        public StructureDef Def;
        public Structure RuntimeObject;
        public Vector2Int Cell;

        // A mine only: the side of the mountain it is dug in from, with Cell the rock behind its door (MineSpot).
        // None for everything that stands on cells.
        public MineDoor Side;
        public bool IsMine => Side != MineDoor.None;
        public MineSpot Spot => new MineSpot(Cell, Side);

        // Still a construction site (StructureSystem.PlaceStructure until CompleteSite): RuntimeObject is
        // the site, not the building. Read where the difference matters — animals keep off a site
        // (AnimalSpawner.IsBlocked), since it waits for its spot to clear.
        public bool UnderConstruction;
    }

    // Runtime pairing of an edge-placed structure (fence) with its live MonoBehaviour. Parallel to
    // StructureInstance, but keyed by the Edge it sits on instead of a cell.
    public class EdgeInstance
    {
        public StructureDef Def;
        public Structure RuntimeObject;
        public Edge Edge;

        // Still a construction site (StructureSystem.PlaceEdgeStructure until CompleteEdgeSite), as
        // StructureInstance.UnderConstruction — a saved run puts it back up as one.
        public bool UnderConstruction;
    }
}
