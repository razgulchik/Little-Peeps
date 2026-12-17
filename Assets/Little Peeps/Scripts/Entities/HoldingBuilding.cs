using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // A building that takes a unit in for a while and lets THE SAME unit out again (Unit.EnterHold): the
    // tavern, the mine. The unit keeps its population slot, its profession and the tool from its rack, and its
    // stamina clock stands still — what the stay does to the unit is the building's own business. Not a house:
    // a house ends the outing and has slots of its own.
    //
    // What every such building shares is here: how many it holds and who they are, what it needs of the island
    // to let them out, and giving a place back when its unit leaves the game from inside (Forget — its house
    // sold, run teardown). Whom it lets in, what happens inside and where a unit steps out is each building's
    // own. Only reachable through StructureSystem, which hands it the grid; without one nobody gets in, since
    // there would be no way back out.
    [RequireComponent(typeof(Structure))]
    public abstract class HoldingBuilding : MonoBehaviour, IEntrance
    {
        [Header("Room")]
        [Tooltip("Workers inside at once. A full building is a plain wall.")]
        [SerializeField, Min(1)] private int capacity = 2;

        [Header("Release")]
        [Tooltip("Clearance between the building's edge and the worker's collider as it steps out.")]
        [SerializeField, Min(0f)] protected float releaseGap = 0.1f;

        [Tooltip("Random spread on the direction a worker leaves in, so they don't all walk out on exact lines.")]
        [SerializeField, Min(0f)] protected float releaseJitterDegrees = 12f;

        // One place taken: who, how long until it is let out, and the stamina its stay has cost it so far (the
        // tavern takes none). A struct in a list — the list is the only state, its count is the occupancy.
        protected struct Guest
        {
            public Unit unit;
            public float timeLeft;
            public float spent;
        }

        protected readonly List<Guest> guests = new();

        // Injected by StructureSystem on placement, before Start. The instance is the authority on where the
        // building stands.
        protected ResourceSystem resourceSystem;
        protected IslandGrid grid;
        protected StructureInstance instance;

        public int Capacity => capacity;
        public int Occupied => guests.Count;

        protected bool HasRoom => guests.Count < capacity;
        protected bool OnGrid => grid != null && instance != null && instance.Def != null;

        public virtual void Initialize(ResourceSystem resources, IslandGrid grid, StructureInstance instance)
        {
            resourceSystem = resources;
            this.grid = grid;
            this.instance = instance;
        }

        public abstract bool Serves(Unit unit);
        public abstract bool TryEnter(Unit unit);

        // The building is being sold with units inside (StructureSystem's live removal, off the grid already):
        // everyone is put back on the field at once.
        public abstract void EvictAll();

        protected void TakeIn(Unit unit, float duration)
        {
            guests.Add(new Guest { unit = unit, timeLeft = duration });
            unit.EnterHold(this);
        }

        // The unit left the game from inside (Unit.LeaveBuilding, from SpawnSystem.Despawn): free its place
        // without letting it out — it is on its way back to the pool.
        public void Forget(Unit unit)
        {
            for (int i = guests.Count - 1; i >= 0; i--)
                if (guests[i].unit == unit) guests.RemoveAt(i);
        }
    }
}
