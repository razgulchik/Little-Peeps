using System;
using Unity.Services.Analytics;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;
using UnityEngine.UnityConsent;

namespace LittlePeeps
{
    // The statistics the game sends the team, through Unity Analytics (Unity Gaming Services). For now: how
    // long people play.
    //
    //   - Time in the game — every session, the menus and the pause included — is Unity's own: the SDK's
    //     automatic events (gameStarted, a gameRunning every minute, gameEnded) make it on the dashboard, so
    //     nothing here counts it.
    //   - Time in a run is ours: runEnded, sent as a run ends (RunEnded), with both of the run's clocks —
    //     RunContext.runSeconds (the whole run, its screens included) and playSeconds (normal play only).
    //     The difference is the time spent on the run's screens.
    //
    // On from the first launch, with no question asked; the player can turn it off in the settings
    // (GameSettings.SendStatistics), and turning it off also asks Unity to delete what this machine sent.
    //
    // The setting reaches the SDK as Unity's end-user consent (EndUserConsent, AnalyticsIntent): granted
    // collects, denied stops. That API is in this Unity (6000.0.76) and every later one, and it supersedes
    // the SDK's Start/StopDataCollection, which must not be mixed with it. The setting itself is ours and is
    // written into the consent at every launch: Unity does not promise to keep the consent between launches.
    //
    // The dashboard keeps only the events it knows: runEnded and its two parameters must be set up in the
    // Event Manager, or Unity drops the event without a word.
    //
    // The editor and development builds report to the "development" environment, release builds to the
    // project's default one (production), so the team's play-testing never mixes with the players' numbers.
    // That environment must exist on the dashboard, or what the editor sends goes nowhere.
    //
    // Never in the game's way: without a network or a linked project it says so once in the log and stays
    // off for the session.
    public static class Statistics
    {
        private const string DevelopmentEnvironment = "development";

        // The player turned statistics off and the SDK has not been asked to delete what was sent yet — the
        // services were not up at the time. Kept until it has: from then on the SDK keeps the request and
        // retries it by itself, across launches if it must.
        private const string DeletionOwedKey = "LittlePeeps.StatisticsDeletionOwed";

        // Set once Unity Services are up; until then the SDK cannot be asked anything.
        private static bool ready;

        // At boot (GameBootstrap.Awake). The consent first, so the SDK finds it as it starts; the services
        // start in the background.
        public static async void Initialize()
        {
            SetConsent(GameSettings.SendStatistics);

            try
            {
                var options = new InitializationOptions();
                if (Application.isEditor || Debug.isDebugBuild) options.SetEnvironmentName(DevelopmentEnvironment);
                await UnityServices.InitializeAsync(options);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Statistics] Unity Services did not start — no statistics this session. {e.Message}");
                return;
            }

            ready = true;
            RequestOwedDeletion();
        }

        // GameSettings.SendStatistics, when the player turns it on or off.
        public static void SettingChanged(bool on)
        {
            if (on) PlayerPrefs.DeleteKey(DeletionOwedKey);
            else PlayerPrefs.SetInt(DeletionOwedKey, 1);

            SetConsent(on);
            RequestOwedDeletion();
        }

        // The run's time, as it ends (OfferingEndState: the gods' wrath). The SDK ignores it while the consent
        // is denied.
        public static void RunEnded(RunContext run)
        {
            if (!ready || run == null) return;

            AnalyticsService.Instance.RecordEvent(new RunEndedEvent
            {
                RunSeconds = WholeSeconds(run.runSeconds),
                PlaySeconds = WholeSeconds(run.playSeconds),
            });
        }

        // Granted or denied for analytics; whatever else the consent says is left as it is.
        private static void SetConsent(bool granted)
        {
            ConsentState state = EndUserConsent.GetConsentState();
            state.AnalyticsIntent = granted ? ConsentStatus.Granted : ConsentStatus.Denied;
            EndUserConsent.SetConsentState(state);
        }

        // The SDK takes a deletion request only with the consent denied, so only while the setting is off.
        private static void RequestOwedDeletion()
        {
            if (!ready || GameSettings.SendStatistics || PlayerPrefs.GetInt(DeletionOwedKey, 0) == 0) return;

            AnalyticsService.Instance.RequestDataDeletion();
            PlayerPrefs.DeleteKey(DeletionOwedKey);
        }

        private static int WholeSeconds(double seconds) => (int)Math.Round(Math.Max(0.0, seconds));

        // As it is set up in the dashboard's Event Manager: the name and both parameters, integers.
        private class RunEndedEvent : Unity.Services.Analytics.Event
        {
            public RunEndedEvent() : base("runEnded") { }

            public int RunSeconds { set => SetParameter("runSeconds", value); }
            public int PlaySeconds { set => SetParameter("playSeconds", value); }
        }
    }
}
