using UnityEngine;

namespace LittlePeeps
{
    // The mine: dug into the side of a mountain, two cells of it with the door in the middle (MineSpot), it trades
    // a miner's stamina for Stone. A working miner that comes up against the stretch, with room inside, is HELD
    // (HoldingBuilding): for visitDuration the mine takes stamina from it, staminaPerSecond at a time, and the
    // visit ends early if the miner runs out. Then it comes back out of the door with Stone for exactly the
    // stamina it spent — a nearly exhausted miner brings a smaller batch — and with whatever stamina it has left,
    // its pick still in hand. Nothing is recovered inside.
    //
    // The stone source names who may work here and what ONE unit of stamina is worth to them, and the payout is
    // credited through the production gateway like any harvest, so the yield perks reach it. It is paid at the
    // door, on the way out, never before.
    //
    // The mountain behind it stays a plain mountain. The mine's own wall is a thin strip along its stretch, just
    // proud of the rock, so a unit coming from the front meets the mine and one from any other side the mountain.
    // The cursor may bring a miner to the mine from anywhere: it is put in at the door.
    //
    // A door built up, or fenced off, keeps its miners inside, done and spending nothing more, until the way is
    // clear. A miner that ran out of stamina inside turns tired only as it steps out, stone in hand — and then
    // goes home at once in a run whose tired do (Unit.OnBecameTired).
    public class Mine : HoldingBuilding
    {
        [Header("Work")]
        [Tooltip("Seconds a miner stays inside. It comes out sooner if its stamina runs out.")]
        [SerializeField, Min(0.01f)] private float visitDuration = 4f;

        [Tooltip("Stamina a miner spends per second inside. On the field it spends 1 a second.")]
        [SerializeField, Min(0f)] private float staminaPerSecond = 1.5f;

        [Tooltip("The mine's source: Stone as its resource, the pickup effect, and the worker yields — who is let " +
                 "in, and the Stone ONE unit of stamina brings them. Paid once, as they come out.")]
        [SerializeField] private ResourceSourceDef stoneSource;

        [Header("Sound")]
        [Tooltip("A miner goes in. Empty = silent.")]
        [SerializeField] private SoundDef enterSound;
        [Tooltip("A miner comes out with its Stone. Empty = silent.")]
        [SerializeField] private SoundDef exitSound;

        private void Start()
        {
            if (!OnGrid)
                Debug.LogError($"Mine on '{name}' has no grid context — it must be built through StructureSystem, " +
                               "and until then it lets nobody in.", this);
            if (stoneSource == null)
                Debug.LogError($"Mine on '{name}' has no stone source (ResourceSourceDef) — nobody works in it.", this);
            if (resourceSystem == null)
                Debug.LogError($"Mine on '{name}' has no ResourceSystem — it pays nothing.", this);
        }

        // IEntrance — whom the mine is for: the workers its source lists, out in front of it, tired or not, room or
        // none (TryEnter adds those). So a tired miner at the door reads Blocked; anyone else, and a unit that
        // caught the strip's end from around the corner, Useless.
        public override bool Serves(Unit unit)
            => unit != null && OnGrid && stoneSource != null && stoneSource.TryGetYield(unit.Type, out _)
               && (unit.IsCarried || instance.Spot.IsInFront(grid, unit.BodyCenter));

        public override bool TryEnter(Unit unit)
        {
            if (!Serves(unit) || unit.IsTired || !HasRoom) return false;

            TakeIn(unit, visitDuration);
            unit.MakeSound(enterSound);
            return true;
        }

        // Scaled time, like every production clock: a paused game mines nothing. Walked backwards so a miner let
        // out can be removed in place.
        private void Update() => Tick(Time.deltaTime);

        private void Tick(float dt)
        {
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                var guest = Work(guests[i], dt);
                guests[i] = guest;
                if (guest.timeLeft > 0f || !DoorIsClear) continue;

                guests.RemoveAt(i);
                LetOut(guest);
            }
        }

        // `dt` more seconds of the visit. Over the moment the miner has nothing left to spend; a miner waiting
        // behind a blocked door is done and spends nothing more.
        private Guest Work(Guest guest, float dt)
        {
            if (guest.timeLeft <= 0f) return guest;

            guest.spent += guest.unit.SpendStamina(Mathf.Min(dt, guest.timeLeft) * staminaPerSecond);
            guest.timeLeft = guest.unit.IsTired ? 0f : guest.timeLeft - dt;
            return guest;
        }

        private bool DoorIsClear => instance.Spot.IsClear(grid);

        // Out of the door, walking straight away from the rock give or take the jitter. The body is what has to
        // clear the edge, not the feet the transform stands on. Paid before the miner may go home tired: that
        // ends its outing, and with it the profession the payout is credited to.
        private void LetOut(Guest guest)
        {
            var unit = guest.unit;
            Vector2 threshold = instance.Spot.Threshold(grid);
            Vector2 outward = instance.Spot.Out;

            unit.transform.position = threshold + outward * (unit.BodyRadius + releaseGap) - unit.BodyOffset;
            unit.Resume(Quaternion.Euler(0f, 0f, Random.Range(-releaseJitterDegrees, releaseJitterDegrees)) * outward);
            Pay(unit, guest.spent, threshold);
            unit.MakeSound(exitSound);

            if (unit.IsTired) unit.OnBecameTired();
        }

        private void Pay(Unit unit, float spent, Vector2 at)
        {
            if (resourceSystem == null || spent <= 0f) return;
            if (!stoneSource.TryGetYield(unit.Type, out float perStamina)) return;
            resourceSystem.AddHarvest(stoneSource, unit.Type, perStamina * spent, at);
        }

        // Sold: everyone out by the door with the Stone for what they have spent so far. The rock closes behind
        // them, so with the door built up there is nowhere to stand — they go home from there instead.
        public override void EvictAll()
        {
            if (!OnGrid) return;

            bool clear = DoorIsClear;
            for (int i = 0; i < guests.Count; i++)
            {
                var unit = guests[i].unit;
                if (unit == null) continue;
                LetOut(guests[i]);
                if (!clear && unit.IsOnField) unit.TryGoHome();
            }
            guests.Clear();
        }
    }
}
