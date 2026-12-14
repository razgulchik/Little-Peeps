namespace LittlePeeps
{
    // A message of the first run's guide over normal play (TutorialDirector): the game stands still under it,
    // the HUD stays where it was, and OK (or Skip, on the first one) lets play go on. Pushed over normal play
    // by GameplayContainerState when the guide has a message waiting, and popped back onto it — like the pause,
    // so normal play comes back with a fresh Enter and says so (UIMode.Playing).
    //
    // The clocks stop by construction: the offering, the play time and the age advance run only while normal
    // play is current. The game stops at once, or coasts to a stop when the guide asks for it (a tired peep
    // slowing down under its message), and wakes gently.
    public class TutorialWindowState : IState
    {
        private readonly StateMachine gameplayFsm;
        private readonly TutorialDirector director;

        // How long the game takes to get going again after OK (real seconds) — the pause's ease.
        private const float ResumeSeconds = 0.25f;

        // Set when the message cannot be shown. Acted on in Tick, for PerkSelectionState's reason: leaving from
        // inside Enter would run this object's Exit before its Enter had returned.
        private bool leaveImmediately;

        public TutorialWindowState(StateMachine gameplayFsm, TutorialDirector director)
        {
            this.gameplayFsm = gameplayFsm;
            this.director = director;
        }

        public void Enter()
        {
            leaveImmediately = false;

            float slowdown = director != null ? director.PendingFreezeSeconds : 0f;
            if (director == null || !director.OpenPendingWindow(Close))
            {
                leaveImmediately = true;
                return;
            }

            if (slowdown > 0f) GameTime.FreezeOver(slowdown);
            else GameTime.Freeze();
            EventBus<UIModeChangedEvent>.Publish(new UIModeChangedEvent { Mode = UIMode.Tutorial });
        }

        // Whichever way it is left, the message goes with it.
        public void Exit()
        {
            if (director != null) director.CloseWindow();
            GameTime.RunOver(ResumeSeconds);
        }

        // Also leaves when the message has gone without an answer (the guide let the run go under it): the game
        // must never stand frozen under nothing.
        public void Tick()
        {
            if (leaveImmediately || director == null || !director.WindowOpen) Close();
        }

        private void Close()
        {
            leaveImmediately = false;
            if (gameplayFsm.Current == this) gameplayFsm.Pop();
        }
    }
}
