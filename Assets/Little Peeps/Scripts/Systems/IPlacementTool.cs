using UnityEngine;

namespace LittlePeeps
{
    // What the left button does in the world right now: Place, Sell, or — with nothing taken from the panel — the
    // bare hand (BareHand). Exactly one is active at a time; PlacementController routes input to it and swaps it
    // when the panel selection changes.
    //
    // The contract that matters is Exit: a tool may leave NOTHING behind — no ghost, no tinted structure, no unit
    // held. Every switch and every end of normal play go through it, so if a tool forgets to undo something,
    // the leftover outlives the tool that made it.
    public interface IPlacementTool
    {
        // Becoming the active tool — or, for the bare hand, normal play beginning or coming back with it in hand.
        void Enter();

        // Ceasing to be active (tool switch, or normal play giving way to another screen). Must undo
        // everything Enter/Tick/Press put on screen.
        void Exit();

        // Per-frame preview at the cursor.
        void Tick(Vector2 cursor);

        // Left button down in the world (already filtered: never fires over UI).
        void Press(Vector2 world);

        // That button back up — wherever the cursor is by then, the panel included. Comes only after a
        // Press, but not always to the tool that got it (a card picked mid-hold swaps the tool), so a tool
        // with nothing under way ignores it.
        void Release(Vector2 world);

        // Right click. True = the tool had an action in progress and consumed the click (a fence stroke
        // being drawn is dropped). False = nothing to cancel, so the controller clears back to the empty
        // hand.
        bool Cancel();
    }

    // The systems every tool needs, bundled so each tool takes one constructor argument instead of five.
    // Passed by the controller, which owns the inspector-wired references.
    public sealed class PlacementContext
    {
        public readonly IslandSystem Island;
        public readonly StructureSystem Structures;
        public readonly ResourceSystem Resources;
        public readonly PlacementVisuals Visuals;

        // What the play rules allow on top of the grid (IPlayRules.AllowsCell). Set by the controller, which
        // is handed them by GameBootstrap; the game's own answers until then.
        public IPlayRules Rules = PlayRules.Normal;

        public PlacementContext(IslandSystem island, StructureSystem structures, ResourceSystem resources,
                                PlacementVisuals visuals)
        {
            Island = island;
            Structures = structures;
            Resources = resources;
            Visuals = visuals;
        }

        // Fetched through the system on every use rather than cached, exactly as before the tools existed.
        public IslandGrid Grid => Island.Grid;
    }
}
