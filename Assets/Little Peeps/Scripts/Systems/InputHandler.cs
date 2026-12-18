using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace LittlePeeps
{
    // Raw input router. Reads the pointer of the Game map (InputSystem_Actions), converts screen coords to world
    // and fires events. Place on a dedicated "Input" GameObject in the scene hierarchy; GameBootstrap hands it
    // the game's actions (UseInput).
    //
    // The pointer is whatever points: the mouse, a pen, a finger — the map's Point and Press bind all three, so a
    // tap is a left click and everything below holds for it as it does for the mouse. The right button is the
    // mouse's alone (SecondaryPress).
    //
    // The game and the UI share one pointer, and a press over UI belongs to the UI: OnWorldClick fires only
    // when the press does NOT land on a UI element that takes raycasts, so a click on a button or a window
    // never also boosts the people under it or places a building through it. The other two are left
    // unfiltered on purpose: OnAnyClick is a tap anywhere on the screen (the age transition's skip, whose
    // banner IS UI), and OnRightClick is cancel, which means the same wherever the cursor is.
    // OnWorldRelease closes an OnWorldClick: it fires when the press that went down on the world comes up,
    // wherever the pointer is by then — like the right-drag, a hold that started on the world may cross
    // the panel without letting go. A press over UI gets no release. The two always come in pairs, never two
    // presses in a row: whoever took the press is told it is over before the next one.
    // What the left button MEANS is not decided here: PlacementController gives it to the tool in hand.
    //
    // The right button does two things, told apart by how far the cursor travels while it is down — the
    // EventSystem's Drag Threshold, the same line the UI draws between a click and a drag:
    //   - released within it   → OnRightClick (cancel). On the RELEASE, not the press: at the press it is
    //                            not known yet whether this is a click or the start of a drag.
    //   - carried past it      → a drag, never a cancel. If it was pressed on the world it pans:
    //                            OnPan reports each frame's screen-pixel move while IsPanning, counted
    //                            from the press, so the world point grabbed stays under the cursor. Pressed
    //                            over UI, it does nothing — like a left press, a drag starts on the world.
    // CameraController takes the pan from here, so there is one rule for the right button, not two.
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private Camera mainCamera;

        public event Action<Vector2> OnWorldClick;
        public event Action<Vector2> OnWorldRelease;
        public event Action OnAnyClick;
        public event Action<Vector2> OnRightClick;
        public event Action<Vector2> OnPan;   // screen-pixel move of a right-drag that started on the world

        // True from the frame a right-drag on the world passes the threshold until the button comes up.
        public bool IsPanning { get; private set; }

        // Game map: Point is where the pointer is on the screen; Press is the left button, a pen's tip, a finger;
        // SecondaryPress is the right button. Null until UseInput: a scene without GameBootstrap reads nothing.
        private InputAction point;
        private InputAction press;
        private InputAction secondaryPress;

        private bool worldPressHeld;   // the left press went down on the world and is not up yet

        private bool rightHeld;          // the right button went down and is not up yet
        private bool rightDragged;       // ...and has been carried past the threshold: a drag, not a click
        private bool rightPressOnWorld;  // ...and went down off the UI, so a drag may pan
        private Vector2 rightPressScreen;
        private Vector2 rightPressWorld;  // where it went down, in the world: WorldPointerPosition while held
        private Vector2 lastPanScreen;

        private static readonly List<RaycastResult> uiHits = new();

        // From GameBootstrap.Awake, possibly before this object's own Awake — so it only takes what it reads.
        public void UseInput(InputSystem_Actions input)
        {
            point = input.Game.Point;
            press = input.Game.Press;
            secondaryPress = input.Game.SecondaryPress;
        }

        // Where the pointer points in the world — the one answer for everything that follows it (the tool's
        // ghost and fence stroke, the grid spot, the tap ring). HasPointer is false when no pointing device is
        // present (don't trust WorldPointerPosition then).
        // While a right press that went down on the world is held, the point stays where it went down: that
        // press is a cancel or a grab of the map, and while the map slides under the cursor (the camera
        // catches up with its damping) nothing that follows the cursor should slide across the island.
        // Worked out on every read, so it does not matter whose Update runs first.
        public Vector2 WorldPointerPosition => HoldsWorldGrab ? rightPressWorld : ToWorld(ScreenPointerPosition);
        public bool HasPointer => point != null && point.controls.Count > 0;

        // Where the pointer is on the screen, in pixels: for telling a click from a drag, which is how far the HAND
        // has moved and must not depend on the camera. A finger that has come up leaves it where it was. Zero with
        // no pointing device.
        public Vector2 ScreenPointerPosition => HasPointer ? point.ReadValue<Vector2>() : Vector2.zero;

        // The right button went down on the world and is still down.
        private bool HoldsWorldGrab => rightHeld && rightPressOnWorld;

        // True while the pointer is over a UI element that takes raycasts — a button, a window's backdrop,
        // the age banner while it is up. The EventSystem's own answer from its last raycast, so call it
        // from Update, not from inside an Input System callback. For a pointer that is already somewhere — a
        // stroke being drawn, a hold being carried. Whether a press lands on the UI is PressLandsOnUI's.
        public static bool IsPointerOverUI() =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void Update()
        {
            if (press == null) return;

            if (press.WasPressedThisFrame())
            {
                ReleaseWorldPress();   // up and down again inside one frame: the press before this one is over
                OnAnyClick?.Invoke();
                if (!PressLandsOnUI())
                {
                    worldPressHeld = true;
                    OnWorldClick?.Invoke(WorldPointerPosition);
                }
            }
            if (!press.IsPressed()) ReleaseWorldPress();
            HandleRightButton();
        }

        private void ReleaseWorldPress()
        {
            if (!worldPressHeld) return;
            worldPressHeld = false;
            OnWorldRelease?.Invoke(WorldPointerPosition);
        }

        // Click or drag — see the class comment. A press and release inside one frame is a click.
        private void HandleRightButton()
        {
            Vector2 screen = ScreenPointerPosition;

            if (secondaryPress.WasPressedThisFrame())
            {
                rightHeld = true;
                rightDragged = false;
                rightPressOnWorld = !PressLandsOnUI();
                rightPressScreen = screen;
                rightPressWorld = ToWorld(screen);
            }
            if (!rightHeld) return;

            if (!rightDragged && (screen - rightPressScreen).sqrMagnitude >= DragThresholdSqr())
            {
                rightDragged = true;
                if (rightPressOnWorld)
                {
                    IsPanning = true;
                    lastPanScreen = rightPressScreen;   // the first step carries the threshold travel too
                }
            }

            if (IsPanning)
            {
                Vector2 delta = screen - lastPanScreen;
                lastPanScreen = screen;
                if (delta != Vector2.zero) OnPan?.Invoke(delta);
            }

            if (!secondaryPress.IsPressed())
            {
                rightHeld = false;
                IsPanning = false;
                if (!rightDragged) OnRightClick?.Invoke(WorldPointerPosition);
            }
        }

        // Whether a press that went down this frame landed on the UI: the UI is asked afresh, at the press point.
        // Its own last answer (IsPointerOverUI) will not do here: a finger has no hover, so until the EventSystem
        // has run this frame that answer is about no finger, or the one before — and whose Update runs first is
        // not ours to choose. The same raycasters the EventSystem asks, so the same answer it gives a moment later.
        private bool PressLandsOnUI()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            var probe = new PointerEventData(eventSystem) { position = ScreenPointerPosition };
            eventSystem.RaycastAll(probe, uiHits);
            bool hit = uiHits.Count > 0;
            uiHits.Clear();
            return hit;
        }

        // The UI's own click-vs-drag line, so a right-drag on the world and a drag of the build strip
        // start at the same travel. Without an EventSystem any travel at all is a drag.
        private static float DragThresholdSqr()
        {
            float px = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 0f;
            return px * px;
        }

        // No pointer → zero; readers check HasPointer first.
        private Vector2 ToWorld(Vector2 screen)
        {
            if (!HasPointer) return Vector2.zero;
            return mainCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
        }
    }
}
