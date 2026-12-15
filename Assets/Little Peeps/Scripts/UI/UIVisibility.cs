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
    //
    // And one more: a row can name the part of the HUD it is (HudPart), which the play rules may put away
    // for a while (IPlayRules.IsHudShown — the first run shows its HUD a part at a time). Same row, same owner:
    // visible while the mode, the build panel switch AND the rules all say so. A part the rules bring up is news,
    // so its row can POP in (grow past its size and settle) rather than fade.
    //
    // ONE OWNER per group. A group with a row here is set by this table and nobody else; a window that is
    // not a mode's business (SettingsUI, open over two modes) owns its own group and has no row. Two owners
    // would overwrite each other, and the last writer would win without a word.
    [DisallowMultipleComponent]
    public class UIVisibility : MonoBehaviour, IUIElement
    {
        [System.Serializable]
        public struct Entry
        {
            public CanvasGroup group;

            [Tooltip("The modes this group is visible in. A mask — tick every mode it survives.")]
            public UIMode visibleIn;

            [Tooltip("Also hidden while the player has the build panel hidden (the build button / its key).")]
            public bool followsBuildPanel;

            [Tooltip("The part of the HUD this group is. The play rules can put a part away for a while (the " +
                     "first run shows its HUD a part at a time). None = the mode alone decides.")]
            public HudPart part;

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

            [Tooltip("Seconds (real time) to pop in — grow from nothing, past its size and back, by Pop Curve — " +
                     "when the play rules bring the group's Part up. 0 = it fades in, as after a mode change.")]
            [Min(0f)] public float popIn;
        }

        [Tooltip("One row per CanvasGroup whose visibility depends on the mode. Anything not listed is " +
                 "left alone, so a group that is always on needs no row.")]
        [SerializeField] private List<Entry> groups = new();

        [Tooltip("Size of a group across its pop: 0 = it starts, 1 = done; a value of 1 is its own size. Past 1 and " +
                 "back reads as a spring. Ends at 1.")]
        [SerializeField] private AnimationCurve popCurve =
            new(new Keyframe(0f, 0f, 0f, 5.4f), new Keyframe(0.53f, 1.18f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));

        // The last mode announced and the build panel switch — the table is applied from both, whichever
        // changes. The panel starts shown, as BuildPanelToggle does.
        private UIMode mode = UIModeChangedEvent.BootMode;
        private bool buildPanelShown = true;

        // The play rules, from UIServices. The game's own answers (everything shown) until they arrive.
        private IPlayRules rules = PlayRules.Normal;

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

        // From UIRoot, once, in GameBootstrap.Awake — before or after this object's own Awake, Unity gives no
        // order: the rows are applied here only if Awake has already made their faders.
        public void Initialize(UIServices ui)
        {
            rules = ui.PlayRules ?? PlayRules.Normal;
            if (faders != null) Apply(fade: false);
        }

        private void OnEnable()
        {
            EventBus<UIModeChangedEvent>.Subscribe(OnModeChanged);
            EventBus<BuildPanelShownEvent>.Subscribe(OnBuildPanelShown);
            EventBus<PlayRulesChangedEvent>.Subscribe(OnRulesChanged);
        }

        private void OnDisable()
        {
            EventBus<UIModeChangedEvent>.Unsubscribe(OnModeChanged);
            EventBus<BuildPanelShownEvent>.Unsubscribe(OnBuildPanelShown);
            EventBus<PlayRulesChangedEvent>.Unsubscribe(OnRulesChanged);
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

        // A part of the HUD coming or going is news in the middle of play: it pops in if its row says so, else it
        // fades, like a mode change.
        private void OnRulesChanged(PlayRulesChangedEvent _) => Apply(fade: true, pop: true);

        // Every row, every time: the table is the state, so nothing can drift out of sync with a mode it
        // happened not to be told about. A row already where it should be is left alone (a fade in flight
        // keeps going).
        private void Apply(bool fade, bool pop = false)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                var row = groups[i];
                bool visible = (row.visibleIn & mode) != 0 && (!row.followsBuildPanel || buildPanelShown)
                               && (row.part == HudPart.None || rules.IsHudShown(row.part));

                if (!fade) faders[i].Set(visible);
                else if (visible && pop && row.popIn > 0f) faders[i].Pop(row.popIn, popCurve);
                else if (visible) faders[i].Fade(true, row.fadeIn, row.fadeInDelay, row.slide);
                else faders[i].Fade(false, row.fadeOut, 0f, row.slide);
            }
        }

    }
}
