using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The parts of the HUD a play rule can put away (IPlayRules.IsHudShown). A UIVisibility row names the one
    // it belongs to; None = the row follows the mode alone, as every row did before.
    public enum HudPart
    {
        None,
        BuildPanel,   // the tabs, the palette and the build toggle
        Sell,         // the sell button
        OfferingBar,  // the time panel: the offering cycle's years
        AgePanel,     // the age and the EXPAND button
        PerkPanel,    // the perks taken this run
        Resources,    // the resource bar
    }

    // What the game may do right now, asked by the systems and the UI instead of being decided by each of them.
    // The answers below are the game's own (PlayRules.Normal); a directed run — the first one, which teaches the
    // game (TutorialDirector) — answers some of them differently for a while. Nothing that asks knows which:
    // the game asks rules, and the word "tutorial" lives only in the director.
    //
    // Every answer is read at the moment it matters, never cached: a rule can change between two frames
    // (PlayRulesChangedEvent says when, for the UI that lays itself out from them).
    public interface IPlayRules
    {
        // A unit on the field spends stamina (Unit). Off = its clock stands still.
        bool StaminaDrains { get; }

        // A tired unit gets home by itself: through a house's door when it bumps into one (Spawner.TryEnter), or
        // sent there when it is stuck (SpawnSystem). Off = only the player's tap takes it home; a drunk one still
        // comes in.
        bool TiredWalkIn { get; }

        // A house lets its rested units out (Spawner). Off = they stay in, rested, and leave the moment it is on
        // again.
        bool HouseLaunches { get; }

        // The heading a house at `origin` launches its units along, instead of a random open side with a
        // jitter (Spawner). Asked once per launch, so the answer may change from one to the next. False = no
        // say: the house picks as it always does.
        bool TryLaunchDirection(Vector2Int origin, out Vector2 direction);

        // Whether this structure's card is on the build panel at all (BuildPaletteUI).
        bool IsBuildCardShown(StructureDef def);

        // Whether it can be taken from there: its card is open and the controller hands it out (BuildPaletteUI,
        // PlacementController). A card shown but not buildable stands locked.
        bool IsBuildable(StructureDef def);

        // Whether this tab of the build panel can be opened (BuildTabBar): shut, its button takes no click and no
        // key, and the bar leaves it for one that can be.
        bool IsBuildTabPickable(BuildTab tab);

        // Whether `def` may go up with its origin at `origin` — on top of everything the grid already checks
        // (PlaceTool).
        bool AllowsCell(StructureDef def, Vector2Int origin);

        // Whether the sell tool can be taken (PlacementController).
        bool CanSell { get; }

        // Whether the offering cycle's clock runs at all (GameplayContainerState).
        bool OfferingClockRuns { get; }

        // Whether the cycle may end now, given whether the stock covers the offering. False = its clock stops
        // one step short of the end and waits there, the bar in its last year (OfferingSystem.Advance).
        bool OfferingMayEnd(bool canOffer);

        // Whether the next age can be bought now, on top of its price (GameplayContainerState, AgeAdvancePanel).
        bool CanAdvanceAge { get; }

        // The cards the next perk pick shows instead of a roll. Null = roll as usual (PerkSelectionState).
        IReadOnlyList<PerkDef> FixedPerkOffer { get; }

        // Whether a card on the perk screen can be taken (PerkSelectionUI).
        bool IsPerkPickable(PerkDef perk);

        // Whether a zone card can be picked (ZoneSelectionUI). The screen lets every card be picked when this
        // would leave none.
        bool IsZonePickable(ZoneOffer offer);

        // Whether the gods' wrath can be faced at the end of a cycle. Never false with `canOffer` false: a
        // cycle the stock cannot pay must have a way out.
        bool CanFaceWrath(bool canOffer);

        // The meta screen: whether a wisdom can be taken, given back, and whether the next island can start.
        bool IsUpgradePickable(GlobalUpgradeDef def);
        bool CanReturnUpgrade(GlobalUpgradeDef def);
        bool CanStartNextIsland { get; }

        // Whether this part of the HUD is on screen at all, on top of the mode (UIVisibility).
        bool IsHudShown(HudPart part);
    }

    // The game's own answers: everything allowed, nothing directed. What a system asks when it was handed no
    // rules (a test, a scene without the bootstrap).
    public sealed class PlayRules : IPlayRules
    {
        public static readonly IPlayRules Normal = new PlayRules();

        private PlayRules() { }

        public bool StaminaDrains => true;
        public bool TiredWalkIn => true;
        public bool HouseLaunches => true;

        public bool TryLaunchDirection(Vector2Int origin, out Vector2 direction)
        {
            direction = Vector2.zero;
            return false;
        }

        public bool IsBuildCardShown(StructureDef def) => true;
        public bool IsBuildable(StructureDef def) => true;
        public bool IsBuildTabPickable(BuildTab tab) => true;
        public bool AllowsCell(StructureDef def, Vector2Int origin) => true;
        public bool CanSell => true;
        public bool OfferingClockRuns => true;
        public bool OfferingMayEnd(bool canOffer) => true;
        public bool CanAdvanceAge => true;
        public IReadOnlyList<PerkDef> FixedPerkOffer => null;
        public bool IsPerkPickable(PerkDef perk) => true;
        public bool IsZonePickable(ZoneOffer offer) => true;
        public bool CanFaceWrath(bool canOffer) => true;
        public bool IsUpgradePickable(GlobalUpgradeDef def) => true;
        public bool CanReturnUpgrade(GlobalUpgradeDef def) => true;
        public bool CanStartNextIsland => true;
        public bool IsHudShown(HudPart part) => true;
    }
}
