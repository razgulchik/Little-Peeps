using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The market's stock: goods come back onto its stalls by themselves, one item at a time, up to what the
    // stalls hold, and every paying hit sells ONE. Nothing has to keep it going: it restocks whether anyone
    // comes or not, and full stalls wait for buyers. So a market sells at most what lies on its stalls, and past
    // that one item per restock — however many come and however long a visit is (VisitZone, MarketVisitHits):
    // busier trade empties it sooner, never deeper. More markets, more stalls.
    //
    // The mill's way (Mill), one item a hit instead of the whole store. The resource is the ResourceSource next
    // to this, like every source's: its def (Never — a market runs empty, never out) says who may buy and what
    // ONE item is worth to them, and it credits the payout and fires the pickup effect. This component is its
    // add-on:
    //   IHitGate — a hit on bare stalls is a plain bounce. The gate sits on the root, and CollisionTarget asks
    //              the root's gates before its children's, so this is asked before the passage's VisitZone:
    //              bare stalls spend nobody's visit;
    //   Paid     — and only then is the item gone. A worker the def doesn't list bounces off without paying, so
    //              the item stays for a buyer. A tired worker never gets here: CollisionTarget stops it before
    //              the gates.
    //
    // The restock clock runs while the stalls have room, and a sale does not set it back: under steady trade an
    // item still comes back every secondsPerItem. While the stalls are full the clock stands — nothing is
    // restocked in advance — so the first item after a sale from full stalls takes a whole secondsPerItem. A new
    // market opens with bare stalls, as a new mill opens with an empty yard.
    //
    // The clock and the capacity live here, on the component, not in a def or the stats — one kind of market; a
    // perk that wants one of them turns it into a stat then (the ForgeHeat way). Game time, like every production
    // clock: a paused game (a perk pick, an age transition) restocks nothing. The stock belongs to this object,
    // so it is gone with the market and with the run.
    [RequireComponent(typeof(ResourceSource))]
    public class MarketStock : MonoBehaviour, IHitGate, IRunState
    {
        [Header("Restock")]
        [Tooltip("Seconds for one item to come back onto the stalls. The clock only runs while they have room, " +
                 "and a sale doesn't set it back.")]
        [SerializeField, Min(0.01f)] private float secondsPerItem = 5f;

        [Tooltip("Items the stalls hold: what the market sells before it waits on the restock. Each paying hit " +
                 "sells one.")]
        [SerializeField, Min(1)] private int capacity = 12;

        private ResourceSource source;
        private int stocked;                      // whole items on the stalls
        private float progress;                   // seconds restocked toward the next item

        // For presentation (the goods on the stalls).
        public int Stocked => stocked;
        public int Capacity => capacity;

        private void Awake()
        {
            // RequireComponent only adds the source when this component is added; a prefab made before that
            // can still lack it, and then there is nobody to pay.
            source = GetComponent<ResourceSource>();
            if (source == null)
                Debug.LogError($"MarketStock on '{name}' needs a ResourceSource on the same object — it pays nothing.", this);
        }

        private void OnEnable() { if (source != null) source.Paid += OnPaid; }
        private void OnDisable() { if (source != null) source.Paid -= OnPaid; }

        private void Start()
        {
            var def = source != null ? source.Def : null;
            if (def != null && def.depletion != Depletion.Never)
                Debug.LogError($"MarketStock on '{name}': '{def.name}' must be Never — the market runs empty, never " +
                               "out; used up, it would stop taking hits for the regrow time on top of its own restock.", this);
        }

        // IHitGate — a plain look, nothing spent: the item goes on Paid, once the hit has really paid.
        public GateAnswer TryConsume(Unit unit, in HitReport hit) => stocked > 0 ? GateAnswer.Through : GateAnswer.Refused;

        // One item sold. The clock is left where it is: a sale is no reason to restock any slower.
        private void OnPaid()
        {
            if (stocked > 0) stocked--;
        }

        // IRunState — a saved run: the items on the stalls and the one on its way.
        public string StateKey => "market";

        public void SaveState(List<float> into)
        {
            into.Add(stocked);
            into.Add(progress);
        }

        public void LoadState(IReadOnlyList<float> from)
        {
            if (from == null || from.Count < 2) return;

            stocked = Mathf.Clamp(Mathf.RoundToInt(from[0]), 0, capacity);
            progress = stocked >= capacity ? 0f : Mathf.Max(0f, from[1]);
        }

        private void Update() => Restock(Time.deltaTime);

        // A long frame may bring more than one item, never past the capacity; filling up drops the part-restocked
        // item, so full stalls bank nothing for later.
        private void Restock(float seconds)
        {
            if (stocked >= capacity) return;

            progress += seconds;
            while (progress >= secondsPerItem && stocked < capacity)
            {
                progress -= secondsPerItem;
                stocked++;
            }
            if (stocked >= capacity) progress = 0f;
        }
    }
}
