using UnityEngine;
using UnityEngine.UI;

namespace LittlePeeps
{
    // The HUD's menu button (≡, top right): opens the pause — the same window Esc opens, with Resume,
    // Settings, Main Menu and Quit — for the player who plays with the mouse. It asks and decides nothing:
    // GameplayContainerState opens the pause only from normal play.
    //
    // It sits in the top-right corner on purpose: where the settings and quit icons stand on the main menu,
    // so the way out of the game is where the player last saw it.
    public class PauseButtonUI : MonoBehaviour
    {
        [SerializeField] private Button button;

        private void OnEnable()
        {
            if (button != null) button.onClick.AddListener(RequestPause);
        }

        private void OnDisable()
        {
            if (button != null) button.onClick.RemoveListener(RequestPause);
        }

        // Wiring tripwire, in Start so every Awake has had its chance first. Esc still opens the pause.
        private void Start()
        {
            if (button == null)
                Debug.LogWarning($"[PauseButtonUI] '{name}' has no Button — the HUD's menu button does nothing. " +
                                 "Esc still opens the pause.", this);
        }

        private static void RequestPause() => EventBus<PauseRequestedEvent>.Publish(default);
    }
}
