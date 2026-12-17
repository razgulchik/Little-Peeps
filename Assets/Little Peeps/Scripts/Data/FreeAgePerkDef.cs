using UnityEngine;

namespace LittlePeeps
{
    // A perk that makes the run's next expansion free — the one after the perk is taken, whenever the player
    // buys it. The run twin of the meta perk FreeAgeUpgradeDef, and it feeds the same count: TriggerAgeCmd uses
    // it up, the button (AgeAdvancePanel) and the price tag (AgeCostPanel) read it off the run.
    //
    // Nothing to author beyond the card itself, so the card is worded by hand (Description).
    [CreateAssetMenu(menuName = "LittlePeeps/Perks/Free Age Perk")]
    public class FreeAgePerkDef : PerkDef
    {
        // The count is saved as it stands, free ages already used included, so a continued run takes it from the
        // save and not from this being replayed (RunManager.TryRestoreRun).
        public override void ApplyPerk(RunContext context, int level)
        {
            if (context != null) context.freeAgesLeft++;
        }
    }
}
