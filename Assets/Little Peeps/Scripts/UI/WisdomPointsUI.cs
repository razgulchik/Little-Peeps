using TMPro;
using UnityEngine;

namespace LittlePeeps
{
    // The HUD's count of wisdom points, beside the age panel: the ones not spent yet plus what this run has earned
    // so far — the number the Ancestral Wisdom screen would open with if the run ended now
    // (PrestigeSystem.PointsWith).
    //
    // Asked every frame rather than on events: the run is paid for its ages and for the time it has been played,
    // and time passes without one. The text is rebuilt only when the number changes.
    //
    // When it is on screen is UIVisibility's row for its CanvasGroup: with the age panel it stands beside.
    public class WisdomPointsUI : MonoBehaviour, IUIElement
    {
        [Tooltip("The number beside the star.")]
        [SerializeField] private TMP_Text pointsText;

        private PrestigeSystem prestige;
        private RunManager runs;
        private int shown = -1;

        public void Initialize(UIServices ui)
        {
            prestige = ui.PrestigeSystem;
            runs = ui.RunManager;
        }

        private void Update()
        {
            if (prestige == null || runs == null || pointsText == null) return;

            int points = prestige.PointsWith(runs.CurrentRun);
            if (points == shown) return;

            shown = points;
            pointsText.text = points.ToString();
        }
    }
}
