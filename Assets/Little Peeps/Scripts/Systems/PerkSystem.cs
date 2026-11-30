using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // Rolls and applies perks: a weighted draw without replacement from the authored catalogue.
    //
    // The cadence is one perk per offering (a few minutes of play each), so this runs a couple of dozen
    // times per run at most — plain lists and one small seeded rng per roll are the right cost here.
    public class PerkSystem : MonoBehaviour
    {
        [SerializeField] private PerkCatalogueDef catalogue;

        [Tooltip("How many perks the player picks between. Fewer are offered when fewer are eligible. " +
                 "Capped by the perk window, which is laid out for three cards.")]
        [Range(1, PerkSelectionUI.MaxCards)] [SerializeField] private int choicesOffered = 3;

        private void Start()
        {
            if (catalogue == null)
            {
                Debug.LogError($"PerkSystem on '{name}' has no PerkCatalogueDef assigned — " +
                               "no perk will ever be offered.", this);
                return;
            }

            ValidateCatalogue();
        }

        // A perk of the catalogue by its id — how a saved run finds the perks it had taken. Null for an id
        // the catalogue no longer has.
        public PerkDef FindPerk(string id)
        {
            if (catalogue == null || catalogue.perks == null || string.IsNullOrEmpty(id)) return null;
            foreach (var perk in catalogue.perks)
                if (perk != null && perk.id == id) return perk;
            return null;
        }

        // Perk ids are what a save will store, so a duplicate or an empty one is a bug that only shows
        // up much later and looks like a lost perk. Both are cheap to catch here, once, at startup.
        private void ValidateCatalogue()
        {
            var seen = new HashSet<string>();

            for (int i = 0; i < catalogue.perks.Count; i++)
            {
                var perk = catalogue.perks[i];
                if (perk == null)
                {
                    Debug.LogError($"PerkCatalogueDef '{catalogue.name}' has an empty slot at index {i}.",
                                   catalogue);
                    continue;
                }

                if (string.IsNullOrEmpty(perk.id))
                    Debug.LogError($"Perk '{perk.name}' has no id — saves key perks by id.", perk);
                else if (!seen.Add(perk.id))
                    Debug.LogError($"Perk '{perk.name}' repeats the id '{perk.id}'; ids must be unique.",
                                   perk);

                // A warning, not an error: a missing title costs a blank card, not a corrupt save.
                if (string.IsNullOrEmpty(perk.title))
                    Debug.LogWarning($"Perk '{perk.name}' has no title — its card will read empty.", perk);

                // A requirement that can never be met is a perk that silently never appears, which is
                // exactly the failure nobody notices in play.
                if (perk.requires != null && !catalogue.perks.Contains(perk.requires))
                    Debug.LogWarning($"Perk '{perk.name}' requires '{perk.requires.name}', which is not in " +
                                     "the catalogue — it can never be taken, so this one is never offered.",
                                     perk);
                // A window that closes before it opens is the same silent "never offered".
                if (perk.maxAge > 0 && perk.maxAge < perk.minAge)
                    Debug.LogWarning($"Perk '{perk.name}' has Max Age {perk.maxAge} below its Min Age " +
                                     $"{perk.minAge} — it can never be offered.", perk);
                if (InRequiresLoop(perk))
                    Debug.LogError($"Perk '{perk.name}' is part of a Requires loop — no perk on it can " +
                                   "ever be offered.", perk);
            }
        }

        // Whether following `requires` from this perk ever leads back to it (itself included). The
        // walk is bounded by the catalogue size, so a loop further down the chain that does not pass
        // through this perk ends the walk instead of spinning — that perk is reported on its own turn.
        private bool InRequiresLoop(PerkDef perk)
        {
            var step = perk.requires;
            for (int n = 0; step != null && n <= catalogue.perks.Count; n++)
            {
                if (step == perk) return true;
                step = step.requires;
            }
            return false;
        }

        // The perks to offer this time: eligible, distinct, weighted by PerkDef.weight.
        //
        // Returns FEWER than choicesOffered when fewer are eligible, and an empty list when none are —
        // no duplicates and no filler. The caller is expected to skip the selection step entirely on an
        // empty list rather than show an empty screen.
        //
        // A fresh list each call, deliberately: this is a transient result the UI reads and turns into
        // cards, not a long-lived slot handed to subscribers. Reusing it would mutate the offer under
        // whoever is still holding it.
        //
        // `grade` picks the pool (PerkDef.grade). A special roll that finds no special perk eligible — none
        // authored, all taken, none unlocked at this age — rolls the common pool instead: the offering was
        // paid, and an ordinary perk beats a reward that never comes. Fewer special perks than cards is
        // not that case: they are offered as they are.
        //
        // The dice are the run's: derived from its seed and the number of this roll (RunContext.perkRolls,
        // counted here), never from a global random state. So the same run, at the same roll, with the same
        // perks taken, is offered the same cards — a game closed on the perk pick and continued comes back to
        // the cards it left, and quitting cannot reroll them. Without a run the roll is merely random.
        public List<PerkDef> RollPerks(int currentAge, RunContext context, PerkGrade grade = PerkGrade.Common)
        {
            var rng = context != null
                ? IslandRng.Derive(context.seed, PerkStream, (ulong)context.perkRolls++)
                : new IslandRng(Random.Range(1, int.MaxValue));

            var offer = Roll(currentAge, context, grade, rng);
            if (offer.Count == 0 && grade != PerkGrade.Common)
            {
                Debug.Log($"[Perks] No {grade} perk can be offered — rolling common ones instead.", this);
                offer = Roll(currentAge, context, PerkGrade.Common, rng);
            }
            return offer;
        }

        private static readonly ulong PerkStream = IslandRng.Hash("perks");

        private List<PerkDef> Roll(int currentAge, RunContext context, PerkGrade grade, IslandRng rng)
        {
            var offer = new List<PerkDef>();
            if (catalogue == null) return offer;

            var candidates = new List<PerkDef>();
            var weights = new List<float>();

            for (int i = 0; i < catalogue.perks.Count; i++)
            {
                var perk = catalogue.perks[i];
                if (!IsEligible(perk, grade, currentAge, context)) continue;
                candidates.Add(perk);
                weights.Add(perk.weight);
            }

            while (offer.Count < choicesOffered && candidates.Count > 0)
            {
                int i = PickIndex(weights, (float)rng.NextDouble());
                if (i < 0) break;   // everything left has non-positive weight

                offer.Add(candidates[i]);

                // Drawn without replacement: the same perk must not fill two of the three cards.
                candidates.RemoveAt(i);
                weights.RemoveAt(i);
            }

            return offer;
        }

        private static bool IsEligible(PerkDef perk, PerkGrade grade, int currentAge, RunContext context)
        {
            if (perk == null) return false;
            if (perk.grade != grade) return false;        // the pools never mix
            if (perk.weight <= 0f) return false;          // deliberate off-switch, not a roll of zero
            if (!perk.OfferedInAge(currentAge)) return false;

            // Offered again as its next level until the last one is taken.
            if (context != null && context.PerkLevel(perk) >= perk.MaxLevel) return false;

            // A perk another one opens waits for it. No run = nothing taken yet, so it waits then too.
            if (perk.requires != null && (context == null || !context.perksChosen.Contains(perk.requires)))
                return false;

            // A perk a meta perk opens is only ever offered in a run that has it.
            if (perk.requiresUpgrade != null && (context == null || !context.upgrades.Contains(perk.requiresUpgrade)))
                return false;

            return true;
        }

        // Apply the perk's next level and record it, so the roll moves on to the level after — or drops the
        // perk once its last level is taken. Announced only after both, so a listener reading perksChosen
        // already finds the level there. A perk already at its last level is left alone: nothing offers it.
        public void ApplyPerk(PerkDef perk, RunContext context)
        {
            if (perk == null || context == null) return;

            int level = context.TakePerk(perk);
            if (level == 0) return;

            EventBus<PerkAppliedEvent>.Publish(new PerkAppliedEvent { Perk = perk, Level = level });
        }

        // Index of the weighted pick for a roll in [0, 1], or -1 when nothing is rollable.
        //
        // Pure and static so the part with the off-by-one risk can be tested against exact rolls,
        // offline, without a catalogue or a single ScriptableObject. Non-positive weights are skipped
        // rather than clamped, so they can never be selected even by a roll that lands on their slot.
        public static int PickIndex(IReadOnlyList<float> weights, float roll01)
        {
            if (weights == null || weights.Count == 0) return -1;

            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
                if (weights[i] > 0f) total += weights[i];

            if (total <= 0f) return -1;

            float target = Mathf.Clamp01(roll01) * total;
            float running = 0f;
            int lastRollable = -1;

            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0f) continue;

                lastRollable = i;
                running += weights[i];
                if (target < running) return i;
            }

            // roll01 == 1 lands exactly on the total, and float drift can too; both belong to the last
            // rollable entry rather than to nobody.
            return lastRollable;
        }
    }
}
