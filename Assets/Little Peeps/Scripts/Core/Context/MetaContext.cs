using System;
using System.Collections.Generic;

namespace LittlePeeps
{
    // Persists across runs; written to disk by SaveSystem in ProfileFile's format.
    // Note: Dictionary<> is not supported by JsonUtility — ProfileFile writes it as a list of id / points.
    [Serializable]
    public class MetaContext
    {
        public int prestigePoints;

        // The prestige this profile has ALREADY been paid, one high-water mark per RECORD term of the
        // payout. Of those two a run earns only what it BEATS:
        //
        //     payout = max(0, ageTerm - agePointsAwarded) + max(0, harvestTerm - harvestPointsAwarded)
        //            + timeTerm
        //
        // So reaching age 3 on repeat, or farming the same harvest again, is worth exactly nothing. The
        // time term has no mark on purpose: every run is paid for the time it was played.
        //
        // Raised by PrestigeSystem.CashIn and by nothing else. Deliberately not "best age
        // reached" / "most ever harvested": a run abandoned without prestiging was never cashed in, so
        // it must not burn a record the player has not been paid for.
        //
        // Stored as POINTS rather than as ages and resources, so both terms subtract the same way and a
        // new term needs no new shape. The trade-off is that retuning PrestigeFormula does not
        // retroactively re-price what has already been paid out.
        public int agePointsAwarded;
        public int harvestPointsAwarded;

        // The first run's guide (TutorialDirector). Done: it was finished or skipped, so a fresh run is an
        // ordinary one — Reset Progress owes it again. Seen: its first message has been shown on this profile, so
        // from then on that message offers Skip — Reset Progress keeps it: a player who resets has seen the game.
        public bool tutorialDone;
        public bool tutorialSeen;

        // Keyed by GlobalUpgradeDef.id: the upgrades taken, each with the points it holds — its price when
        // it was taken. Absent means not taken.
        [NonSerialized] public Dictionary<string, int> globalUpgrades = new();

        // Bank a finished run: credit the payout and raise each record to what the run was worth GROSS.
        //
        // Max, never assignment. A run that fell short of a record must leave it standing — lowering it
        // would hand the difference back as payable, and the player could then earn the same stretch
        // again by repeating a run they had already been paid for. That is the whole mechanism, in one
        // operator, and getting it wrong is silent: everything still works, prestige just quietly
        // becomes farmable.
        //
        // Takes the gross terms rather than computing them, because the formula that produces them is
        // authored data (PrestigeFormula) and this class is plain profile state.
        public void BankPayout(int payout, int agePointsEarned, int harvestPointsEarned)
        {
            prestigePoints      += Math.Max(0, payout);
            agePointsAwarded     = Math.Max(agePointsAwarded, agePointsEarned);
            harvestPointsAwarded = Math.Max(harvestPointsAwarded, harvestPointsEarned);
        }

        // Settings → Reset Progress: back to a profile that has never played — no points, no records, nothing
        // taken, the first run's guide owed again. IN PLACE, not by replacing the object: PrestigeSystem holds
        // this one, and a fresh instance would leave it banking into and reading from the old. Having SEEN the
        // guide survives it (tutorialSeen).
        public void ResetProgress()
        {
            prestigePoints = 0;
            agePointsAwarded = 0;
            harvestPointsAwarded = 0;
            tutorialDone = false;

            globalUpgrades ??= new Dictionary<string, int>();
            globalUpgrades.Clear();
        }

        // Drop the taken upgrades that no longer exist — renamed or removed from the catalogue since the profile
        // was saved. The points they held come back as free: nothing the player paid for is lost, it just
        // waits to be spent again. Returns the ids dropped, for the log.
        public List<string> ForgetUnknown(Func<string, bool> isKnown)
        {
            var dropped = new List<string>();
            if (globalUpgrades == null || isKnown == null) return dropped;

            foreach (string id in globalUpgrades.Keys)
                if (!isKnown(id)) dropped.Add(id);
            foreach (string id in dropped) globalUpgrades.Remove(id);

            return dropped;
        }

        public bool IsTaken(string id) => id != null && globalUpgrades != null && globalUpgrades.ContainsKey(id);

        // The spending side of prestigePoints. prestigePoints is everything ever banked and is never spent
        // DOWN: a taken upgrade holds its price, and the points no upgrade holds are what the screen offers.
        // That is what makes re-spending free — returning an upgrade gives back exactly what it holds, with
        // nothing to refund and no second balance to keep in step.
        public int PointsInvested
        {
            get
            {
                int sum = 0;
                if (globalUpgrades != null)
                    foreach (int held in globalUpgrades.Values) sum += Math.Max(0, held);
                return sum;
            }
        }

        public int FreePoints => Math.Max(0, prestigePoints - PointsInvested);

        // A plain id and price rather than GlobalUpgradeDef, so the rules stay testable without a
        // ScriptableObject. PrestigeSystem passes the def's id and Cost.
        //
        // The one rule for both the purchase and the price's colour, so the screen can never promise a
        // purchase that is then refused.
        public bool CanTake(string id, int cost) =>
            !string.IsNullOrEmpty(id) && !IsTaken(id) && FreePoints >= cost;

        public bool TryTake(string id, int cost)
        {
            if (!CanTake(id, cost)) return false;

            globalUpgrades ??= new Dictionary<string, int>();
            globalUpgrades[id] = cost;
            return true;
        }

        public bool TryReturn(string id) => IsTaken(id) && globalUpgrades.Remove(id);
    }
}
