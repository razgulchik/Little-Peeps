using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The perk pick, as its own gameplay mode: it waits on a human, so it is a state, not a step of some
    // animation — and a perk that changes the world needs the world to exist and be visible at the moment
    // it applies.
    //
    // Perks are the gods' reward for an offering, so the state is entered right after one is paid at the
    // end of a cycle (OfferingEndState).
    // Ages give no perk any more. Its other way in is the start of a run, when meta perks owe the run picks
    // (RunContext.perkPicksOwed → GameplayContainerState): the same roll at the run's age, over the fresh
    // island, as many times in a row as are owed.
    public class PerkSelectionState : IState
    {
        private readonly StateMachine gameplayFsm;
        private readonly PerkSystem perkSystem;
        private readonly PerkSelectionUI ui;
        private readonly PlayingState playingState;

        // RunManager, not RunContext: this state is built once in GameBootstrap and survives every
        // prestige, so a captured context would be the run that already ended. Read CurrentRun at the
        // point of use — see GameplayContainerState for the bug this rule came from.
        private readonly RunManager runManager;

        // A pick can be set rather than rolled (IPlayRules.FixedPerkOffer — the first run's first blessing).
        private readonly IPlayRules rules;

        // Set when the step cannot run to completion: nothing eligible to offer, no screen to offer it
        // on, or no run. Acted on in Tick rather than acted on immediately, because the state is already
        // on the FSM's stack by the time Enter is called — changing state from inside Enter would run
        // this object's own Exit before its Enter had returned.
        private bool leaveImmediately;

        // The pool this pick rolls from. Set by the caller through For() right before entering, taken on
        // Enter and reset there — so an entry that names no grade (the owed start-of-run picks) is common
        // by construction, and a special grade can never linger into the next pick.
        private PerkGrade nextGrade = PerkGrade.Common;

        // Set by ForOwedPick: this entry is one of the picks the run is owed at its start, taken off the debt
        // here, on Enter. Here and not by the caller: normal play is left first (PlayingState.Exit takes the
        // snapshot a saved run is written from), and that snapshot must still owe the pick — a game closed on
        // this screen comes back to it.
        private bool owedPick;

        public PerkSelectionState(StateMachine gameplayFsm, PerkSystem perkSystem, PerkSelectionUI ui,
                                  RunManager runManager, PlayingState playingState, IPlayRules rules = null)
        {
            this.rules = rules ?? PlayRules.Normal;
            this.gameplayFsm = gameplayFsm;
            this.perkSystem = perkSystem;
            this.ui = ui;
            this.runManager = runManager;
            this.playingState = playingState;
        }

        // The pick an offering earned, from the pool its cycle names: `fsm.ChangeState(pick.For(grade))`.
        public PerkSelectionState For(PerkGrade grade)
        {
            nextGrade = grade;
            return this;
        }

        // The first of the picks a run is owed at its start (RunContext.perkPicksOwed), from normal play:
        // `fsm.ChangeState(pick.ForOwedPick())`. Common, like every owed pick.
        public PerkSelectionState ForOwedPick()
        {
            owedPick = true;
            return this;
        }

        public void Enter()
        {
            leaveImmediately = false;
            var grade = nextGrade;
            nextGrade = PerkGrade.Common;
            bool owed = owedPick;
            owedPick = false;

            var run = runManager != null ? runManager.CurrentRun : null;
            if (run == null || perkSystem == null)
            {
                leaveImmediately = true;
                return;
            }

            // The one this entry shows comes off the debt; ShowNextOwedPick shows the rest in the same sitting.
            if (owed && run.perkPicksOwed > 0) run.perkPicksOwed--;

            var offer = SetOffer() ?? perkSystem.RollPerks(run.currentAge, run, grade);

            // An empty roll means nothing is eligible — every perk taken, or none unlocked at this age.
            // Skip the step rather than show a screen with no cards on it. Picks still owed go with it: the
            // roll would only come up empty again.
            if (offer == null || offer.Count == 0)
            {
                run.perkPicksOwed = 0;
                leaveImmediately = true;
                return;
            }

            // A missing screen must not softlock the run: without it there is no way to pick, and the
            // player would sit on a frozen island forever. Loud, because it is a wiring mistake, not a
            // situation — the same reason PerkSystem shouts about a missing catalogue.
            if (ui == null)
            {
                Debug.LogError("PerkSelectionState has no PerkSelectionUI — skipping the perk pick. " +
                               "Assign it on GameBootstrap.");
                run.perkPicksOwed = 0;
                leaveImmediately = true;
                return;
            }

            // Freeze while the player decides: units must not keep bouncing and resources must not keep
            // accruing during a choice that lasts as long as they want it to. UI clicks are unaffected —
            // the EventSystem runs in Update, which timeScale does not gate.
            GameTime.Freeze();

            // The screen is going up for real — an empty roll or a missing panel has already left above,
            // so the mode never names a screen that does not appear.
            EventBus<UIModeChangedEvent>.Publish(new UIModeChangedEvent { Mode = UIMode.PerkPick });

            EventBus<PerkSelectedEvent>.Subscribe(OnPerkSelected);
            ui.Show(offer, run);
        }

        // The cards the rules set for this pick, if they set any — a copy, without gaps. Null = roll.
        private List<PerkDef> SetOffer()
        {
            var set = rules.FixedPerkOffer;
            if (set == null) return null;

            var offer = new List<PerkDef>(set.Count);
            foreach (var perk in set)
                if (perk != null) offer.Add(perk);
            return offer.Count > 0 ? offer : null;
        }

        public void Exit()
        {
            EventBus<PerkSelectedEvent>.Unsubscribe(OnPerkSelected);
            if (ui != null) ui.Hide();

            // Unconditional, like AgeTransitionState: whichever way we leave, the game
            // must not stay frozen. Harmless when we never froze — the value is already 1.
            GameTime.Run();
        }

        public void Tick()
        {
            if (leaveImmediately) gameplayFsm.ChangeState(playingState);
        }

        // The player confirmed a card. Changing state from inside an event handler is the pattern
        // GameplayContainerState already uses for the age advance; it is safe here because the
        // Exit it triggers unsubscribes this very handler mid-dispatch, which EventBus pins as legal —
        // it iterates a snapshot, so the change only takes effect on the next Publish.
        private void OnPerkSelected(PerkSelectedEvent e)
        {
            var run = runManager != null ? runManager.CurrentRun : null;
            if (run == null || e.Perk == null)
            {
                leaveImmediately = true;
                return;
            }

            perkSystem.ApplyPerk(e.Perk, run);
            if (ShowNextOwedPick(run)) return;
            gameplayFsm.ChangeState(playingState);
        }

        // The start of a run can owe several picks (RunContext.perkPicksOwed): they follow one another on
        // the screen that is already up, without dropping back to play in between. Each is a fresh roll, so
        // the perk just taken is already out of the pool. Owed picks are start-of-run picks, so common
        // whatever the pick before them was. False when nothing is owed, or when the roll comes up empty —
        // then the rest is dropped, as Enter does.
        private bool ShowNextOwedPick(RunContext run)
        {
            if (run.perkPicksOwed <= 0) return false;
            run.perkPicksOwed--;

            var offer = perkSystem.RollPerks(run.currentAge, run, PerkGrade.Common);
            if (offer == null || offer.Count == 0)
            {
                run.perkPicksOwed = 0;
                return false;
            }

            ui.Show(offer, run);
            return true;
        }
    }
}
