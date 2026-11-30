using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The cells around a footprint and what stands on them: every cell a king's move from one of the
    // footprint's cells that is not one of them itself — the ring Footprint.Claims adds at border 1, diagonals
    // included. For a shape the ring hugs it, as a border does.
    //
    // What a building that needs something next to it asks: the placement rule of StructureDef.needsNeighbour
    // (a bloomery goes up only beside a tree), and the bloomery's own search for fuel. Both on a click or a
    // hit, never per frame for every building — the enumerators allocate.
    public static class Surroundings
    {
        // The ring around the footprint placed at `origin`, each cell once, off-island ones included.
        public static IEnumerable<Vector2Int> Cells(Vector2Int origin, Footprint footprint)
        {
            Vector2Int s = footprint.Size;
            for (int x = -1; x <= s.x; x++)
                for (int y = -1; y <= s.y; y++)
                    if (footprint.Claims(x, y, 1) && !footprint.Contains(x, y))
                        yield return new Vector2Int(origin.x + x, origin.y + y);
        }

        // What stands on the ring, each structure once however many ring cells it covers. Off-island and empty
        // cells give nothing.
        public static IEnumerable<StructureInstance> Neighbours(IslandGrid grid, Vector2Int origin, Footprint footprint)
        {
            var seen = new HashSet<StructureInstance>();
            foreach (var cell in Cells(origin, footprint))
            {
                var occupant = grid.GetCell(cell)?.occupant;
                if (occupant != null && seen.Add(occupant)) yield return occupant;
            }
        }

        // Whether one of `defs` stands around the footprint. None asked for = nothing needed, true.
        public static bool HasNeighbour(IslandGrid grid, Vector2Int origin, Footprint footprint, StructureDef[] defs)
        {
            if (defs == null || defs.Length == 0) return true;
            foreach (var neighbour in Neighbours(grid, origin, footprint))
                if (System.Array.IndexOf(defs, neighbour.Def) >= 0) return true;
            return false;
        }
    }
}
