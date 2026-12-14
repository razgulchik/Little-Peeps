using TMPro;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's goal line, under the age panel: what the guide asks for now ("Tap your peep 1/3"), and a
    // smaller line under it. Read off the guide every frame (ITutorialGuide) — the counts move as the player
    // plays. Steps aside while the guide's window is up, and over the screens that are not the game (the menus,
    // the pause, the age banner).
    //
    // Up over the perk, zone, offering and meta screens too — the guide speaks there as well — so it owns its
    // CanvasGroup and has no row in UIVisibility (SettingsUI's rule), and sits on the Canvas above them, not in
    // the HUD. So it finds its place itself (PlaceUnder): its top-left corner under the panel above it — the
    // stage plaque (TutorialStepUI), which goes under the age panel the same way — while that is on screen, on
    // its top-left while it is not (the first steps keep the age panel put away, and the screens above hide the
    // HUD) — never a gap where a hidden panel would be.
    //
    // Never takes a click: its graphics are no raycast targets (its CanvasGroupFader turns blocksRaycasts on
    // with the line, as for any faded group).
    [RequireComponent(typeof(CanvasGroup))]
    public class TutorialGoalUI : MonoBehaviour, IUIElement
    {
        [SerializeField] private TMP_Text goalLabel;

        [Tooltip("Optional. The smaller line under the goal; switched off while there is nothing to say.")]
        [SerializeField] private TMP_Text hintLabel;

        [Tooltip("What the line goes under: the stage plaque. Its top-left corner goes under it while it is on " +
                 "screen, onto its top-left while it is not. Empty = the line stays where it is laid out. The " +
                 "line's pivot is its top-left.")]
        [SerializeField] private RectTransform below;

        [Tooltip("Canvas pixels between the bottom edge of what it goes under and the line.")]
        [Min(0)] [SerializeField] private int gap = 4;

        [Tooltip("Seconds (real time) the line takes to fade in and out. 0 = a cut.")]
        [Min(0f)] [SerializeField] private float fade = 0.2f;

        private ITutorialGuide guide;
        private CanvasGroupFader fader;
        private UIMode mode = UIModeChangedEvent.BootMode;
        private string shownGoal;
        private string shownHint;
        private readonly Vector3[] corners = new Vector3[4];

        private CanvasGroupFader Fader => fader ??= new CanvasGroupFader(GetComponent<CanvasGroup>());

        public void Initialize(UIServices ui) => guide = ui.Tutorial;

        private void Awake() => Fader.Set(false);

        private void OnEnable() => EventBus<UIModeChangedEvent>.Subscribe(OnUIMode);
        private void OnDisable() => EventBus<UIModeChangedEvent>.Unsubscribe(OnUIMode);
        private void OnUIMode(UIModeChangedEvent e) => mode = e.Mode;

        private void LateUpdate()
        {
            string goal = guide != null && !guide.WindowOpen && TutorialPointerUI.ShowsGuide(mode) ? guide.Goal : null;
            string hint = goal != null ? guide.Hint : null;

            // The text stays as it was while the line fades out.
            if (goal != null && goal != shownGoal)
            {
                shownGoal = goal;
                if (goalLabel != null) goalLabel.text = goal;
            }
            if (goal != null && hint != shownHint)
            {
                shownHint = hint;
                if (hintLabel != null)
                {
                    hintLabel.gameObject.SetActive(!string.IsNullOrEmpty(hint));
                    hintLabel.text = hint ?? string.Empty;
                }
            }

            Fader.Fade(goal != null, fade);
            if (below != null) PlaceUnder(transform, below, gap, corners);
        }

        // `self`'s pivot (its top-left) onto `below`'s bottom-left, `gap` lower — or onto its top-left while it is
        // not on screen. Whole pixels, like everything on this Canvas. `corners` is the caller's, four long.
        internal static void PlaceUnder(Transform self, RectTransform below, int gap, Vector3[] corners)
        {
            var parent = self.parent;
            if (parent == null) return;

            below.GetWorldCorners(corners);   // 0 bottom-left, 1 top-left
            Vector3 at = OnScreen(below)
                ? parent.InverseTransformPoint(corners[0]) - new Vector3(0f, gap, 0f)
                : parent.InverseTransformPoint(corners[1]);
            self.localPosition = new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), 0f);
        }

        // Active, and every CanvasGroup above it (up to one that ignores its parents) at all visible.
        private static bool OnScreen(Transform t)
        {
            if (!t.gameObject.activeInHierarchy) return false;
            for (; t != null; t = t.parent)
            {
                if (!t.TryGetComponent(out CanvasGroup group)) continue;
                if (group.alpha <= 0f) return false;
                if (group.ignoreParentGroups) return true;
            }
            return true;
        }
    }
}
