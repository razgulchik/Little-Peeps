using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // Pure C# data structure for the tile grid; no MonoBehaviour.
    //
    // SPARSE grid keyed by SIGNED cell coordinates, anchored to a FIXED point in world space: the
    // center of cell c is at world (c + 0.5) * cellSize, independent of which cells exist. A cell
    // exists only if it has been added (the IslandGenerator seeds them), so:
    //  - the island can be any shape (clean square, ragged edges, detached clusters) — only the
    //    cells that exist are land; a missing cell is simply off-island;
    //  - growth in any direction / from any side is just "add more cells" — no reallocation, and
    //    every existing cell keeps BOTH its coordinate and its world position for the whole game
    //    (the key IS the coordinate, nothing ever shifts → no re-indexing of placed structures);
    //  - "can't build past the edge" falls out for free (a missing footprint cell fails CanPlace).
    //
    // Cell c maps 1:1 to a Unity tilemap cell c (same (c+0.5) center convention), so tiles,
    // structures and the grid overlay align natively with no editor offset.
    //
    // Performance note: lookups are O(1) dictionary hits and the grid is never queried in the
    // per-frame / per-collision path (units are physics-driven). Heavy generation passes should run
    // on a dense local scratch buffer and commit the result here once (see IslandGenerator).
    public class IslandGrid
    {
        public class Cell
        {
            public TerrainType terrain;
            public StructureInstance occupant;

            // What the occupant was built over, still standing there: the river under a bridge. Null under
            // anything that stands on the ground. Written by Place and Remove alone.
            public StructureInstance beneath;
        }

        private readonly Dictionary<Vector2Int, Cell> cells;
        private readonly Dictionary<Edge, EdgeInstance> edges = new();   // fences on cell boundaries
        private readonly Dictionary<Edge, StructureInstance> mines = new();   // each under both edges of its stretch
        private readonly float cellSize;

        // Read-only view for renderers / iteration (e.g. tilemap refresh).
        public IReadOnlyDictionary<Vector2Int, Cell> Cells => cells;
        public IReadOnlyDictionary<Edge, EdgeInstance> Edges => edges;
        public float CellSize => cellSize;

        public IslandGrid(float cellSize, int initialCapacity = 0)
        {
            this.cellSize = cellSize;
            cells = initialCapacity > 0 ? new Dictionary<Vector2Int, Cell>(initialCapacity)
                                        : new Dictionary<Vector2Int, Cell>();
        }

        // Create the cell at coord (or update its terrain, keeping any occupant). Used by the
        // generator to seed the initial island and to add cells on expansion.
        public void SetCell(Vector2Int coord, TerrainType terrain)
        {
            if (cells.TryGetValue(coord, out var cell)) cell.terrain = terrain;
            else cells[coord] = new Cell { terrain = terrain };
        }

        public Cell GetCell(Vector2Int coord)
        {
            return cells.TryGetValue(coord, out var cell) ? cell : null;
        }

        // True if a structure with this footprint can be placed at origin: every claimed cell must exist
        // (be land) and be unoccupied, and every footprint cell must be an allowed terrain. Empty/null
        // allowedTerrain = any.
        public bool CanPlace(Vector2Int origin, Footprint footprint, TerrainType[] allowedTerrain, int border = 0)
            => CanPlace(origin, footprint, allowedTerrain, border, onWater: false);

        // `onWater` (StructureDef.onWater) turns the occupancy rule of the footprint's own cells around: each
        // must hold water, bare — under a bridge the occupant is the bridge, so nothing goes over it twice.
        private bool CanPlace(Vector2Int origin, Footprint footprint, TerrainType[] allowedTerrain, int border, bool onWater)
        {
            // A structure claims its footprint GROWN by `border` on every side — the border is just extra
            // claimed territory, not a separate thing (a 2x2 house with border 1 claims 4x4; an L-shaped
            // one claims a ring that hugs the L, see Footprint.Claims). The whole claimed area must be
            // on-island and unoccupied; terrain is only checked on the actual footprint (the border is
            // claimed spacing, any land will do).
            Vector2Int s = footprint.Size;
            for (int x = -border; x < s.x + border; x++)
            {
                for (int y = -border; y < s.y + border; y++)
                {
                    if (!footprint.Claims(x, y, border)) continue;

                    var cell = GetCell(new Vector2Int(origin.x + x, origin.y + y));
                    if (cell == null) return false;            // off-island (footprint or claimed border)

                    // occupied (footprint or claimed border) — or, for what stands on water, dry
                    bool overWater = onWater && footprint.Contains(x, y);
                    if (overWater ? !WaterSides.IsWater(cell.occupant) : cell.occupant != null) return false;

                    if (footprint.Contains(x, y) && !IsTerrainAllowed(cell.terrain, allowedTerrain)) return false;
                    if (HasFenceInside(origin, footprint, border, x, y)) return false;
                }
            }
            return true;
        }

        // True when a fence stands on the east or north side of claimed cell (x, y) AND the cell across
        // that side is claimed too — a fence the structure would stand on. East and north only, so each
        // inner edge is asked once over the sweep; the outline is never asked, a fence may run along it.
        // The same rule as CanPlaceEdge's "inside" from the other direction.
        private bool HasFenceInside(Vector2Int origin, Footprint footprint, int border, int x, int y)
        {
            if (edges.Count == 0) return false;
            Vector2Int cell = new Vector2Int(origin.x + x, origin.y + y);
            if (footprint.Claims(x + 1, y, border) && edges.ContainsKey(new Edge(new Vector2Int(cell.x + 1, cell.y), false)))
                return true;
            return footprint.Claims(x, y + 1, border) && edges.ContainsKey(new Edge(new Vector2Int(cell.x, cell.y + 1), true));
        }

        // The whole placement rule for `def` at origin: the cell rule above, plus what the def adds on top —
        // a bridge stands on the river, a watermill needs it across one of its edges (WaterSides), a bloomery a
        // tree beside it (Surroundings). Every placement path asks this one (build, move, generated content), so
        // the ghost can never promise a spot the builder refuses.
        public bool CanPlace(Vector2Int origin, StructureDef def)
        {
            if (def.placement != PlacementKind.Cell) return false;   // a fence or a mine has a rule of its own below
            var footprint = def.Footprint;
            if (!CanPlace(origin, footprint, def.allowedTerrain, def.border, def.onWater)) return false;
            if (def.needsWaterSide && WaterSides.Find(this, origin, footprint) == WaterSide.None) return false;
            return Surroundings.HasNeighbour(this, origin, footprint, def.needsNeighbour);
        }

        // The terrain rule on its own: empty = any. Public for the build card, which lists the terrains a
        // building may stand on by this same rule.
        public static bool IsTerrainAllowed(TerrainType terrain, TerrainType[] allowed)
        {
            if (allowed == null || allowed.Length == 0) return true;
            for (int i = 0; i < allowed.Length; i++)
                if (allowed[i] == terrain) return true;
            return false;
        }

        // Mark the structure's whole claimed territory (footprint grown by its def.border) as occupied. One
        // built over water keeps what it covers beneath it.
        public void Place(Vector2Int origin, Footprint footprint, StructureInstance structureInstance)
        {
            int border = structureInstance.Def != null ? structureInstance.Def.border : 0;
            bool onWater = structureInstance.Def != null && structureInstance.Def.onWater;
            Vector2Int s = footprint.Size;
            for (int x = -border; x < s.x + border; x++)
                for (int y = -border; y < s.y + border; y++)
                {
                    if (!footprint.Claims(x, y, border)) continue;
                    var cell = GetCell(new Vector2Int(origin.x + x, origin.y + y));
                    if (cell == null) continue;
                    if (onWater && footprint.Contains(x, y)) cell.beneath = cell.occupant;
                    cell.occupant = structureInstance;
                }
        }

        // Clear the structure's whole claimed territory (footprint grown by its border): what it covered takes
        // its cell back, any other cell is left empty. The border is read from the occupant at origin, so
        // callers still pass only origin + footprint.
        public void Remove(Vector2Int origin, Footprint footprint)
        {
            var occupant = GetCell(origin)?.occupant;
            int border = (occupant != null && occupant.Def != null) ? occupant.Def.border : 0;
            Vector2Int s = footprint.Size;
            for (int x = -border; x < s.x + border; x++)
                for (int y = -border; y < s.y + border; y++)
                {
                    if (!footprint.Claims(x, y, border)) continue;
                    var cell = GetCell(new Vector2Int(origin.x + x, origin.y + y));
                    if (cell == null || cell.occupant != occupant) continue;
                    cell.occupant = cell.beneath;
                    cell.beneath = null;
                }
        }

        // World position of the CENTER of a grid cell. Anchored at the world origin, so it does not
        // depend on which cells exist — the same cell maps to the same world point for the whole game.
        public Vector2 GridToWorld(Vector2Int cell)
        {
            return new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize);
        }

        // Cell containing a world position
        public Vector2Int WorldToGrid(Vector2 worldPos)
        {
            return new Vector2Int(
                Mathf.FloorToInt(worldPos.x / cellSize),
                Mathf.FloorToInt(worldPos.y / cellSize)
            );
        }

        // Origin (bottom-left) cell for a footprint whose bounding box is `size`, centered nearest
        // worldCenter. Inverse of OriginToWorldCenter: the BOX stays centered under the cursor in build
        // mode; the root then sits at OriginToWorldAnchor within it. Box only, whatever the shape inside
        // it — the three world mappings below all read Footprint.Size, never the mask.
        public Vector2Int WorldToOrigin(Vector2 worldCenter, Vector2Int size)
        {
            return new Vector2Int(
                Mathf.RoundToInt(worldCenter.x / cellSize - size.x / 2f),
                Mathf.RoundToInt(worldCenter.y / cellSize - size.y / 2f)
            );
        }

        // World position of the center of a footprint's bounding box `size` anchored at origin. The LOGICAL center:
        // exit directions (Spawner), the territory halo and the cursor mapping read it. The structure's
        // root does not sit here — see OriginToWorldAnchor.
        public Vector2 OriginToWorldCenter(Vector2Int origin, Vector2Int size)
        {
            return new Vector2(
                (origin.x + size.x / 2f) * cellSize,
                (origin.y + size.y / 2f) * cellSize
            );
        }

        // World position of the bottom-center point of a footprint's bounding box `size` anchored at origin. Where a
        // structure's ROOT goes (StructureSystem.AnchorOnFootprint): 2D art is pivoted at its base, so a
        // sprite lands standing on the footprint's bottom edge and rises from there — a facade taller
        // than its footprint overhangs the cells above instead of straddling them.
        public Vector2 OriginToWorldAnchor(Vector2Int origin, Vector2Int size)
        {
            return new Vector2(
                (origin.x + size.x / 2f) * cellSize,
                origin.y * cellSize
            );
        }

        // Cell-coordinate AABB: the min and max EXISTING cell coordinates (both inclusive). Returns false
        // for an empty grid (out params left at zero). This is the raw integer extent — WorldBounds turns
        // it into a world box; callers that work in cell space (the island rise) read it directly, with
        // no float round-trip.
        public bool CellBounds(out Vector2Int min, out Vector2Int max)
        {
            if (cells.Count == 0) { min = max = Vector2Int.zero; return false; }

            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var coord in cells.Keys)
            {
                if (coord.x < minX) minX = coord.x;
                if (coord.y < minY) minY = coord.y;
                if (coord.x > maxX) maxX = coord.x;
                if (coord.y > maxY) maxY = coord.y;
            }

            min = new Vector2Int(minX, minY);
            max = new Vector2Int(maxX, maxY);
            return true;
        }

        // World-space AABB covering every existing cell (outer corners of the min/max cells). Used by the
        // CameraController to clamp panning to the island. Empty grid → a zero-size box at the origin.
        public Bounds WorldBounds()
        {
            if (!CellBounds(out var min, out var max)) return new Bounds(Vector3.zero, Vector3.zero);

            var b = new Bounds();
            b.SetMinMax(
                new Vector3(min.x * cellSize, min.y * cellSize, 0f),
                new Vector3((max.x + 1) * cellSize, (max.y + 1) * cellSize, 0f));
            return b;
        }

        // --- Edge layer (fences on cell boundaries) -----------------------------------------------
        // Parallel to the cell API above, but keyed by Edge instead of Vector2Int. Cells and edges share
        // the same lattice, so no offset bookkeeping — an Edge just names a line between two cells.

        public EdgeInstance GetEdge(Edge edge) => edges.TryGetValue(edge, out var inst) ? inst : null;

        // The two cells an edge borders (some may be off-island / not present in the grid).
        public (Vector2Int a, Vector2Int b) EdgeCells(Edge edge)
        {
            return edge.horizontal
                ? (new Vector2Int(edge.anchor.x, edge.anchor.y), new Vector2Int(edge.anchor.x, edge.anchor.y - 1))
                : (new Vector2Int(edge.anchor.x, edge.anchor.y), new Vector2Int(edge.anchor.x - 1, edge.anchor.y));
        }

        // A fence fits an edge if the edge is free, of a mine too, AND at least one bordering cell is land — this
        // lets the player fence along the shoreline, not just interior boundaries — AND the edge is not inside
        // a structure: both bordering cells held by the same one. A fence may run along a structure's
        // outline or between two different structures, never through one. CanPlace keeps the same rule
        // from the other side, so a structure never goes up over a fence either.
        public bool CanPlaceEdge(Edge edge)
        {
            if (edges.ContainsKey(edge) || mines.ContainsKey(edge)) return false;
            var (a, b) = EdgeCells(edge);
            var cellA = GetCell(a);
            var cellB = GetCell(b);
            if (cellA == null && cellB == null) return false;
            return cellA?.occupant == null || cellA.occupant != cellB?.occupant;
        }

        // A fence stands on one of the four edges that meet at `node`. A site counts: a fence stands from
        // the moment it is paid for (StructureSystem.PlaceEdgeStructure).
        public bool FenceAt(Vector2Int node)
        {
            for (int i = 0; i < 4; i++)
                if (edges.ContainsKey(Edge.AtNode(node, i))) return true;
            return false;
        }

        // `edge` is free and a standing fence meets it at either end — a wall's end, its middle or a corner
        // alike: a fence here would join one. Running alongside a fence with no corner shared is not
        // joining. What the fence ghost clicks on (PlacementVisuals).
        public bool JoinsFence(Edge edge) =>
            !edges.ContainsKey(edge) && (FenceAt(edge.anchor) || FenceAt(edge.End));

        // --- Lattice nodes (cell corners) — what a drawn fence stroke walks along ----------------------
        // Node (x,y) is the corner at world (x*cs, y*cs): the same lattice Edge anchors live on, so the
        // segment between two neighbouring nodes IS an edge (Edge.Between).

        // The node nearest a world position.
        public Vector2Int WorldToNode(Vector2 worldPos)
        {
            return new Vector2Int(
                Mathf.RoundToInt(worldPos.x / cellSize),
                Mathf.RoundToInt(worldPos.y / cellSize)
            );
        }

        public Vector2 NodeToWorld(Vector2Int node) => new Vector2(node.x * cellSize, node.y * cellSize);

        public void PlaceEdge(Edge edge, EdgeInstance instance) => edges[edge] = instance;

        public void RemoveEdge(Edge edge) => edges.Remove(edge);

        // Distance from a world point to an edge's SEGMENT, ends included — not to its endless line, so an
        // edge far along the same line is far. What "how near is the cursor to this edge" means for the
        // fence ghost's hold (EdgeAim) and for picking a fence to sell (PlacementTarget).
        public float DistanceToEdge(Edge edge, Vector2 worldPos)
        {
            Vector2 a = NodeToWorld(edge.anchor);
            Vector2 b = NodeToWorld(edge.End);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(worldPos - a, ab) / ab.sqrMagnitude);
            return (worldPos - (a + t * ab)).magnitude;
        }

        // World midpoint of an edge's line segment — where the fence sprite is centered.
        public Vector2 EdgeToWorld(Edge edge)
        {
            return edge.horizontal
                ? new Vector2((edge.anchor.x + 0.5f) * cellSize, edge.anchor.y * cellSize)
                : new Vector2(edge.anchor.x * cellSize, (edge.anchor.y + 0.5f) * cellSize);
        }

        // The grid edge nearest a world position: find the cell under the point, then pick whichever of
        // its four sides the point is closest to (the side with the smallest perpendicular distance).
        public Edge WorldToEdge(Vector2 worldPos)
        {
            float fx = worldPos.x / cellSize;
            float fy = worldPos.y / cellSize;
            int cx = Mathf.FloorToInt(fx);
            int cy = Mathf.FloorToInt(fy);
            float u = fx - cx;   // 0..1 across the cell, left→right
            float v = fy - cy;   // 0..1 across the cell, bottom→top

            float dBottom = v, dTop = 1f - v, dLeft = u, dRight = 1f - u;
            float min = Mathf.Min(Mathf.Min(dBottom, dTop), Mathf.Min(dLeft, dRight));

            if (min == dBottom) return new Edge(new Vector2Int(cx, cy), true);
            if (min == dTop)    return new Edge(new Vector2Int(cx, cy + 1), true);
            if (min == dLeft)   return new Edge(new Vector2Int(cx, cy), false);
            return new Edge(new Vector2Int(cx + 1, cy), false);
        }

        // --- Mountain sides (mines) -----------------------------------------------------------------
        // On the edges too, but a layer of their own beside the fences: what reads Edges — a wall's ends, a drawn
        // stroke, the sell stroke — means fences alone. The two never share an edge (CanPlaceEdge, CanPlaceMine).

        // The whole placement rule for a mine: it fits there (FitsMine) and its miners could step out right now —
        // a mine put up behind a house would take them in by one half of its door and never let them out.
        public bool CanPlaceMine(MineSpot spot, StructureDef def) => FitsMine(spot, def) && spot.IsClear(this);

        // Whether the mountain itself takes a mine here: a side of it (MineSpot.IsSide), in rock of an allowed
        // terrain, with neither of its edges taken by another mine or a fence. What stands before the door is not
        // asked: a mine of a saved run goes back up whatever has been built there since.
        public bool FitsMine(MineSpot spot, StructureDef def)
        {
            if (!spot.IsSide(this)) return false;
            for (int i = 0; i < MineSpot.Length; i++)
            {
                if (!IsTerrainAllowed(GetCell(spot.Rock(i)).terrain, def.allowedTerrain)) return false;
                if (edges.ContainsKey(spot.EdgeAt(i)) || mines.ContainsKey(spot.EdgeAt(i))) return false;
            }
            return true;
        }

        public void PlaceMine(StructureInstance mine)
        {
            for (int i = 0; i < MineSpot.Length; i++) mines[mine.Spot.EdgeAt(i)] = mine;
        }

        public void RemoveMine(StructureInstance mine)
        {
            for (int i = 0; i < MineSpot.Length; i++) mines.Remove(mine.Spot.EdgeAt(i));
        }

        // The mine the point is on: anywhere on the rock behind its door, not the ground before it — that cell may
        // hold something of its own. On a corner with a mine on either side, the one whose door is nearer. Null on
        // bare rock and everywhere else.
        public StructureInstance MineAt(Vector2 worldPos)
        {
            if (mines.Count == 0) return null;

            Vector2Int cell = WorldToGrid(worldPos);
            StructureInstance best = null;
            float nearest = float.MaxValue;
            for (var side = MineDoor.South; side <= MineDoor.North; side++)
            {
                // The same edge seen from the ground is another side's, so the sides have to agree.
                if (!mines.TryGetValue(new MineSpot(cell, side).EdgeAt(0), out var mine) || mine.Side != side) continue;

                float distance = (mine.Spot.Threshold(this) - worldPos).magnitude;
                if (distance >= nearest) continue;
                best = mine;
                nearest = distance;
            }
            return best;
        }
    }
}
