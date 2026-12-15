using UnityEngine;

namespace LittlePeeps
{
    public struct ResourceChangedEvent
    {
        public ResourceType ResourceType;
        public float NewValue;
    }

    // Published by ResourceSystem.AddHarvest for EVERY credited harvest. It sits on the single
    // production gateway on purpose: a resource path that skipped it would have no resources either,
    // so no source can ever ship without its feedback. Consumed by HarvestVfxSystem (pickup
    // particles) and, later, by the floating number — neither of which the gameplay side knows about.
    //
    // Key visuals on `Source` FIRST, then on `Type`: Wheat and Boar are both Food, so the def may bring a
    // look of its own, and only where it brings none is the resource's own used (ResourceIconSet).
    // `Source` is null for a gain that comes from no source — a resource a building pays on top
    // (AdditionalResourcePerHit, ResourcePerLaunch) — which then has only the resource's look.
    //
    // `Amount` is what actually reached the wallet, after the yield and production modifiers — the
    // number that floats up must be the number the player got.
    public struct HarvestedEvent
    {
        public ResourceSourceDef Source;
        public ResourceType Type;
        public float Amount;
        public Vector3 Position;
    }

    // Published by BumpView when a unit bounces off a structure that shows its bumps; BumpVfxSystem runs the
    // wave of arcs out of it — the one it keeps for the hit's verdict. Side is the face that was hit, as its
    // outward axis — one of up, down, left, right: footprints are boxes on the grid, and the wave's pixel art
    // may only turn by quarter turns.
    public struct BumpedEvent
    {
        public Vector3 Position;
        public Vector2Int Side;
        public HitVerdict Verdict;
    }

    // Published by CoastBump when a unit bounces off the island's edge; BumpVfxSystem runs a ripple over the water
    // from it. Position is already on the waterline — past the outline the art draws outside the land.
    public struct CoastBumpedEvent
    {
        public Vector3 Position;
    }

    public struct AgeStartedEvent
    {
        public int Age;
    }

    // Published by RunManager at the end of StartNewRun, once the new run is fully built. Systems that
    // CACHE the RunContext subscribe and re-bind, so a prestige doesn't leave them reading the run that
    // just ended. Systems RunManager initialises itself (Resource/Structure/Spawn) are not among them —
    // they are ordered dependencies of StartNewRun, not observers of it. The effect systems that outlive
    // a run (HarvestNumbers, HarvestVfxSystem, BumpVfxSystem) subscribe too, to drop what is still in flight
    // over the old island.
    public struct RunStartedEvent
    {
        public RunContext Run;
    }

    // Published by the AgeAdvancePanel "Next Age" button; handled by GameplayContainerState (enters ZoneSelection).
    public struct AgeAdvanceRequestedEvent { }

    // Published by ZoneSelectionUI when the player picks a zone card; handled by ZoneSelectionState,
    // which moves on to the age transition that grows the island by that zone. Same split as the perk
    // pick: the UI shows and reports, the state acts.
    public struct ZoneSelectedEvent
    {
        public ZoneOffer Offer;
    }

    // Published by the build panel hotkey (GameHotkeys): show the sell button, the tabs and the palette if
    // they are hidden, hide them if they are shown. Handled by BuildPanelToggle, which owns that state (its
    // own click flips it directly).
    public struct BuildPanelToggleRequestedEvent { }

    // Pushed by BuildPanelToggle whenever the player shows or hides the build panel. UIVisibility applies it
    // to the rows marked to follow it. Not a mode: the game runs the same either way — it is only how much
    // of the screen the panel takes.
    public struct BuildPanelShownEvent
    {
        public bool Shown;
    }

    // Published by the sell hotkey (GameHotkeys). SellButtonUI toggles the sell tool exactly as its click
    // does — PlacementController refuses it outside normal play — and BuildPanelToggle brings a hidden
    // panel back.
    public struct SellModeRequestedEvent { }

    // Published by the digit hotkeys (GameHotkeys): open the build panel's tab at this index (0 = key 1).
    // BuildTabBar opens it during normal play (an index past the last tab is ignored); BuildPanelToggle
    // brings a hidden panel back.
    public struct BuildTabRequestedEvent
    {
        public int Index;
    }

    // Published by BuildTabBar whenever the open build tab changes, the first one included (at its Start).
    // BuildPaletteUI shows that tab's cards, spawning them on the tab's first showing. It carries the tab
    // itself rather than its index, so the palette needs no copy of which tabs got a button.
    public struct BuildTabChangedEvent
    {
        public BuildTab Tab;
    }

    // Published by the back key (Esc, GameHotkeys). One step back from wherever the player is: normal play
    // opens the pause (GameplayContainerState), and on a menu it closes the topmost thing — a question,
    // then the settings (PauseState, MainMenuState). The screens over the game that freeze it (a zone or
    // perk pick, the end of a cycle, the meta screen) ignore it: each is a decision the game waits on.
    public struct BackRequestedEvent { }

