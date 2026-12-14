using TMPro;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's stage plaque, over its goal line: where the guide is, as "1.2" (ITutorialGuide.StepLabel) —
    // for whoever tests the run, debugs it or writes a bug report from a screenshot. Shown to every player, the
    // whole guided run, under the guide's own window too; gone when nobody is guided.
    //
    // Sits under the age panel and the goal line under it, finding its place the goal line's way
    // (TutorialGoalUI.PlaceUnder); the goal line goes under this plaque. Same Canvas, same reasons: its own
    // CanvasGroup, no row in UIVisibility, never takes a click.
    [RequireComponent(typeof(CanvasGroup))]
    public class TutorialStepUI : MonoBehaviour, IUIElement
    {
        [SerializeField] private TMP_Text label;

        [Tooltip("The plaque's text; {0} = the stage, as 1.2.")]
        [SerializeField] private string format = "Tutorial {0}";

        [Tooltip("The age panel. The plaque's top-left corner goes under it while it is on screen, onto its " +
                 "top-left while it is not. Empty = the plaque stays where it is laid out. Its pivot is its top-left.")]
        [SerializeField] private RectTransform below;

        [Tooltip("Canvas pixels between the age panel's bottom edge and the plaque.")]
        [Min(0)] [SerializeField] private int gap = 4;

        [Tooltip("Seconds (real time) the plaque takes to fade in and out. 0 = a cut.")]
        [Min(0f)] [SerializeField] private float fade = 0.2f;

        private ITutorialGuide guide;
        private CanvasGroupFader fader;
        private UIMode mode = UIModeChangedEvent.BootMode;
        private string shownStage;
        private readonly Vector3[] corners = new Vector3[4];

        private CanvasGroupFader Fader => fader ??= new CanvasGroupFader(GetComponent<CanvasGroup>());

        public void Initialize(UIServices ui) => guide = ui.Tutorial;

        private void Awake() => Fader.Set(false);

        private void OnEnable() => EventBus<UIModeChangedEvent>.Subscribe(OnUIMode);
        private void OnDisable() => EventBus<UIModeChangedEvent>.Unsubscribe(OnUIMode);
        private void OnUIMode(UIModeChangedEvent e) => mode = e.Mode;

        private void LateUpdate()
        {
            bool seen = TutorialPointerUI.ShowsGuide(mode) || mode == UIMode.Tutorial;
            string stage = guide != null && seen ? guide.StepLabel : null;

            // The text stays as it was while the plaque fades out.
            if (stage != null && stage != shownStage)
            {
                shownStage = stage;
                if (label != null) label.text = string.Format(format, stage);
            }

            Fader.Fade(stage != null, fade);
            if (below != null) TutorialGoalUI.PlaceUnder(transform, below, gap, corners);
        }
    }
}
