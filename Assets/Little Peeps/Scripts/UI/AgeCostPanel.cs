using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The price tag above the "Expand Island" button: one ResourceUnit per entry in the NEXT age's
    // AgeDef.resourceCost. Spawned at runtime from the same prefab the resource bar uses, so a cost of
    // one resource or of five reads correctly with no hand-placed slots to keep in sync — and an
    // icon/format change lands on the wallet and on the price at the same time.
    //
    // While the next age is free (RunContext.freeAgesLeft) there is no price to show: this object switches
    // off and the Free Label, its sibling in the age panel's column, stands in its place.
    //
    // Set up in the inspector: the ResourceUnit prefab, the container (the child with the Grid Layout
    // Group), and the shared ResourceIconSet. The systems come from UIServices.
    public class AgeCostPanel : MonoBehaviour, IUIElement
    {
        [SerializeField] private ResourceUnit unitPrefab;
        [SerializeField] private Transform container;        // parent with the Grid Layout Group; defaults to this
        [SerializeField] private ResourceIconSet iconSet;

        [Tooltip("Amount label colour while the player cannot pay that resource. The affordable colour " +
                 "is whatever the ResourceUnit prefab authors — nothing to keep in sync here.")]
        [SerializeField] private Color unaffordableColor = new Color(0.6078f, 0.1294f, 0.1176f);

        [Tooltip("Switched off while there is no price to show: the next age is free, or the final age is " +
                 "reached and there is nothing left to buy. Leave empty to hide this object.")]
        [SerializeField] private GameObject visibilityRoot;

        [Tooltip("Shown instead of the price while the next age is free. Must sit outside Visibility Root, " +
                 "or it would switch off with the price it replaces.")]
        [SerializeField] private GameObject freeLabel;

        private AgeSystem ageSystem;
        private ResourceSystem resourceSystem;

        // Where freeAgesLeft is read. Taken from the event payload, like the age below.
        private RunContext run;

        // The age we are standing IN; the price shown is the next one's. Taken from event
        // payloads rather than read back off AgeSystem, so the panel never depends on which of the two
        // handled RunStartedEvent first.
        private int currentAge = RunContext.FirstAge;

        private readonly List<ResourceUnit> units = new();
        private readonly List<ResourceCost> shown = new();   // the entry each unit displays, same index

        // From UIRoot once the run exists — even while switched off, since UIRoot finds inactive elements too.
        public void Initialize(UIServices ui)
        {
            ageSystem = ui.AgeSystem;
            resourceSystem = ui.ResourceSystem;
            run = ui.RunManager != null ? ui.RunManager.CurrentRun : null;
            if (run != null) currentAge = run.currentAge;
        }

        // Subscribed in Awake/OnDestroy, NOT OnEnable/OnDisable: this panel switches itself off when there is
        // no price to show, and a subscription tied to enabled-ness would go with it — leaving nothing to
        // hear the events that must bring it back.
        private void Awake()
        {
            EventBus<AgeStartedEvent>.Subscribe(OnAgeStarted);
            EventBus<RunStartedEvent>.Subscribe(OnRunStarted);
            EventBus<ResourceChangedEvent>.Subscribe(OnResourceChanged);
            EventBus<PerkAppliedEvent>.Subscribe(OnPerkApplied);
        }

        private void OnDestroy()
        {
            EventBus<AgeStartedEvent>.Unsubscribe(OnAgeStarted);
            EventBus<RunStartedEvent>.Unsubscribe(OnRunStarted);
            EventBus<ResourceChangedEvent>.Unsubscribe(OnResourceChanged);
            EventBus<PerkAppliedEvent>.Unsubscribe(OnPerkApplied);
        }

        // Build in Start (not Awake): by now GameBootstrap.Awake has injected the systems and the run
        // exists. Same rule as ResourcePanel — see the Awake note in GameBootstrap / SCENE_SETUP.md.
        private void Start()
        {
            if (ageSystem == null)
            {
                Debug.LogWarning("[AgeCostPanel] no AgeSystem — it comes from UIRoot, so the panel must sit " +
                                 "under the Canvas. The age cost stays blank.", this);
                return;
            }

            Transform parent = container != null ? container : transform;
            if (parent.childCount > 0)
                Debug.LogWarning($"[AgeCostPanel] '{parent.name}' already holds {parent.childCount} " +
                                 "child object(s). Cost units are spawned at runtime — delete the " +
                                 "hand-placed ones or they will sit next to the real prices.", this);

            Rebuild();
        }

        private void OnAgeStarted(AgeStartedEvent e)
        {
            currentAge = e.Age;
            Rebuild();
        }

        // A prestige restarts the ladder at the new run's age — rebuild against that, not the finished run's.
        private void OnRunStarted(RunStartedEvent e)
        {
            run = e.Run;
            currentAge = e.Run != null ? e.Run.currentAge : RunContext.FirstAge;
            Rebuild();
        }

        // Prices never change with the wallet, only their reachability does — so a resource tick
        // re-tints the existing units instead of rebuilding them.
        private void OnResourceChanged(ResourceChangedEvent e) => RefreshAffordability();

        // A perk may have made the next age free (FreeAgePerkDef) — the price gives way to the label at once.
        private void OnPerkApplied(PerkAppliedEvent _) => Rebuild();

        private void Rebuild()
        {
            if (ageSystem == null) return;

            Clear();

            AgeDef next = ageSystem.DefOf(currentAge + 1);
            bool free = next != null && run != null && run.freeAgesLeft > 0;
            bool priced = next != null && !free;

            GameObject root = visibilityRoot != null ? visibilityRoot : gameObject;
            if (root.activeSelf != priced) root.SetActive(priced);
            if (freeLabel != null && freeLabel.activeSelf != free) freeLabel.SetActive(free);

            if (!priced || next.resourceCost == null || unitPrefab == null) return;

            Transform parent = container != null ? container : transform;
            for (int i = 0; i < next.resourceCost.Count; i++)
            {
                ResourceCost entry = next.resourceCost[i];
                if (entry == null) continue;

                var unit = Instantiate(unitPrefab, parent);
                unit.Bind(iconSet != null ? iconSet.IconFor(entry.resourceType) : null, entry.amount);
                units.Add(unit);
                shown.Add(entry);
            }

            RefreshAffordability();
        }

        private void RefreshAffordability()
        {
            if (resourceSystem == null) return;

            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] == null) continue;
                bool affordable = resourceSystem.GetResource(shown[i].resourceType) >= shown[i].amount;
                if (affordable) units[i].ClearTint();
                else units[i].Tint(unaffordableColor);
                units[i].ShowRing(!affordable);
            }
        }

        private void Clear()
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] == null) continue;

                // Deactivate before Destroy: the object survives until the end of the frame, and a
                // layout group would count it alongside the replacements spawned a line later.
                units[i].gameObject.SetActive(false);
                Destroy(units[i].gameObject);
            }

            units.Clear();
            shown.Clear();
        }
    }
}