    // Published by the HUD's menu button (PauseButtonUI): open the pause. Only from normal play
    // (GameplayContainerState) — the same door the back key opens, for the player who uses the mouse. Not
    // BackRequestedEvent: "back" means the topmost step back, which over the pause would close it again.
    public struct PauseRequestedEvent { }

    // Which screen the game is showing. Published by whichever gameplay state puts that screen up, so
    // "what is on screen" has exactly one source and the FSM stack IS that source — UIVisibility maps it
    // onto CanvasGroups, and no panel has to know about any other panel.
    //
    // [Flags] so a UI group can be authored as "visible in THESE modes" with one mask field in the
    // inspector. The event itself always carries exactly one of them.
    [System.Flags]
    public enum UIMode
    {
        Playing         = 1 << 0,
        // 1 << 1 was Build — building is part of Playing now. Left unused so masks authored before keep
        // their meaning bit for bit.
        ZonePick        = 1 << 2,
        PerkPick        = 1 << 3,
        AgeTransition   = 1 << 4,
        // 1 << 5 was PrestigeConfirm — the pier's "End this run?" question, gone with the offering cycle
        // (a run ends at OfferingEnd now). Left unused for the same reason as Build's bit.
        MetaUpgrades    = 1 << 6,
        OfferingEnd     = 1 << 7,
        MainMenu        = 1 << 8,
        Pause           = 1 << 9,
        // A message of the first run's guide over normal play (TutorialWindowState): the game stands still
        // and the HUD stays where it was, under the window.
        Tutorial        = 1 << 10,
    }

    // Published by a gameplay state when its screen goes up. Deliberately at the point the screen is
    // actually shown and not at the top of Enter: a state that aborts before showing anything (an age
    // whose cost moved between the click and here, a perk roll with nothing eligible in it) must not
    // make the mode blink for a frame, hiding the HUD behind a screen that never appeared.
    public struct UIModeChangedEvent
    {
        public UIMode Mode;

        // The mode the game boots into: the main menu, over the first island. A listener starts out in it
        // instead of waiting for the first event, because GameBootstrap.Awake publishes that event and
        // Unity gives no order between that Awake and the listener's OnEnable — so either the event
        // arrives, or it was missed and the listener already says the same thing. One constant, so the
        // listeners cannot disagree about where the game starts.
        public const UIMode BootMode = UIMode.MainMenu;
    }

    // Published by PlacementController when the player tries to build on a valid cell but can't
    // afford it; BuildPaletteUI plays a cue on the card of that structure.
    public struct BuildDeniedEvent
    {
        public StructureDef Def;
    }

    // Published by StructureSystem whenever one more or one fewer of a structure stands (built, generated,
    // sold, removed — never moved). The build palette refreshes on it: the count drives that card's price
    // and limit, and the build or sale behind it has just changed the resources too.
    public struct StructureCountChangedEvent
    {
        public StructureDef Def;
        public int Count;
    }

    // Published by anything with a hint while the pointer rests on it (a build card, a HUD perk cell).
    // HintView, the one hint window on the Canvas, shows Content next to Anchor after a short delay, on the
    // Side asked for. Publishing again with the same Owner while it is up refreshes the window in place.
    public struct HintShowEvent
    {
        public object Owner;
        public HintContent Content;
        public RectTransform Anchor;
        public HintSide Side;
    }

    // Where the hint window goes against its anchor. Above (the default) flips below when the Canvas top is
    // too close; Left — for a column at the screen's right edge — flips right when the left edge is.
    public enum HintSide
    {
        Above,
        Left,
    }

    // The pointer left that source. Ignored unless Owner is the one whose hint is up or pending — the card
    // just left must not close the hint the next card has already asked for.
    public struct HintHideEvent
    {
        public object Owner;
    }

    // Published by PerkSelectionUI when the player confirms a card; handled by PerkSelectionState, which
    // applies the perk and returns to normal play. The UI deliberately does NOT apply it itself: that is
    // what let the old stub cache a RunContext, and a cached run goes stale the first time a prestige
    // starts a new one.
    public struct PerkSelectedEvent
    {
        public PerkDef Perk;
    }

    // Published by PerkSystem.ApplyPerk once the perk has taken effect and stands in RunContext.perksChosen —
    // the one place a perk enters a run, whichever way it was picked. The HUD's perk panel adds a cell on it,
    // or raises the cell's level. Not PerkSelectedEvent: that one is a request, and the panel would hear it
    // before the perk is applied.
    public struct PerkAppliedEvent
    {
        public PerkDef Perk;
        public int Level;   // the level just taken, 1 the first time
    }

    // Published by TapSystem for a tap that reached at least one unit: how many it boosted and how many tired
    // ones it sent home. The first run's guide counts them (TutorialDirector); a tap that reached nobody is
    // not one.
    public struct PeepsTappedEvent
    {
        public int Boosted;
        public int SentHome;
    }

    // Published whenever an answer of the play rules may have changed (IPlayRules) — the first run's guide
    // moving to its next step, finding a field built on a plot, or letting the run go. What lays itself out from
    // the rules (UIVisibility, the build palette) lays itself out again; whatever asks at the moment it acts needs
    // nothing.
    public struct PlayRulesChangedEvent { }
}
