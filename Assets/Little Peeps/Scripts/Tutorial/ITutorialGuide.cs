using UnityEngine;

namespace LittlePeeps
{
    // The first run's guide as the UI sees it (TutorialDirector): what the goal line says, where the pointer
    // points, and whether the guide's window is up — while it is, the line and the pointer step aside. Read
    // every frame; nothing here is pushed.
    public interface ITutorialGuide
    {
        // The goal line under the age panel, and the smaller line under it. Null = nothing to say.
        string Goal { get; }
        string Hint { get; }

        TutorialPointer Pointer { get; }

        // Where the guide is, as "1.2" (section.stage) — the plaque over the goal line, kept up under the guide's
        // own window too, so a screenshot says where it was taken. Null = not guiding.
        string StepLabel { get; }

        bool WindowOpen { get; }
    }

    // What the pointer points at. The guide names the thing; the pointer finds it on screen (TutorialPointerUI)
    // — and for Build, the way to it: the build toggle while the panel is tucked away, the tab while another
    // one is open, the card, and once the structure is in hand, the cell.
    public enum PointerKind
    {
        None,
        Build,        // Structure, and the cell to put it on (World, when HasCell)
        World,        // a thing on the island: a peep
        TimeBar,      // the offering cycle's bar
        PayButton,    // Pay the Offering
        WrathButton,  // Face the Wrath
        PerkCard,     // Perk on the perk screen
        AgeAdvance,   // the EXPAND button
        ZoneCard,     // Biome's card on the zone screen
        Upgrade,      // Upgrade's cell on the meta screen
        NextIsland,   // the meta screen's way out
    }

    public struct TutorialPointer
    {
        public PointerKind Kind;
        public StructureDef Structure;
        public Rect World;   // what must stay in sight under the arrow; of no size = the arrow points right at it
        public bool HasCell;
        public PerkDef Perk;
        public BiomeDef Biome;
        public GlobalUpgradeDef Upgrade;

        public static TutorialPointer None => default;
        public static TutorialPointer At(PointerKind kind) => new() { Kind = kind };
        public static TutorialPointer AtWorld(Rect world) => new() { Kind = PointerKind.World, World = world };
    }
}
