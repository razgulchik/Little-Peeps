using System;
using UnityEngine;
using UnityEngine.UI;

namespace LittlePeeps
{
    // The title screen's buttons. Clicks go back to MainMenuState through the callbacks it hands to Show —
    // this panel decides nothing, it only shows the buttons that apply:
    //
    //   - no run in progress: Play / Settings / Quit;
    //   - a run in progress:  Continue / Settings / Quit.
    //
    // No New Run: a run ends only through its offerings, and the next one starts from the meta screen — the
    // game is one stream of runs, not islands to reroll. Reset Progress, in the settings, is the way back to
    // a fresh start.
    //
    // Laid out around the island, which the menu sits over without covering: the title above it, the big
    // button (Play or Continue) below it, Settings and Quit as icons in the top-right corner. Play and
    // Continue sit in a Vertical Layout Group, so the one put away leaves no gap and Continue takes Play's
    // place.
    //
    // Visibility is NOT this panel's job — UIVisibility shows it on UIMode.MainMenu — but the object must
    // stay ACTIVE, for PerkSelectionUI's reason: a panel authored inactive would run its Awake inside the
    // very reveal that shows it.
    [RequireComponent(typeof(CanvasGroup))]
    public class MainMenuUI : MonoBehaviour
    {
        [Tooltip("The buttons and the corner icons — put away while the settings are up, which take their " +
                 "place. The title is not in it: it stays over the settings window.")]
        [SerializeField] private GameObject controls;

        [Tooltip("Shown while there is no run to continue.")]
        [SerializeField] private Button playButton;

        [Tooltip("Shown in Play's place while a run waits under the menu.")]
        [SerializeField] private Button continueButton;

        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        private Action onPlay;
        private Action onContinue;
        private Action onSettings;
        private Action onQuit;

        private void OnEnable()
        {
            if (playButton != null) playButton.onClick.AddListener(Play);
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            if (settingsButton != null) settingsButton.onClick.AddListener(Settings);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
        }

        private void OnDisable()
        {
            if (playButton != null) playButton.onClick.RemoveListener(Play);
            if (continueButton != null) continueButton.onClick.RemoveListener(Continue);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(Settings);
            if (quitButton != null) quitButton.onClick.RemoveListener(Quit);
        }

        // Wiring tripwire, in Start so every Awake has had its chance first. Loud: the menu is the only way
        // into the game, and a missing Play is a game nobody can start.
        private void Start()
        {
            if (controls == null || playButton == null || continueButton == null || settingsButton == null ||
                quitButton == null)
                Debug.LogError($"[MainMenuUI] '{name}' is missing its controls or one of its buttons — the main menu " +
                               "may offer no way into the game.", this);
        }

        // Called by MainMenuState after it has announced the mode, so the screen is already up: this owns
        // which buttons it shows and where their clicks go, not whether it is on screen.
        public void Show(bool runInProgress, Action onPlay, Action onContinue, Action onSettings, Action onQuit)
        {
            this.onPlay = onPlay;
            this.onContinue = onContinue;
            this.onSettings = onSettings;
            this.onQuit = onQuit;

            SetRunInProgress(runInProgress);
            SetPanelShown(true);
        }

        // Drops the callbacks, so a click that lands after this reaches nobody.
        public void Hide()
        {
            onPlay = null;
            onContinue = null;
            onSettings = null;
            onQuit = null;
        }

        public void SetRunInProgress(bool inProgress)
        {
            if (playButton != null) playButton.gameObject.SetActive(!inProgress);
            if (continueButton != null) continueButton.gameObject.SetActive(inProgress);
        }

        public void SetPanelShown(bool shown)
        {
            if (controls != null) controls.SetActive(shown);
        }

        private void Play() => onPlay?.Invoke();
        private void Continue() => onContinue?.Invoke();
        private void Settings() => onSettings?.Invoke();
        private void Quit() => onQuit?.Invoke();
    }
}
