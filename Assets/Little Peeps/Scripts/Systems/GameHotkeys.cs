using UnityEngine;
using UnityEngine.InputSystem;

namespace LittlePeeps
{
    // Discrete command hotkeys → published as EventBus events, keeping the input layer decoupled from
    // whatever handles each command (FSM, build panel). Continuous camera movement is NOT here —
    // it lives in CameraController. The keys are the Game map's (InputSystem_Actions), bound in the asset:
    // BuildPanel B, Sell X, Back Esc, Tab1–Tab9 the digits of the top row and the numpad — a tab's key IS
    // its position, so Tab1 is the first tab whatever it holds.
    //
    // Place on a dedicated "Input" / "Hotkeys" GameObject; GameBootstrap hands it the game's actions (UseInput).
    public class GameHotkeys : MonoBehaviour
    {
        private InputAction buildPanel;   // show / hide the build palette and the sell button
        private InputAction sell;         // toggle the sell tool (normal play only)
        private InputAction back;         // one step back: the pause in normal play, closing the topmost window on a menu
        private InputAction[] tabs;       // tabs[i] opens the build panel's tab at index i

        // From GameBootstrap.Awake, possibly before this object's own Awake — so it only takes what it reads.
        public void UseInput(InputSystem_Actions input)
        {
            var game = input.Game;
            buildPanel = game.BuildPanel;
            sell = game.Sell;
            back = game.Back;
            tabs = new[] { game.Tab1, game.Tab2, game.Tab3, game.Tab4, game.Tab5,
                           game.Tab6, game.Tab7, game.Tab8, game.Tab9 };
        }

        private void Update()
        {
            if (tabs == null) return;   // no actions handed over: a scene without GameBootstrap

            if (buildPanel.WasPressedThisFrame()) EventBus<BuildPanelToggleRequestedEvent>.Publish(default);
            if (sell.WasPressedThisFrame())       EventBus<SellModeRequestedEvent>.Publish(default);
            if (back.WasPressedThisFrame())       EventBus<BackRequestedEvent>.Publish(default);

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i].WasPressedThisFrame())
                    EventBus<BuildTabRequestedEvent>.Publish(new BuildTabRequestedEvent { Index = i });
            }
        }
    }
}
