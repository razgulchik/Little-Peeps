using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The offering cycle: a clock per cycle and the quota the gods want by its end. Pays an offering out of
    // the stock and moves on to the next cycle — and nothing else. It does NOT decide when either happens:
    // GameplayContainerState advances the clock (only in normal play, so every screen that pauses the game
    // pauses the cycle by construction) and opens the end-of-cycle window (OfferingEndState) when the time
    // is up — the only place an offering is paid.
    //
    // The cycle's state lives on RunContext, so this system holds nothing a new run has to reset.
    public class OfferingSystem : MonoBehaviour
    {
        [Tooltip("The cycles: length, quotas, special ones. Empty = the offering cycle is switched off.")]
        [SerializeField] private OfferingScheduleDef schedule;
        [SerializeField] private ResourceSystem resourceSystem;

        private RunContext run;

        // The current cycle's quota, built once per cycle rather than on every read — the HUD asks every
        // frame. Tagged with the run and cycle it was built for, so it can never be served to another.
        private List<ResourceCost> quota = new();
        private RunContext quotaRun;
        private int quotaCycle;

        // A new run, a different schedule, or the end of the final cycle changes the clock shown on the HUD.
        public event System.Action ScheduleStateChanged;

        public void Initialize(RunContext context)
        {
            run = context;
            ScheduleStateChanged?.Invoke();
        }

        // Another schedule for this play session (TestMode); the scene keeps the real one. Drops the cached
        // quota, which was built from the old schedule.
        public void UseSchedule(OfferingScheduleDef def)
        {
            schedule = def;
            quotaRun = null;
            ScheduleStateChanged?.Invoke();
        }

        // Re-bind on every run after the first, AgeSystem's reason: a prestige must not leave the clock
        // running on the finished run's cycle.
        private void OnEnable()  => EventBus<RunStartedEvent>.Subscribe(OnRunStarted);
        private void OnDisable() => EventBus<RunStartedEvent>.Unsubscribe(OnRunStarted);

        private void OnRunStarted(RunStartedEvent e) => Initialize(e.Run);

        private void Start()
        {
            if (schedule == null || schedule.IsEmpty)
                Debug.LogWarning($"[OfferingSystem] '{name}' has no Offering Schedule (or an empty one) — the " +
                                 "offering cycle is off: no quotas, no perks from offerings, no wrath.", this);
            if (resourceSystem == null)
                Debug.LogError($"[OfferingSystem] '{name}' has no ResourceSystem — no offering can be paid.", this);
        }

        // Whether there is a cycle to run at all: a schedule with something in it, and a run.
        public bool IsActive => run != null && schedule != null && schedule.HasCycle(run.offeringCycle);

        public int Cycle => IsActive ? run.offeringCycle : 0;

        // The current cycle's length — its own number of segments, so it changes from cycle to cycle.
        public float Duration => schedule != null && run != null ? schedule.SecondsOf(run.offeringCycle) : 0f;
        public float Elapsed => IsActive ? (float)run.offeringElapsed : 0f;
        public float TimeLeft => run != null ? Mathf.Max(0f, (float)(Duration - run.offeringElapsed)) : 0f;

        // The time strip's unit: one segment in seconds, the same for every cycle. Every cycle is a whole
        // number of segments, so every cycle starts and ends on a tick of the strip.
        public float SegmentSeconds => schedule != null ? schedule.segmentSeconds : 0f;

        // How long a cycle lasts, in segments — the strip reads ahead to place the offerings after this one.
        public int SegmentsOf(int cycle) => schedule != null ? schedule.SegmentsOf(cycle) : 0;

        // Segments the run has gone through before a cycle starts: the strip's year count at that cycle's
        // start, so its years run on from the run's start, across cycles.
        public int StartSegmentOf(int cycle) => schedule != null ? schedule.StartSegmentOf(cycle) : 0;
        public bool IsOver => IsActive && run.offeringElapsed >= Duration;
        public bool IsSpecial => IsActive && schedule.IsSpecial(run.offeringCycle);

        // The perk pool this cycle's offering pays out of. Read it BEFORE NextCycle: after that it is the
        // next cycle's.
        public PerkGrade RewardGrade => IsSpecial ? PerkGrade.Special : PerkGrade.Common;

        // What the gods want this cycle. Read-only: it is the system's cached list.
        public IReadOnlyList<ResourceCost> Quota
        {
            get
            {
                if (!IsActive) return System.Array.Empty<ResourceCost>();
                if (quotaRun != run || quotaCycle != run.offeringCycle)
                {
                    quota = schedule.QuotaOf(run.offeringCycle);
                    quotaRun = run;
                    quotaCycle = run.offeringCycle;
                }
                return quota;
            }
        }

        // The quota can be paid right now: all of it is in the stock.
        public bool CanOffer
        {
            get
            {
                if (!IsActive || resourceSystem == null) return false;

                var q = Quota;
                for (int i = 0; i < q.Count; i++)
                    if (resourceSystem.GetResource(q[i].resourceType) < q[i].amount) return false;
                return true;
            }
        }

        // Run the clock. Stops at the end of the cycle rather than past it: what happens then is the
        // caller's to decide, and the clock must still read "time's up" when it does.
        //
        // `mayEnd` false (a play rule: IPlayRules.OfferingMayEnd) — the step that would end the cycle is not
        // taken: the clock stands where it is, a frame short of the end, the bar in its last year, until it
        // may. Held says it is standing there.
        public void Advance(float deltaTime, bool mayEnd = true)
        {
            Held = false;
            if (!IsActive || deltaTime <= 0f) return;

            double next = System.Math.Min(run.offeringElapsed + deltaTime, Duration);
            if (!mayEnd && next >= Duration)
            {
                Held = true;
                return;
            }

            run.offeringElapsed = next;
        }

        // Move the clock on so that no more than `secondsLeft` of the cycle remain — a directed start (the first
        // run's guide). Never back: a cycle already further on keeps its time.
        public void LeaveAtMost(float secondsLeft)
        {
            if (!IsActive) return;

            double at = Duration - (double)Mathf.Max(0f, secondsLeft);
            if (at > run.offeringElapsed) run.offeringElapsed = at;
        }

        // The clock was held short of the end on its last Advance (see there).
        public bool Held { get; private set; }

        // Pay the whole quota out of the stock. False — and nothing spent — when it cannot be paid in full.
        // A paid offering then hands back whatever share of it the run's refunds cover (StatId.OfferingRefund):
        // the quota was in stock in full, or nothing would have been paid.
        public bool TryOffer()
        {
            if (!CanOffer) return false;

            var q = Quota;
            for (int i = 0; i < q.Count; i++)
                resourceSystem.AddResource(q[i].resourceType, -q[i].amount);

            for (int i = 0; i < q.Count; i++)
            {
                float refund = RefundOf(run.stats, q[i].resourceType, q[i].amount);
                if (refund > 0f) resourceSystem.AddResource(q[i].resourceType, refund);
            }

            Debug.Log($"[Offering] Cycle {run.offeringCycle} offered{(IsSpecial ? " (special)" : "")}.");
            return true;
        }

        // What comes back of `paid` of one resource: its share from the sheet, never below nothing and never
        // above what was paid.
        public static float RefundOf(RunStats stats, ResourceType type, float paid)
        {
            if (stats == null || paid <= 0f) return 0f;
            return paid * Mathf.Clamp01(stats.PercentOf(StatId.OfferingRefund, res: type));
        }

        // Advancing past a finite schedule's last entry records completion in the saved cycle number.
        public void NextCycle()
        {
            if (!IsActive) return;

            run.offeringCycle++;
            run.offeringElapsed = 0.0;
            if (!IsActive) ScheduleStateChanged?.Invoke();
        }
    }
}
