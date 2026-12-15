using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The build panel's tab column: a button per visible BuildPaletteDef tab, one of them open. It owns
    // WHICH tab is open and announces every change (BuildTabChangedEvent) — the palette shows that tab's
    // cards, and nothing here knows the palette exists. Digit N (BuildTabRequestedEvent) opens the N-th
    // button, in normal play only; bringing a hidden panel back for it is the build toggle's business.
    //
    // A play rule can lock a tab (IPlayRules.IsBuildTabPickable): its button is dimmed and neither a click nor
    // its digit opens it. One locked while it is open gives way to the first that is not.
    //
    // The open tab is UI state, not run state: it survives other screens and prestiges.
    public class BuildTabBar : MonoBehaviour, IUIElement
    {
        [SerializeField] private BuildPaletteDef palette;
        [SerializeField] private BuildTabUI tabPrefab;

        [Tooltip("Parent of the spawned tab buttons, the one with the Layout Group. Empty = this object.")]
        [SerializeField] private Transform container;

        private readonly List<BuildTab> tabs = new();         // visible tabs in palette order = digit order
        private readonly List<BuildTabUI> buttons = new();    // same index; null while no tab prefab is wired
        private int current = -1;

        // Boots live, for the reason BuildPaletteUI gives.
        private bool live = true;

        private IPlayRules rules = PlayRules.Normal;

        public void Initialize(UIServices ui) => rules = ui.PlayRules ?? PlayRules.Normal;

        private void OnEnable()
        {
            EventBus<BuildTabRequestedEvent>.Subscribe(OnTabHotkey);
            EventBus<UIModeChangedEvent>.Subscribe(OnUIMode);
            EventBus<PlayRulesChangedEvent>.Subscribe(OnRulesChanged);
        }

        private void OnDisable()
        {
            EventBus<BuildTabRequestedEvent>.Unsubscribe(OnTabHotkey);
            EventBus<UIModeChangedEvent>.Unsubscribe(OnUIMode);
            EventBus<PlayRulesChangedEvent>.Unsubscribe(OnRulesChanged);
        }

        // In Start, not Awake: the first tab is announced here, and by now every listener has subscribed
        // (OnEnable runs with Awake, before any Start).
        private void Start()
        {
            if (palette == null)
            {
                Debug.LogWarning("[BuildTabBar] no Palette assigned — no tabs, and so no cards.", this);
                return;
            }

            Transform parent = container != null ? container : transform;
            foreach (var tab in palette.tabs)
            {
                if (tab == null || (!palette.showEmptyTabs && !HasStructures(tab))) continue;

                BuildTabUI button = null;
                if (tabPrefab != null)
                {
                    button = Instantiate(tabPrefab, parent);
                    button.Init(tab, tabs.Count, Open);
                }

                tabs.Add(tab);
                buttons.Add(button);
            }

            ApplyRules();
        }

        private void OnRulesChanged(PlayRulesChangedEvent _) => ApplyRules();

        // Lock what the rules lock, then make sure an unlocked tab is the open one — the first, unless the player
        // has one open already. With every tab locked the open one stays.
        private void ApplyRules()
        {
            for (int i = 0; i < tabs.Count; i++)
                if (buttons[i] != null) buttons[i].SetLocked(!IsPickable(i));

            if (current >= 0 && IsPickable(current)) return;
            for (int i = 0; i < tabs.Count; i++)
                if (IsPickable(i))
                {
                    Open(i);
                    return;
                }
        }

        private bool IsPickable(int index) => rules.IsBuildTabPickable(tabs[index]);

        // The button of the tab that holds `def`, and whether that tab is the open one. Null when no tab holds
        // it. For a pointer that leads the player to a card (TutorialPointerUI).
        public RectTransform TabFor(StructureDef def, out bool open)
        {
            open = false;
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i] == null || !tabs[i].structures.Contains(def)) continue;
                open = i == current;
                return buttons[i] != null ? (RectTransform)buttons[i].transform : null;
            }
            return null;
        }

        private static bool HasStructures(BuildTab tab)
        {
            foreach (var def in tab.structures)
                if (def != null) return true;
            return false;
        }

        private void Open(int index)
        {
            if (index < 0 || index >= tabs.Count || index == current || !IsPickable(index)) return;

            if (current >= 0 && buttons[current] != null) buttons[current].SetSelected(false);
            current = index;
            if (buttons[current] != null) buttons[current].SetSelected(true);

            EventBus<BuildTabChangedEvent>.Publish(new BuildTabChangedEvent { Tab = tabs[current] });
        }

        // Over another screen the digits do nothing: the tab stays as the player left it.
        private void OnTabHotkey(BuildTabRequestedEvent e)
        {
            if (live) Open(e.Index);
        }

        // Leaving normal play with the pointer resting on a tab: the hidden column may never be told the
        // pointer left, so each tab drops its hover and snaps to where it belongs.
        private void OnUIMode(UIModeChangedEvent e)
        {
            bool nowLive = e.Mode == UIMode.Playing;
            if (nowLive == live) return;
            live = nowLive;

            if (!live)
                foreach (var button in buttons)
                    if (button != null) button.ResetHover();
        }
    }
}
