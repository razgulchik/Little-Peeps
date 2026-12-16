using UnityEngine;

namespace LittlePeeps
{
    // The first run's pointer: an arrow over whatever the guide wants clicked or tapped (ITutorialGuide.Pointer),
    // bobbing so the eye finds it. The guide names the THING — a structure to build, the Pay button, a perk —
    // and this finds it on screen, every frame, since the thing moves (a peep flies, a card is laid out, a
    // panel slides in). For a structure it finds the way there too: the build toggle while the panel is tucked
    // away, the tab while another one is open, the card, and with the structure in hand, the cell.
    //
    // The arrow points down from above the target; a target too near the top of the screen gets it from below,
    // pointing up. Whole pixels, like everything on this Canvas.
    //
    // Up over every screen the guide speaks on, so it owns its CanvasGroup and has no row in UIVisibility; it
    // never takes a click. Hidden while the guide's window is up and over the menus, the pause and the banner.
    [RequireComponent(typeof(CanvasGroup))]
    public class TutorialPointerUI : MonoBehaviour, IUIElement
    {
        [Tooltip("The arrow image, drawn pointing DOWN, its pivot at the tip. A child of this object.")]
        [SerializeField] private RectTransform arrow;

        [Tooltip("Canvas pixels between the arrow's tip and the target's edge.")]
        [Min(0)] [SerializeField] private int gap = 2;

        [Tooltip("Canvas pixels the arrow bobs toward the target and back.")]
        [Min(0)] [SerializeField] private int bob = 3;

        [Tooltip("Seconds (real time) one bob takes.")]
        [Min(0.05f)] [SerializeField] private float bobPeriod = 0.8f;

        [Header("What it can point at")]
        [SerializeField] private BuildPaletteUI palette;
        [SerializeField] private BuildTabBar tabBar;
        [SerializeField] private BuildPanelToggle buildToggle;
        [SerializeField] private RectTransform timePanel;
        [SerializeField] private AgeAdvancePanel agePanel;
        [SerializeField] private OfferingWindow offeringWindow;
        [SerializeField] private PerkSelectionUI perkScreen;
        [SerializeField] private ZoneSelectionUI zoneScreen;
        [SerializeField] private MetaUpgradesUI metaScreen;

        private ITutorialGuide guide;
        private PlacementController placement;   // what is in hand: the card, or already the cell
        private CameraController cameraController;   // the island's camera, for a point on the island
        private CanvasGroup group;
        private UIMode mode = UIModeChangedEvent.BootMode;
        private readonly Vector3[] corners = new Vector3[4];

        // Whether the guide speaks over this screen at all — the goal line asks the same (TutorialGoalUI).
        public static bool ShowsGuide(UIMode mode) =>
            mode is UIMode.Playing or UIMode.PerkPick or UIMode.ZonePick or UIMode.OfferingEnd or UIMode.MetaUpgrades;

        public void Initialize(UIServices ui)
        {
            guide = ui.Tutorial;
            placement = ui.PlacementController;
            cameraController = ui.CameraController;
        }

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            group.alpha = 0f;
        }

        private void Start()
        {
            if (arrow == null)
                Debug.LogWarning($"[TutorialPointerUI] '{name}' has no arrow — the first run points at nothing.", this);
        }

        private void OnEnable() => EventBus<UIModeChangedEvent>.Subscribe(OnUIMode);
        private void OnDisable() => EventBus<UIModeChangedEvent>.Unsubscribe(OnUIMode);
        private void OnUIMode(UIModeChangedEvent e) => mode = e.Mode;

        private void LateUpdate()
        {
            Rect target = default;
            bool show = arrow != null && guide != null && !guide.WindowOpen && ShowsGuide(mode)
                        && TryFind(guide.Pointer, out target);
            group.alpha = show ? 1f : 0f;
            if (show) Place(target);
        }

        // Where the target is, as a rect in this object's space. False when it is not on screen.
        private bool TryFind(TutorialPointer p, out Rect target)
        {
            target = default;
            switch (p.Kind)
            {
                case PointerKind.Build: return TryFindBuild(p, out target);
                case PointerKind.World: return TryWorld(p.World, out target);
                case PointerKind.TimeBar: return TryRect(timePanel, out target);
                case PointerKind.PayButton: return offeringWindow != null && TryRect(offeringWindow.PayRect, out target);
                case PointerKind.WrathButton: return offeringWindow != null && TryRect(offeringWindow.WrathRect, out target);
                case PointerKind.PerkCard: return perkScreen != null && TryRect(perkScreen.CardRect(p.Perk), out target);
                case PointerKind.AgeAdvance: return agePanel != null && TryRect(agePanel.AdvanceRect, out target);
                case PointerKind.ZoneCard: return zoneScreen != null && TryRect(zoneScreen.CardRect(p.Biome), out target);
                case PointerKind.Upgrade: return metaScreen != null && TryRect(metaScreen.SlotRect(p.Upgrade), out target);
                case PointerKind.NextIsland: return metaScreen != null && TryRect(metaScreen.PlayRect, out target);
                default: return false;
            }
        }

        // The way to a structure: in hand → its cell; panel tucked away → the toggle; card on screen → the card;
        // else its tab.
        private bool TryFindBuild(TutorialPointer p, out Rect target)
        {
            target = default;
            if (p.Structure == null) return false;

            if (placement != null && placement.HeldStructure == p.Structure)
                return p.HasCell && TryWorld(p.World, out target);

            if (buildToggle != null && !buildToggle.Shown)
                return TryRect((RectTransform)buildToggle.transform, out target);

            var card = palette != null ? palette.CardRect(p.Structure) : null;
            if (card != null) return TryRect(card, out target);

            var tab = tabBar != null ? tabBar.TabFor(p.Structure, out _) : null;
            return TryRect(tab, out target);
        }

        private bool TryRect(RectTransform rect, out Rect target)
        {
            target = default;
            if (rect == null || !rect.gameObject.activeInHierarchy) return false;

            var parent = (RectTransform)transform;
            rect.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            target = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        // A rect on the island, through the island's camera onto this (screen-space overlay) Canvas — so it is as
        // big here as the thing is drawn at the current zoom.
        private bool TryWorld(Rect world, out Rect target)
        {
            target = default;
            var cam = cameraController != null ? cameraController.ViewCamera : null;
            if (cam == null) return false;
            if (!TryWorldPoint(cam, world.min, out Vector2 min) || !TryWorldPoint(cam, world.max, out Vector2 max)) return false;

            target = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        private bool TryWorldPoint(Camera cam, Vector2 world, out Vector2 local)
        {
            local = default;
            Vector3 screen = cam.WorldToScreenPoint(world);
            return screen.z >= 0f
                && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out local);
        }

        // Above the target pointing down, or below it pointing up when there is no room above.
        private void Place(Rect target)
        {
            Rect area = ((RectTransform)transform).rect;
            float height = arrow.rect.height;
            float offset = gap + Mathf.Round(bob * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / bobPeriod)));

            bool above = target.yMax + offset + height <= area.yMax;
            float y = above ? target.yMax + offset : target.yMin - offset;

            arrow.localRotation = above ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
            arrow.anchoredPosition = new Vector2(Mathf.Round(target.center.x), Mathf.Round(y));
        }
    }
}
