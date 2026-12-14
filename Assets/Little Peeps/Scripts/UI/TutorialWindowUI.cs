using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LittlePeeps
{
    // The first run's guide's message: a line of text and OK — and Skip on the very first message, to a player
    // who has seen it before. TutorialDirector says what and when; this owns the CONTENT and the clicks.
    //
    // Not a mode's screen: it goes up over normal play (TutorialWindowState) and over the screens that already
    // wait on the player (the offering's question, the meta screen), so it owns its own CanvasGroup and has no
    // row in UIVisibility — SettingsUI's rule for a window open over several modes. Its backdrop catches the
    // clicks meant for what is under it while it is up. The object stays ACTIVE (PerkSelectionUI's reason).
    //
    // The answers are one-shot, as OfferingWindow's: both callbacks are dropped before either runs.
    [RequireComponent(typeof(CanvasGroup))]
    public class TutorialWindowUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button okButton;

        [Tooltip("Shown only when the message offers Skip.")]
        [SerializeField] private Button skipButton;

        [Tooltip("Seconds (real time) the window takes to fade in and out. 0 = a cut.")]
        [Min(0f)] [SerializeField] private float fade = 0.15f;

        private CanvasGroupFader fader;
        private Action onOk;
        private Action onSkip;

        public bool IsOpen { get; private set; }

        private CanvasGroupFader Fader => fader ??= new CanvasGroupFader(GetComponent<CanvasGroup>());

        private void Awake()
        {
            if (!IsOpen) Fader.Set(false);
        }

        private void OnEnable()
        {
            if (okButton != null) okButton.onClick.AddListener(Ok);
            if (skipButton != null) skipButton.onClick.AddListener(SkipClicked);
        }

        private void OnDisable()
        {
            if (okButton != null) okButton.onClick.RemoveListener(Ok);
            if (skipButton != null) skipButton.onClick.RemoveListener(SkipClicked);
        }

        // Up with `text`. False when it cannot take an answer — inactive, or no OK button: the caller then goes
        // on without the message rather than freeze the game under nothing.
        public bool Show(string text, bool offerSkip, Action onOk, Action onSkip)
        {
            if (!gameObject.activeInHierarchy || okButton == null)
            {
                Debug.LogError($"[TutorialWindowUI] '{name}' cannot show a message — it is inactive or has no OK " +
                               "button. Keep the object active (its CanvasGroup hides it) and assign OK.", this);
                return false;
            }

            this.onOk = onOk;
            this.onSkip = onSkip;
            if (body != null) body.text = text;
            if (skipButton != null) skipButton.gameObject.SetActive(offerSkip && onSkip != null);

            IsOpen = true;
            Fader.Fade(true, fade);
            return true;
        }

        // Down without an answer. Safe when already down.
        public void Hide()
        {
            onOk = null;
            onSkip = null;
            if (!IsOpen) return;
            IsOpen = false;
            Fader.Fade(false, fade);
        }

        private void Ok() => Answer(onOk);
        private void SkipClicked() => Answer(onSkip);

        private void Answer(Action choice)
        {
            if (!IsOpen) return;
            onOk = null;
            onSkip = null;
            choice?.Invoke();
        }
    }
}
