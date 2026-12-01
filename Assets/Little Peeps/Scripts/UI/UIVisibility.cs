using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The one table of what is on screen in each UI mode. Every gameplay state announces its own mode
    // (UIModeChangedEvent) and this maps that onto CanvasGroups — so "the age panel is hidden during a
    // perk pick" is an inspector row, not a line of code in the build panel.
    //
    // It replaced four private SetVisible(bool) methods that each wrote out the same alpha /
    // interactable / blocksRaycasts triple, and one panel reaching across the hierarchy to switch off
    // another's root (ZoneSelectionUI held a `hud` field for exactly that). A panel that needs another
    // panel hidden now says so by mode, in a place where the whole screen can be read at once.
    //
    // Groups NEST: a row for the HUD root and a row for the age panel inside it both work, because
    // CanvasGroup alpha multiplies down the chain and a non-interactable parent disables its children.
    // So a group only needs a row when it differs from its parent.
    //
    // A row can fade instead of cutting (its own timings, in real time — the menus fade over a frozen game).
    // A change of MODE fades; the boot and the build panel switch below stay cuts. That is how Play on the
    // main menu becomes one gentle hand-over rather than a swap: the menu and the dim fade out while the HUD
    // fades in a beat later (and GameTime wakes the island under them).
    //
    // One switch besides the mode: the player can hide the build panel (BuildPanelShownEvent). A row marked
    // to follow it is visible only while its mode says so AND the panel is shown — still this table's row,
    // so the group keeps one owner instead of a button writing over what the mode just set.
    [DisallowMultipleComponent]
    public class UIVisibility : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            public CanvasGroup group;

            [Tooltip("The modes this group is visible in. A mask — tick every mode it survives.")]
            public UIMode visibleIn;

            [Tooltip("Also hidden while the player has the build panel hidden (the build button / its key).")]
            public bool followsBuildPanel;

            [Tooltip("Seconds (real time) to fade in when a mode change shows it. 0 = at once.")]
            public float fadeIn;

            [Tooltip("Seconds (real time) to wait before fading in — so it arrives after what it replaces has " +
                     "started to leave.")]
            public float fadeInDelay;

            [Tooltip("Seconds (real time) to fade out when a mode change hides it. 0 = at once.")]
            public float fadeOut;

            [Tooltip("Canvas pixels it drifts toward as it fades out, and arrives from as it fades in. Leave at " +
                     "zero for a group a layout places.")]
            public Vector2 slide;
        }

        [Tooltip("One row per CanvasGroup whose visibility depends on the mode. Anything not listed is " +
                 "left alone, so a group that is always on needs no row.")]
        [SerializeField] private List<Entry> groups = new();

        // The last mode announced and the build panel switch — the table is applied from both, whichever
        // changes. The panel starts shown, as BuildPanelToggle does.
        private UIMode mode = UIModeChangedEvent.BootMode;
        private bool buildPanelShown = true;

        // One per row, in the same order, made in Awake from the groups as authored.
        private CanvasGroupFader[] faders;

        // The mode the game boots into (the main menu), applied before any event can arrive. GameBootstrap.Awake
        // builds the FSM — and so publishes the first mode — and Unity gives no order between that Awake and
        // this one. Establishing the boot mode here makes the order irrelevant instead of depending on
        // it: either the event arrives and is applied, or it was missed and this already said the same
        // thing. Same rule the build panel's widgets follow: they boot live.
        private void Awake()
        {
            faders = new CanvasGroupFader[groups.Count];
            for (int i = 0; i < groups.Count; i++) faders[i] = new CanvasGroupFader(groups[i].group);
            Apply(fade: false);
        }

        private void OnEnable()
        {
            EventBus<UIModeChangedEvent>.Subscribe(OnModeChanged);
            EventBus<BuildPanelShownEvent>.Subscribe(OnBuildPanelShown);
        }

        private void OnDisable()
        {
            EventBus<UIModeChangedEvent>.Unsubscribe(OnModeChanged);
            EventBus<BuildPanelShownEvent>.Unsubscribe(OnBuildPanelShown);
        }

        // A row with no group is a half-finished line in the table, and the panel it was meant to name
        // would sit on screen for the whole run. Checked in Start so the warning lands once, after every
        // Awake has had its chance to wire things.
        private void Start()
        {
            for (int i = 0; i < groups.Count; i++)
                if (groups[i].group == null)
                    Debug.LogWarning($"[UIVisibility] row {i} has no CanvasGroup — whatever it was meant " +
                                     "to show or hide is not under this table's control.", this);
        }

        private void OnModeChanged(UIModeChangedEvent e)
        {
            mode = e.Mode;
            Apply(fade: true);
        }

        private void OnBuildPanelShown(BuildPanelShownEvent e)
        {
            buildPanelShown = e.Shown;
            Apply(fade: false);
        }

        // Every row, every time: the table is the state, so nothing can drift out of sync with a mode it
        // happened not to be told about. A row already where it should be is left alone (a fade in flight
        // keeps going).
        private void Apply(bool fade)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                var row = groups[i];
                bool visible = (row.visibleIn & mode) != 0 && (!row.followsBuildPanel || buildPanelShown);

                if (!fade) faders[i].Set(visible);
                else if (visible) faders[i].Fade(true, row.fadeIn, row.fadeInDelay, row.slide);
                else faders[i].Fade(false, row.fadeOut, 0f, row.slide);
            }
        }

        // The show/hide triple, in one place. blocksRaycasts matters as much as alpha — an invisible panel
        // that still swallows clicks leaves a dead rectangle over the island.
        //
        // Public for the few groups that are NOT a mode's business and so have no row in the table: a
        // question waiting for an answer (ConfirmDialog) can come up over any mode. Each of those sets only
        // its OWN group. A group that
        // has a row here is set by this table and nobody else — two owners would overwrite each other,
        // and the last writer would win without a word.
        public static void Set(CanvasGroup group, bool visible)
        {
            if (group == null) return;

            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
