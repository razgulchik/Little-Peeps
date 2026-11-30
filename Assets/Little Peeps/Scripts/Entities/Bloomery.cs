using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The bloomery: a small furnace that burns the trees around it for Metal. A working hit does one of three
    // things, by the charges the furnace holds:
    //   short of full, with fuel beside it — burns ONE tree (or Bamboo) and adds a charge. Nothing is paid, but
    //                                         the hit worked: the gate keeps it (GateAnswer.Kept);
    //   short of full, with no fuel        — a plain bounce; the charges stay, the furnace waits for fuel;
    //   full (two charges)                 — smelts: the ResourceSource next to this pays the Metal, and Paid
    //                                         empties the furnace. No fuel burns on that hit.
    // So a batch of Metal takes three hits and two logs.
    //
    // Fuel is what stands in the cells around the footprint, diagonals included (Surroundings) — the same ring
    // the furnace had to have a tree in to be placed (StructureDef.needsNeighbour). Only a READY source of a
    // fuel def burns: the burn uses it up exactly as a lumberjack's last hit would (ResourceSource.UseUp), so a
    // tree becomes a stump and regrows on its own clock, Bamboo goes back to growing. Of several, the one
    // nearest the furnace's middle burns first.
    //
    // Who works it is the source's def (workerYields), like every building: the same list charges and smelts.
    // A worker it doesn't list is let through untouched — the source pays it nothing (Useless), and it neither
    // charges the furnace nor burns a tree. A tired worker never gets here: CollisionTarget stops it before the
    // gates.
    //
    // The charges and the fuel list live here, on the component, not in a def or the stats — one kind of
    // bloomery; a perk that wants them turns them into stats then (the ForgeHeat way).
    [RequireComponent(typeof(ResourceSource))]
    public class Bloomery : MonoBehaviour, IHitGate, IRunState
    {
        // What a working hit does, by the charges held and whether fuel stands beside the furnace.
        public enum Step { Stoke, Wait, Smelt }

        [Tooltip("What it burns: sources of these defs standing in the cells around it (diagonals included). " +
                 "A forest's trees are Tree sources each.")]
        [SerializeField] private ResourceSourceDef[] fuel;

        [Tooltip("Charges a smelt takes: the hits that burn fuel before the one that pays.")]
        [SerializeField, Min(1)] private int chargesToSmelt = 2;

        [Tooltip("What a stoking hit sounds like — the bellows. Empty = the plain bounce.")]
        [SerializeField] private SoundDef stokeSound;

        private ResourceSource source;
        private IslandGrid grid;
        private StructureInstance instance;
        private int charges;

        // For presentation (the embers).
        public int Charges => charges;
        public int ChargesToSmelt => chargesToSmelt;

        // Injected by StructureSystem, like Tavern: where the furnace stands, to find what stands around it.
        public void Initialize(IslandGrid grid, StructureInstance instance)
        {
            this.grid = grid;
            this.instance = instance;
        }

        private void Awake()
        {
            // RequireComponent only adds the source when this component is added; a prefab made before that
            // can still lack it, and then there is nobody to pay.
            source = GetComponent<ResourceSource>();
            if (source == null)
                Debug.LogError($"Bloomery on '{name}' needs a ResourceSource on the same object — it pays nothing.", this);
        }

        private void OnEnable() { if (source != null) source.Paid += OnPaid; }
        private void OnDisable() { if (source != null) source.Paid -= OnPaid; }

        private void Start()
        {
            var def = source != null ? source.Def : null;
            if (def != null && def.depletion != Depletion.Never)
                Debug.LogError($"Bloomery on '{name}': '{def.name}' must be Never — the furnace runs empty, never " +
                               "out; used up, it would stop taking hits for the regrow time.", this);
            if (grid == null || instance == null)
                Debug.LogError($"Bloomery on '{name}' was given no grid — it will never find fuel. " +
                               "StructureSystem.CreateStructure initializes it.", this);
            if (fuel == null || fuel.Length == 0)
                Debug.LogError($"Bloomery on '{name}' has nothing in Fuel — it will never charge.", this);
        }

        // What a working hit does with `charges` held out of `toSmelt`, fuel beside it or not.
        public static Step Decide(int charges, int toSmelt, bool hasFuel)
        {
            if (charges >= toSmelt) return Step.Smelt;
            return hasFuel ? Step.Stoke : Step.Wait;
        }

        // IHitGate — the whole rule, above. The search for fuel runs only for a hit that could stoke.
        public GateAnswer TryConsume(Unit unit, in HitReport hit)
        {
            if (source == null || unit == null || !source.Accepts(unit.Type)) return GateAnswer.Through;

            var log = charges < chargesToSmelt ? NearestFuel() : null;
            switch (Decide(charges, chargesToSmelt, log != null))
            {
                case Step.Smelt:
                    return GateAnswer.Through;
                case Step.Wait:
                    return GateAnswer.Refused;
                default:
                    log.UseUp();
                    charges++;
                    unit.MakeSound(stokeSound);
                    return GateAnswer.Kept;
            }
        }

        private void OnPaid() => charges = 0;

        // The ready fuel nearest the furnace's middle, among what stands around it. A building still going up
        // is a site, not what it will be, and burns nothing.
        private ResourceSource NearestFuel()
        {
            if (grid == null || instance == null || fuel == null) return null;

            Vector2 middle = (Vector2)transform.position + new Vector2(0f, instance.Def.size.y * grid.CellSize * 0.5f);
            ResourceSource nearest = null;
            float best = float.PositiveInfinity;
            foreach (var neighbour in Surroundings.Neighbours(grid, instance.Cell, instance.Def.Footprint))
            {
                if (neighbour.UnderConstruction || neighbour.RuntimeObject == null) continue;

                foreach (var candidate in neighbour.RuntimeObject.GetComponentsInChildren<ResourceSource>())
                {
                    if (!candidate.IsReady || Array.IndexOf(fuel, candidate.Def) < 0) continue;

                    float distance = ((Vector2)candidate.transform.position - middle).sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        nearest = candidate;
                    }
                }
            }
            return nearest;
        }

        // IRunState — a saved run: the charges held.
        public string StateKey => "bloomery";

        public void SaveState(List<float> into) => into.Add(charges);

        public void LoadState(IReadOnlyList<float> from)
        {
            if (from != null && from.Count >= 1) charges = Mathf.Clamp(Mathf.RoundToInt(from[0]), 0, chargesToSmelt);
        }
    }
}
