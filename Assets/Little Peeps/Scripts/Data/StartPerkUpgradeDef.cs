using UnityEngine;

namespace LittlePeeps
{
    // A meta perk that opens every run with one particular perk already taken — at its first level, as if it
    // had been picked from the cards. Not a pick (that is StartPerkPickUpgradeDef, which rolls): the perk is
    // named here and nothing is shown.
    //
    // The perk goes in through RunContext.TakePerk, the way a picked one does, so everything a picked perk
    // does follows by itself: the HUD cell, the next level offered by a later roll (Peep Talk I → II), the
    // perks it opens (Unlock Rice Paddy → Rice Terraces), and a save that replays it like any other.
    [CreateAssetMenu(menuName = "LittlePeeps/Meta/Start Perk")]
    public class StartPerkUpgradeDef : GlobalUpgradeDef
    {
        [Tooltip("The perk every run starts with, at level I. Must be in the Perk Catalogue: a saved run finds " +
                 "its perks there, and one missing from it is lost when the run is continued.")]
        public PerkDef perk;

        // "START WITH PEEP TALK I" — the level only for a perk that has more than one.
        public override string GeneratedDescription()
        {
            if (perk == null) return string.Empty;

            string name = !string.IsNullOrWhiteSpace(perk.title) ? perk.title : perk.name;
            return "START WITH " + name.ToUpperInvariant() + (perk.MaxLevel > 1 ? " I" : "");
        }

        // A one-time grant: it lands in perksChosen, which the save carries, so AddStats stays empty — a
        // continued run gets the perk back by replaying perksChosen, not from here.
        public override void ApplyToRun(RunContext run)
        {
            if (run != null) run.TakePerk(perk);
        }
    }
}
