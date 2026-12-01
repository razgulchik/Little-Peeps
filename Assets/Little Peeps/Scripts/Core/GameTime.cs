using LitMotion;
using UnityEngine;

namespace LittlePeeps
{
    // The one writer of Time.timeScale. Every screen over the game stops it on its way in and starts it on its
    // way out; the main menu and the pause do it over a moment of real time instead of a cut — the island
    // slows to a standstill under the pause, and wakes up gently when the player presses Play, so the peeps
    // pick up speed rather than jump into it.
    //
    // A single owner because an eased change spans frames: had each state kept its own ramp, Esc pressed
    // while the game was still waking up would freeze it in PauseState.Enter, and the main menu's ramp would
    // write over that freeze on its next frame. Here every call first stops whatever ramp is running, so the
    // last state to ask wins, exactly as the direct writes always did.
    //
    // The ramp runs on real time (the scaled clock is the thing being ramped) and holds no scene object, so
    // it survives the state that started it.
    public static class GameTime
    {
        private static MotionHandle ramp;

        // At once — the screens that interrupt play to ask something (a zone, a perk, the offering).
        public static void Freeze() => SetNow(0f);
        public static void Run() => SetNow(1f);

        // Over `seconds` of real time. Slowing eases out (the game coasts to a stop), waking eases in (it
        // starts slow and gathers speed). Zero seconds is the same as the instant call.
        public static void FreezeOver(float seconds) => EaseTo(0f, seconds, Ease.OutQuad);
        public static void RunOver(float seconds) => EaseTo(1f, seconds, Ease.InQuad);

        private static void SetNow(float scale)
        {
            StopRamp();
            Time.timeScale = scale;
        }

        private static void EaseTo(float target, float seconds, Ease ease)
        {
            StopRamp();
            if (seconds <= 0f || Mathf.Approximately(Time.timeScale, target))
            {
                Time.timeScale = target;
                return;
            }

            ramp = LMotion.Create(Time.timeScale, target, seconds)
                          .WithEase(ease)
                          .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                          .Bind(SetScale);
        }

        private static void SetScale(float scale) => Time.timeScale = scale;

        private static void StopRamp()
        {
            if (ramp.IsActive()) ramp.Cancel();
        }
    }
}
