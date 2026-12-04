using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The resource on anything that pays when a worker hits it: grants def.resource each time an allowed
    // worker hits the host CollisionTarget, and after def.hitsToDeplete paying hits does what def.depletion
    // says — regrow in place, despawn, or never run out at all. Config lives in the ResourceSourceDef asset;
    // per-instance state lives here. The one harvest component for every source: a natural node
    // (tree/wheat/stone), a building-source (Forge/Market, Never) and an animal (alpaca/boar/fox,
    // next to Animal + AnimalWander) alike.
    //
    // Two states (Regrow sources only):
    //   Ready     — ripe/grown, harvestable.
    //   Harvested — used up, regrowing. Its colliders are off unless the def keeps the body (a shorn
    //               alpaca still bumps into units, it just pays nothing). After def.regrowTime it
    //               returns to Ready — on the first frame no unit's body touches the cells its structure
    //               stands on.
    //
    // The cells, not the source's own collider: the same rule a building goes up by (a construction site
    // waits for nobody on its cells), so whatever turns solid on the island waits for one and the same
    // thing. Every source of a structure asks about the same cells, so no tree of a forest cell grows
    // while a unit is anywhere in it — none can close a clearing around it — and every tree that is due
    // comes back the moment the unit has left. A game convention, deliberately: a collider that sticks out
    // of its cells is not covered, and a unit pinned there is StuckWatch's to rescue.
    //
    // What the states LOOK like is not this component's business: each kind of source has its own view
    // next to it — ResourceSourceView for nodes (ready and harvested roots, the reap fade), ForgeHeatView
    // for the forge, QuarryView for the quarry's cracks (HitsLeft), and so on — which reads IsReady and
    // listens to Depleted / Regrown. A source with no view simply never changes its look.
    //
    // A building with rules of its own (the forge's heat, the paddy's crop, the mill's store) is an add-on
    // next to this, never a second payer: an IHitGate says WHETHER a hit pays, an IYieldScale HOW MUCH, and
    // Paid tells it the hit did. The def, the payout and the pickup effect stay here, one place for all.
    //
    // A def marked lockedUntilPerk is SHUT until a perk opens it (UnlockSourcePerkDef → ResourceSystem.IsOpen):
    // berries on a fence before Bramble Rails. Shut, the source is not there at all — it pays nothing, serves
    // nobody (its host is the plain wall it was) and its view shows no ready look. Opened mid-run, it comes up
    // as it stands — ready — and Opened tells the view; in a continued run the perks are replayed before the
    // island is rebuilt, so it is simply open from its Start.
    //
    // Despawn destroys the whole object on the hit that uses it up. Only a den's animal may do that:
    // the den (AnimalSpawner, told through Animal) replaces it, while a structure would leave its grid
    // cells taken by nothing — Start refuses that combination loudly.
    [RequireComponent(typeof(CollisionTarget))]
    public class ResourceSource : MonoBehaviour, ICollisionEffect, IRunState
    {
        private enum State { Ready, Harvested }

        [SerializeField] private ResourceSourceDef def;
        [SerializeField] private ResourceSystem resourceSystem; // scene ref — can't live in the SO
        [SerializeField] private SpawnSystem spawnSystem;       // scene ref — the units a regrow waits for

        [Header("Harvest VFX")]
        [Tooltip("Where the pickup effect and the floating number leave from. Empty = this transform. " +
                 "Wheat's Visual root is offset from the prefab root, so without an anchor the ear " +
                 "would fly out of the cell's pivot rather than the middle of the field.")]
        [SerializeField] private Transform fxAnchor;

        private CollisionTarget host;
        private IYieldScale[] yieldScales;
        private int hitsLeft;
        private State state = State.Ready;
        private float respawnTimer;
        private IReadOnlyList<Rect> cells;   // the structure's, in the world; null = none (an animal)
        private bool despawned;              // a Despawn source's last hit has landed; it is gone by the frame's end

        // A hit has just paid — after the credit, before any depletion. What an add-on settles its own
        // state on (the mill empties its store), since only here is it certain the hit paid.
        public event Action Paid;

        // Used up (Regrow only) — fired on the hit that does it, so a view's reaction lands on that frame.
        public event Action Depleted;

        // Back to Ready after the regrow time.
        public event Action Regrown;

        // A perk has just opened this locked source (lockedUntilPerk) — once, on the perk that does it.
        public event Action Opened;

        public ResourceSourceDef Def => def;

        // Harvestable right now. Always true for Never and Despawn sources.
        public bool IsReady => state == State.Ready;

        // Paying hits still to take before the source is used up — what a view showing wear reads (QuarryView).
        // Back to def.hitsToDeplete on the regrow; a Never source never counts down.
        public int HitsLeft => hitsLeft;

        // Not shut behind a perk: always, unless the def is lockedUntilPerk and the run has not opened it. Asked
        // at the point of use, through the system that holds the run (ResourceSystem.IsOpen).
        public bool IsOpen => resourceSystem != null ? resourceSystem.IsOpen(def) : def != null && !def.lockedUntilPerk;

        // What Opened was last told — so it fires once, on the perk that opens the source, not on every perk after.
        private bool shownOpen;

        private void Awake()
        {
            host = GetComponent<CollisionTarget>();
            // Own GameObject only, not children: a scale belongs to the source it sits on, and in a
            // composite prefab (forest) each child tree is its own source with its own scales.
            yieldScales = GetComponents<IYieldScale>();
            if (def != null) hitsLeft = def.hitsToDeplete;
        }

        // Optional runtime injection (StructureSystem calls this when placing a structure at runtime,
        // since a prefab can't serialize a reference to a scene system). Mirrors Spawner.Initialize.
        // `cells`: the world rects of the cells the structure stands on (ConstructionArea.CellRects), shared
        // by all its sources; null for a source that stands on none — an animal.
        public void Initialize(ResourceSystem system, SpawnSystem spawns, IReadOnlyList<Rect> cells)
        {
            resourceSystem = system;
            spawnSystem = spawns;
            this.cells = cells;
        }

        // The run's stat sheet, for add-ons on this source that resolve their own numbers (ForgeHeat).
        // Null before injection or outside a run — callers fall back to their base value.
        public RunStats Stats => resourceSystem != null ? resourceSystem.Stats : null;

        // Whether a worker of this type gets paid here right now. The def decides who, the state decides
        // when — a source that keeps its body while regrowing still takes hits, and none of them pay.
        // Exposed so a gate on this object can tell a paying hit from a stray bounce BEFORE OnHit
        // settles it.
        public bool Accepts(UnitType type) => def != null && state == State.Ready && IsOpen && def.TryGetYield(type, out _);

        // ICollisionEffect — whom this source is for: every worker the def lists, ready or not. Accepts adds
        // the "now"; this is what tells a tired lumberjack's hit on a tree (Blocked) from a farmer's (Useless).
        // A shut source serves nobody: the fence it hangs on is a wall like any other.
        public bool Serves(Unit unit) => unit != null && def != null && IsOpen && def.TryGetYield(unit.Type, out _);

        // Only a locked def can be opened, so only its sources listen for the perk.
        private void OnEnable()
        {
            if (def != null && def.lockedUntilPerk) EventBus<PerkAppliedEvent>.Subscribe(OnPerkApplied);
        }

        private void OnDisable()
        {
            if (def != null && def.lockedUntilPerk) EventBus<PerkAppliedEvent>.Unsubscribe(OnPerkApplied);
        }

        private void OnPerkApplied(PerkAppliedEvent e)
        {
            if (shownOpen || !(e.Perk is UnlockSourcePerkDef) || !IsOpen) return;
            shownOpen = true;
            Opened?.Invoke();
        }

        private void Start()
        {
            shownOpen = IsOpen;

            if (def == null)
                Debug.LogError($"ResourceSource on '{name}' has no ResourceSourceDef assigned.", this);
            if (resourceSystem == null)
                Debug.LogError($"ResourceSource on '{name}' has no ResourceSystem assigned.", this);

            if (def != null && def.depletion == Depletion.Despawn && GetComponentInParent<Structure>(true) != null)
                Debug.LogError($"ResourceSource on '{name}': '{def.name}' is set to Despawn, but this is a " +
                               "structure — destroying it would leave its grid cells taken. Despawn is for " +
                               "a den's animals; use Regrow here.", this);

            if (def != null && def.depletion == Depletion.Regrow && !def.keepBodyWhileDepleted &&
                (spawnSystem == null || cells == null))
                Debug.LogError($"ResourceSource on '{name}' gives its body up while regrowing but was given no " +
                               "SpawnSystem or no cells — it will regrow onto units standing on it.", this);
        }

        // ICollisionEffect — dispatched by CollisionTarget.HandleHit when a unit hits the host. UsedUp on the
        // hit that depletes or despawns the source: that hit shows as the reap, not as a bump.
        public HitOutcome OnHit(Unit unit, CollisionTarget target)
        {
            if (state == State.Harvested || despawned || def == null || resourceSystem == null || unit == null || !IsOpen) return HitOutcome.None;
            if (!def.TryGetYield(unit.Type, out float amount)) return HitOutcome.None;

            // Add-on scales (ForgeHeat) multiply the BASE amount, so they sit under the run's modifiers
            // exactly like a bigger authored yield would — see IYieldScale.
            for (int i = 0; i < yieldScales.Length; i++) amount *= yieldScales[i].Factor(unit);

            // Through the production gateway: the base amount is scaled by the worker's yield modifier
            // and the global production multiplier before being credited. The def goes along because it
            // is the yield modifier's source scope, not just where the ResourceType came from.
            resourceSystem.AddHarvest(def, unit.Type, amount, FxOrigin);
            Paid?.Invoke();
            unit.MakeSound(def.hitSound);

            if (def.depletion == Depletion.Never) return HitOutcome.Worked;
            if (--hitsLeft > 0) return HitOutcome.Worked;

            unit.MakeSound(def.depleteSound);

            // Despawn: gone for good. The feedback above was already sent with the position, so it
            // outlives the node; the den hears about the loss from Animal.OnDestroy.
            if (def.depletion == Depletion.Despawn)
            {
                despawned = true;   // Destroy is deferred: a second unit crossing in this same step must not be paid too
                Destroy(gameObject);
            }
            else Deplete();
            return HitOutcome.UsedUp;
        }

        // Where harvest feedback leaves from. Authored in the prefab so art decides it, not code.
        private Vector3 FxOrigin => fxAnchor != null ? fxAnchor.position : transform.position;

        private void Update()
        {
            if (state != State.Harvested) return;

            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f && !SomeoneOnTheCells()) Respawn();
        }

        // Whether a unit's body touches the structure's cells — the same test a construction site takes
        // its insiders by (ConstructionArea). Only a source that gave its body up has anything to wait for.
        private bool SomeoneOnTheCells()
        {
            if (def.keepBodyWhileDepleted || cells == null || spawnSystem == null) return false;

            var units = spawnSystem.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit != null && unit.IsOnField && ConstructionArea.Overlaps(cells, unit.BodyCenter, unit.BodyRadius))
                    return true;
            }

            var geese = Goose.Alive;
            for (int i = 0; i < geese.Count; i++)
                if (geese[i] != null && ConstructionArea.Overlaps(cells, geese[i].BodyCenter, geese[i].BodyRadius))
                    return true;
            return false;
        }

        // Regrow delay with the run modifier applied. The stats sheet is asked for at the point of use,
        // never cached: it belongs to the run, and a node placed in one run outlives it. A perk that
        // speeds regrowth is a NEGATIVE percent — this is the delay in seconds, not a rate. Scoped by
        // the def, so "trees regrow faster" leaves wheat alone; a modifier with no source hits all.
        private float ResolveRespawnTime()
        {
            var stats = resourceSystem != null ? resourceSystem.Stats : null;
            return stats != null
                ? stats.Apply(def.regrowTime, StatId.SourceRespawn, source: def)
                : def.regrowTime;
        }

        // Used up by something other than a worker's hit — a bloomery burning a tree as fuel. Nothing is paid
        // and no sound is made, but the source goes exactly the way its last paying hit would take it: the
        // stump, the regrow on the def's clock (and the run's modifiers), Depleted for the view's reap. Only a
        // ready, open Regrow source has anything to give; true = it was used up now.
        public bool UseUp()
        {
            if (def == null || def.depletion != Depletion.Regrow || state != State.Ready || !IsOpen) return false;
            Deplete();
            return true;
        }

        // Harvested: used up until it regrows. The colliders go off unless the def keeps the body — then
        // units still bump into it (or cross its trigger) and OnHit, gated on the state, pays nothing.
        private void Deplete()
        {
            state = State.Harvested;
            respawnTimer = ResolveRespawnTime();
            if (!def.keepBodyWhileDepleted) host.SetColliderEnabled(false);
            Depleted?.Invoke();
        }

        // Ready again: regrown, harvestable.
        private void Respawn()
        {
            state = State.Ready;
            hitsLeft = def.hitsToDeplete;
            if (!def.keepBodyWhileDepleted) host.SetColliderEnabled(true);
            Regrown?.Invoke();
        }

        // IRunState — a saved run: the hits left, and a used-up source's regrow with the time it still has to
        // wait. Put back SILENTLY: no Depleted, so no view plays the reap; the view reads IsReady at its Start
        // and comes up as the stump it was. The body goes off exactly as Deplete takes it.
        public string StateKey => "source";

        public void SaveState(List<float> into)
        {
            into.Add(hitsLeft);
            into.Add(state == State.Harvested ? 1f : 0f);
            into.Add(respawnTimer);
        }

        public void LoadState(IReadOnlyList<float> from)
        {
            if (def == null || from == null || from.Count < 3) return;

            hitsLeft = Mathf.Clamp(Mathf.RoundToInt(from[0]), 1, Mathf.Max(1, def.hitsToDeplete));
            if (from[1] < 0.5f || def.depletion != Depletion.Regrow) return;

            state = State.Harvested;
            respawnTimer = Mathf.Max(0f, from[2]);
            if (!def.keepBodyWhileDepleted && host != null) host.SetColliderEnabled(false);
        }

        // Debug: set up what happens around a regrow without waiting on workers (right-click the component
        // header, Play Mode). Deplete fells the source as its last paying hit would, minus the payout and
        // the sound; Regrow only ends the timer, so the regrow itself still runs from Update by the same
        // rule as a real one — it waits for its cells to be clear. A unit on a stump at regrow: pause, drag
        // a unit onto the stump in the Scene view, Regrow Now, unpause. Every source of a structure at once
        // (a whole forest cell) is the Structure's own menu.
        [ContextMenu("Deplete Now")]
        private void DebugDeplete()
        {
            if (DebugInPlayMode()) DepleteForDebug();
        }

        [ContextMenu("Regrow Now")]
        private void DebugRegrow()
        {
            if (DebugInPlayMode()) RegrowForDebug();
        }

        private bool DebugInPlayMode()
        {
            if (Application.isPlaying) return true;
            Debug.LogWarning($"ResourceSource on '{name}': the debug menu works in Play Mode only.", this);
            return false;
        }

        // Only a ready Regrow source has anything to fell; Depleted still fires, so the view shows the stump.
        internal void DepleteForDebug()
        {
            if (def == null || def.depletion != Depletion.Regrow || state != State.Ready) return;
            Deplete();
        }

        internal void RegrowForDebug()
        {
            if (state == State.Harvested) respawnTimer = 0f;
        }
    }
}
