using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // Fills a zone with a biome's content: reservations first, then mountains, a river, and scattered
    // objects, each placed only where the island stays reachable. Ported from island_resources.py
    // (Daniil's prototype); the README's "Biomes and resources" section is the spec.
    //
    // Two rules shape everything here:
    //  - Earlier zones never change. A new zone only adds to its own cells; what it reserves, it reserves
    //    for zones that don't exist yet (gates along the coast, bank cells for bridges).
    //  - Access is checked with the PLANNED bridges counted as walkable: a river may cut land off as long
    //    as a marked crossing would restore it. That is the prototype's rule and a design decision of the
    //    game (2026-09-18). The player builds the bridges (StructureDef.onWater), on any river cell: a
    //    marked one is only where a bridge is sure to help.
    //
    // Content draws from its own rng streams (IslandRng.Derive), never from the shape's, so retrying a
    // zone's content leaves the island's future shapes untouched.
    public static class IslandContent
    {
        private const int Attempts = 32;
        private const int ClearingSize = 3;   // the free block every zone keeps: the shape rule's minimum width
        private const int MinRiver = 4;
        private const int MinMountain = 4;

        // --- Access ----------------------------------------------------------------------------------

        public static HashSet<Vector2Int> CombinedBlocked(IReadOnlyList<IslandSectionContent> contents)
        {
            var result = new HashSet<Vector2Int>();
            foreach (var c in contents) result.UnionWith(c.Blocked());
            return result;
        }

        public static HashSet<Vector2Int> PlannedBridges(IReadOnlyList<IslandSectionContent> contents)
        {
            var result = new HashSet<Vector2Int>();
            foreach (var c in contents) result.UnionWith(c.bridges.Keys);
            return result;
        }

        // Potential connectivity after building the marked bridges, not current access: all walkable
        // land is one piece, and every object can be approached from a walkable cell.
        public static bool AccessOk(HashSet<Vector2Int> land, IReadOnlyList<IslandSectionContent> contents)
        {
            var walkable = new HashSet<Vector2Int>(land);
            walkable.ExceptWith(CombinedBlocked(contents));
            walkable.UnionWith(PlannedBridges(contents));
            if (!IslandShape.Connected(walkable)) return false;

            foreach (var c in contents)
                foreach (var p in c.objects.Keys)
                    if (!HasNeighbourIn(p, walkable)) return false;
            return true;
        }

        private static bool HasNeighbourIn(Vector2Int p, HashSet<Vector2Int> set)
        {
            foreach (var d in IslandShape.Dirs)
                if (set.Contains(p + d)) return true;
            return false;
        }

        private static List<IslandSectionContent> With(IReadOnlyList<IslandSectionContent> previous, IslandSectionContent content)
        {
            var list = new List<IslandSectionContent>(previous.Count + 1);
            list.AddRange(previous);
            list.Add(content);
            return list;
        }

        // --- Geometry helpers -----------------------------------------------------------------------

        // Cells nearest the set's centroid first; ties in CellOrder, so the result is deterministic.
        public static List<Vector2Int> CentreOrder(IReadOnlyCollection<Vector2Int> cells)
        {
            double cx = 0, cy = 0;
            foreach (var c in cells) { cx += c.x; cy += c.y; }
            cx /= cells.Count;
            cy /= cells.Count;

            var list = new List<Vector2Int>(cells);
            list.Sort((a, b) =>
            {
                double da = (a.x - cx) * (a.x - cx) + (a.y - cy) * (a.y - cy);
                double db = (b.x - cx) * (b.x - cx) + (b.y - cy) * (b.y - cy);
                return da != db ? da.CompareTo(db) : IslandShape.CellOrder.Compare(a, b);
            });
            return list;
        }

        // Every placement of `shape` whose cells all lie in the set, nearest the centre first; each entry
        // is the cells the shape covers there. Placements are keyed on the shape's anchor cell (its lowest
        // painted cell) landing on a set cell, so a shape whose box corner is a hole is not skipped.
        public static List<HashSet<Vector2Int>> Fits(HashSet<Vector2Int> cells, Footprint shape)
        {
            var result = new List<HashSet<Vector2Int>>();
            Vector2Int anchor = shape.Anchor;
            foreach (var at in CentreOrder(cells))
            {
                var origin = at - anchor;
                var block = new HashSet<Vector2Int>();
                bool full = true;
                for (int i = 0; i < shape.Size.x && full; i++)
                    for (int j = 0; j < shape.Size.y; j++)
                    {
                        if (!shape.Contains(i, j)) continue;
                        var p = new Vector2Int(origin.x + i, origin.y + j);
                        if (!cells.Contains(p)) { full = false; break; }
                        block.Add(p);
                    }
                if (full) result.Add(block);
            }
            return result;
        }

        // Every size-shaped block whose cells all lie in the set, anchored at its min corner, nearest the
        // centre first.
        public static List<HashSet<Vector2Int>> Rects(HashSet<Vector2Int> cells, Vector2Int size) =>
            Fits(cells, Footprint.Rect(size));

        public static List<HashSet<Vector2Int>> Squares(HashSet<Vector2Int> cells, int size) =>
            Rects(cells, new Vector2Int(size, size));

        // --- Reservations ----------------------------------------------------------------------------

        // Any future join of three or more edges must contain at least one accessible land cell: along
        // every stretch of coast, of each pair of neighbouring coast cells at least one stays free. Gaps
        // are reserved now rather than clearing resources retroactively when the island grows.
        public static void ReserveFutureGates(IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land)
        {
            var oldWalk = new HashSet<Vector2Int>(land);
            oldWalk.ExceptWith(content.land);
            oldWalk.ExceptWith(CombinedBlocked(previous));
            oldWalk.UnionWith(PlannedBridges(previous));

            var sortedLand = IslandShape.Sorted(land);
            foreach (var d in IslandShape.Dirs)
            {
                var lines = new Dictionary<int, List<int>>();
                foreach (var p in sortedLand)
                {
                    if (land.Contains(p + d)) continue;
                    int line = d.x != 0 ? p.x : p.y;
                    int value = d.x != 0 ? p.y : p.x;
                    if (!lines.TryGetValue(line, out var values)) lines[line] = values = new List<int>();
                    values.Add(value);
                }
                foreach (var kv in lines)
                {
                    int line = kv.Key;
                    foreach (var (start, end) in IslandShape.Runs(kv.Value))
                        for (int value = start; value < end; value++)
                        {
                            var a = d.x != 0 ? new Vector2Int(line, value) : new Vector2Int(value, line);
                            var b = d.x != 0 ? new Vector2Int(line, value + 1) : new Vector2Int(value + 1, line);
                            if (IsGate(a, content, oldWalk) || IsGate(b, content, oldWalk)) continue;
                            if (content.land.Contains(a) && !content.Built(a)) content.reserved.Add(a);
                            else if (content.land.Contains(b) && !content.Built(b)) content.reserved.Add(b);
                        }
                }
            }
        }

        private static bool IsGate(Vector2Int p, IslandSectionContent content, HashSet<Vector2Int> oldWalk) =>
            oldWalk.Contains(p) || (content.reserved.Contains(p) && !content.Built(p));

        // --- Pier ------------------------------------------------------------------------------------

        // The sea the pier looks out on, as row → the pier's eastmost cell in that row: everything east
        // of it in that row, to the horizon, stays water for the whole run. IslandGenerator.Propose
        // throws away any zone that puts land there, itself or through a filled bay. To the horizon, not
        // a few cells: a short lane could be walled off past its end and closed into a lake, while land
        // flanking the open lane is held off by the shape rules themselves — a bay narrower than minBay,
        // or deeper than its width allows, is filled, and the fill lands in the lane.
        public static Dictionary<int, int> PierLane(IEnumerable<IslandSectionContent> contents)
        {
            var lane = new Dictionary<int, int>();
            foreach (var c in contents) AddToLane(lane, c.pier);
            return lane;
        }

        private static void AddToLane(Dictionary<int, int> lane, IEnumerable<Vector2Int> pier)
        {
            foreach (var p in pier)
                lane[p.y] = lane.TryGetValue(p.y, out int edge) ? Math.Max(edge, p.x) : p.x;
        }

        public static bool InLane(Dictionary<int, int> lane, Vector2Int p) =>
            lane.TryGetValue(p.y, out int edge) && p.x > edge;

        public static bool CrossesLane(Dictionary<int, int> lane, IEnumerable<Vector2Int> cells)
        {
            if (lane.Count == 0) return false;
            foreach (var p in cells) if (InLane(lane, p)) return true;
            return false;
        }

        // Where the pier goes: on the east coast, each of its rows looking out on open sea — no land, old
        // or new, anywhere east of it in that row. Rightmost column first, lowest first within it (the
        // island's bottom-right, where the pier has always stood), skipping cells already reserved (the
        // clearing, the house and its ring, the join to older land). The east coast always has room in
        // principle — the shape rules make every column run at least minWidth long, and the rightmost
        // column's runs all face open sea — so null means this attempt's reservations took it.
        public static HashSet<Vector2Int> PierSlot(HashSet<Vector2Int> section, HashSet<Vector2Int> land, HashSet<Vector2Int> reserved, Footprint pier, out Vector2Int origin)
        {
            var order = new List<Vector2Int>(section);
            order.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : a.y.CompareTo(b.y));
            var anchor = pier.Anchor;
            var lane = new Dictionary<int, int>();

            foreach (var at in order)
            {
                origin = at - anchor;
                var block = new HashSet<Vector2Int>();
                bool free = true;
                for (int i = 0; i < pier.Size.x && free; i++)
                    for (int j = 0; j < pier.Size.y; j++)
                    {
                        if (!pier.Contains(i, j)) continue;
                        var p = new Vector2Int(origin.x + i, origin.y + j);
                        if (!section.Contains(p) || reserved.Contains(p)) { free = false; break; }
                        block.Add(p);
                    }
                if (!free) continue;

                lane.Clear();
                AddToLane(lane, block);
                if (!CrossesLane(lane, land)) return block;
            }
            origin = default;
            return null;
        }

        // --- Start extras ----------------------------------------------------------------------------

        // Where an extra start structure (a meta perk's tent) may go, best first. On land nothing has reserved,
        // beside the pier — or the house, on a start without one: one free cell between them, else two, else as
        // few as there can be; touching comes last. Of equals the one with the fewest land sides, so it stands on
        // the shore and leaves the middle to the player, who cannot move it.
        public static List<HashSet<Vector2Int>> ExtraSlots(IslandSectionContent content, Footprint shape)
        {
            var free = new HashSet<Vector2Int>(content.land);
            free.ExceptWith(content.reserved);
            var beside = content.pier.Count > 0 ? content.pier : content.house;

            var fits = Fits(free, shape);
            var keyed = new List<(int gap, int sides, int order, HashSet<Vector2Int> cells)>(fits.Count);
            for (int i = 0; i < fits.Count; i++)
            {
                int gap = Gap(fits[i], beside);
                keyed.Add((gap > 0 ? gap : int.MaxValue, SideCells(fits[i], content.land).Count, i, fits[i]));
            }
            keyed.Sort((a, b) => a.gap != b.gap ? a.gap.CompareTo(b.gap)
                               : a.sides != b.sides ? a.sides.CompareTo(b.sides)
                               : a.order.CompareTo(b.order));

            var result = new List<HashSet<Vector2Int>>(keyed.Count);
            foreach (var slot in keyed) result.Add(slot.cells);
            return result;
        }

        // Put every extra on its best slot that keeps the island whole and can be walked out of, and keep its
        // sides clear of natural features. False when one finds none.
        private static bool PlaceExtras(IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land)
        {
            foreach (var shape in content.extraFootprints)
                if (!PlaceExtra(content, previous, land, shape)) return false;
            return true;
        }

        private static bool PlaceExtra(IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land, Footprint shape)
        {
            foreach (var cells in ExtraSlots(content, shape))
            {
                content.extras.UnionWith(cells);
                var sides = SideCells(cells, content.land);
                var contents = With(previous, content);
                if (!sides.IsSubsetOf(CombinedBlocked(contents)) && AccessOk(land, contents))
                {
                    content.extraOrigins.Add(IslandShape.Bounds(cells).Min);
                    content.reserved.UnionWith(cells);
                    content.reserved.UnionWith(sides);
                    return true;
                }
                content.extras.ExceptWith(cells);
            }
            return false;
        }

        // The cells of `land` that share an edge with `cells`.
        private static HashSet<Vector2Int> SideCells(HashSet<Vector2Int> cells, HashSet<Vector2Int> land)
        {
            var result = new HashSet<Vector2Int>();
            foreach (var p in cells)
                foreach (var d in IslandShape.Dirs)
                    if (land.Contains(p + d) && !cells.Contains(p + d)) result.Add(p + d);
            return result;
        }

        // How many free cells lie between two sets of cells, diagonals counted as steps: 0 when they touch.
        private static int Gap(HashSet<Vector2Int> a, HashSet<Vector2Int> b)
        {
            int steps = int.MaxValue;
            foreach (var p in a)
                foreach (var q in b)
                    steps = Math.Min(steps, Math.Max(Math.Abs(p.x - q.x), Math.Abs(p.y - q.y)));
            return steps - 1;
        }

        // --- Features --------------------------------------------------------------------------------

        // Straight interior river cells whose two banks are clear land: where a bridge could go.
        public static Dictionary<Vector2Int, (Vector2Int a, Vector2Int b)> RiverBanks(IReadOnlyList<Vector2Int> path, HashSet<Vector2Int> land, HashSet<Vector2Int> blocked)
        {
            var result = new Dictionary<Vector2Int, (Vector2Int, Vector2Int)>();
            for (int i = 1; i + 1 < path.Count; i++)
            {
                var p = path[i];
                var before = path[i - 1];
                var after = path[i + 1];
                Vector2Int a, b;
                if (before.x == p.x && after.x == p.x)      { a = new Vector2Int(p.x - 1, p.y); b = new Vector2Int(p.x + 1, p.y); }
                else if (before.y == p.y && after.y == p.y) { a = new Vector2Int(p.x, p.y - 1); b = new Vector2Int(p.x, p.y + 1); }
                else continue;
                if (land.Contains(a) && land.Contains(b) && !blocked.Contains(a) && !blocked.Contains(b))
                    result[p] = (a, b);
            }
            return result;
        }

        // One compact patch of 2×2 blocks, with two approach cells reserved for a future mine. Skipped
        // when the cap can't hold a patch.
        //
        // The prototype grew the patch cell by cell and threw away any result with a one-cell-wide part.
        // On our zones that rejected almost every try: after the clearing, the join and the coastal gates
        // are reserved, the free land is small and fragmented, and a cell-wise walk through it is thin
        // more often than not — only one desert zone in five got mountains. Growing by whole 2×2 blocks
        // makes every row and column run at least two wide BY CONSTRUCTION, so nothing has to be
        // rejected for thinness; the patch just stops when no block fits.
        public static void AddMountains(IslandRng rng, IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land, int cap)
        {
            if (cap < MinMountain) return;
            var available = new HashSet<Vector2Int>(content.land);
            available.ExceptWith(content.reserved);

            var blocks = Squares(available, 2);           // every 2×2 that fits the free land, centre first
            var seeds = new List<HashSet<Vector2Int>>(blocks);
            rng.Shuffle(seeds);
            int tries = Math.Min(seeds.Count, 48);
            var ranked = new List<HashSet<Vector2Int>>();
            var weights = new List<double>();
            for (int s = 0; s < tries; s++)
            {
                var patch = new HashSet<Vector2Int>(seeds[s]);
                int target = rng.Range(Math.Max(MinMountain, cap * 2 / 3), cap);
                while (patch.Count < target)
                {
                    // Blocks that would extend the patch and stay attached to it: overlapping it, or
                    // touching it side-on. Weighted towards the ones that share the most with it, for
                    // compact clusters rather than chains.
                    ranked.Clear();
                    weights.Clear();
                    foreach (var block in blocks)
                    {
                        int touching = 0, added = 0;
                        foreach (var p in block)
                        {
                            if (patch.Contains(p)) { touching++; continue; }
                            added++;
                            foreach (var d in IslandShape.Dirs) if (patch.Contains(p + d)) { touching++; break; }
                        }
                        if (added == 0 || touching == 0 || patch.Count + added > cap) continue;   // must grow, stay attached, stay in budget
                        ranked.Add(block);
                        weights.Add(1 + 5 * touching);
                    }
                    if (ranked.Count == 0) break;
                    patch.UnionWith(rng.WeightedChoice(ranked, weights));
                }

                content.mountains.UnionWith(patch);
                if (!AccessOk(land, With(previous, content)))
                {
                    content.mountains.Clear();
                    continue;
                }

                var blocked = content.Blocked();
                var approaches = new HashSet<Vector2Int>();
                foreach (var p in patch)
                    foreach (var d in IslandShape.Dirs)
                    {
                        var q = p + d;
                        if (content.land.Contains(q) && !blocked.Contains(q)) approaches.Add(q);
                    }
                if (approaches.Count == 0)
                {
                    content.mountains.Clear();
                    continue;
                }
                var ordered = CentreOrder(approaches);
                for (int i = 0; i < Math.Min(2, ordered.Count); i++) content.mineAccess.Add(ordered[i]);
                content.reserved.UnionWith(content.mineAccess);
                return;
            }
        }

        // A one-cell-wide self-avoiding path with a bias to run straight, kept clear of older rivers,
        // with underground endpoints (both ends inside the land — the sea never has to be reachable, so
        // a later zone can't bury an outlet). Marks the bridge candidates that keep access whole, and
        // a bank cell for a future mill.
        public static void AddRiver(IslandRng rng, IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land, int cap)
        {
            if (cap < MinRiver || rng.NextDouble() > content.biome.riverChance) return;

            var oldRivers = new HashSet<Vector2Int>();
            foreach (var c in previous) oldRivers.UnionWith(c.river);

            var available = new HashSet<Vector2Int>();
            foreach (var p in content.land)
            {
                if (content.reserved.Contains(p) || content.mountains.Contains(p)) continue;
                if (HasNeighbourIn(p, oldRivers)) continue;
                available.Add(p);
            }
            if (available.Count < MinRiver) return;

            var sortedAvailable = IslandShape.Sorted(available);
            var choices = new List<Vector2Int>(4);
            var weights = new List<double>(4);
            for (int attempt = 0; attempt < 100; attempt++)
            {
                int target = rng.Range(MinRiver, cap);
                var path = new List<Vector2Int> { rng.Choice(sortedAvailable) };
                var onPath = new HashSet<Vector2Int> { path[0] };
                while (path.Count < target)
                {
                    var last = path[path.Count - 1];
                    choices.Clear();
                    weights.Clear();
                    foreach (var d in IslandShape.Dirs)
                    {
                        var p = last + d;
                        if (!available.Contains(p) || onPath.Contains(p)) continue;
                        int touching = 0;
                        foreach (var e in IslandShape.Dirs) if (onPath.Contains(p + e)) touching++;
                        if (touching != 1) continue;   // no nonconsecutive contact with itself
                        bool straight = path.Count > 1 && d == last - path[path.Count - 2];
                        choices.Add(p);
                        weights.Add(straight ? 3 : 1);
                    }
                    if (choices.Count == 0) break;
                    var next = rng.WeightedChoice(choices, weights);
                    path.Add(next);
                    onPath.Add(next);
                }
                if (path.Count < MinRiver) continue;

                content.river.AddRange(path);
                var blocked = CombinedBlocked(With(previous, content));
                // Only bank sites inside the new zone: expansion must not alter old content.
                var bankOptions = new Dictionary<Vector2Int, (Vector2Int a, Vector2Int b)>();
                foreach (var kv in RiverBanks(path, land, blocked))
                    if (content.land.Contains(kv.Value.a) && content.land.Contains(kv.Value.b)) bankOptions[kv.Key] = kv.Value;
                if (bankOptions.Count == 0)
                {
                    content.river.Clear();
                    continue;
                }

                foreach (var kv in bankOptions) content.bridges[kv.Key] = kv.Value;
                if (!AccessOk(land, With(previous, content)))
                {
                    content.river.Clear();
                    content.bridges.Clear();
                    continue;
                }

                // Keep one optional crossing, or the minimum sampled set needed for connectivity.
                foreach (var p in IslandShape.Sorted(bankOptions.Keys))
                {
                    if (content.bridges.Count == 1) break;
                    var banks = content.bridges[p];
                    content.bridges.Remove(p);
                    if (!AccessOk(land, With(previous, content))) content.bridges[p] = banks;
                }

                var millOptions = new HashSet<Vector2Int>();
                foreach (var kv in bankOptions)
                    if (!content.bridges.ContainsKey(kv.Key)) { millOptions.Add(kv.Value.a); millOptions.Add(kv.Value.b); }
                if (millOptions.Count == 0)
                {
                    content.river.Clear();
                    content.bridges.Clear();
                    continue;
                }
                content.millAccess.Add(rng.Choice(IslandShape.Sorted(millOptions)));
                content.reserved.UnionWith(content.millAccess);
                foreach (var banks in content.bridges.Values) { content.reserved.Add(banks.a); content.reserved.Add(banks.b); }
                return;
            }
        }

        // Put one object of `rule` on a free cell that keeps access whole: near its own kind when
        // clustered, away from it otherwise. False when no cell works.
        public static bool PlaceObject(IslandRng rng, IslandObjectRule rule, IslandSectionContent content, IReadOnlyList<IslandSectionContent> previous, HashSet<Vector2Int> land)
        {
            var free = new HashSet<Vector2Int>(content.land);
            free.ExceptWith(content.reserved);
            free.ExceptWith(content.Blocked());
            var available = IslandShape.Sorted(free);
            rng.Shuffle(available);

            var peers = new List<Vector2Int>();
            foreach (var kv in content.objects) if (kv.Value == rule) peers.Add(kv.Key);
            if (peers.Count > 0)
            {
                // Stable sort by distance to the nearest peer, so equal distances keep the shuffled order.
                var keyed = new List<(int dist, int order, Vector2Int cell)>(available.Count);
                for (int i = 0; i < available.Count; i++)
                {
                    int best = int.MaxValue;
                    foreach (var q in peers) best = Math.Min(best, Math.Abs(available[i].x - q.x) + Math.Abs(available[i].y - q.y));
                    keyed.Add((rule.clustered ? best : -best, i, available[i]));
                }
                keyed.Sort((a, b) => a.dist != b.dist ? a.dist.CompareTo(b.dist) : a.order.CompareTo(b.order));
                for (int i = 0; i < keyed.Count; i++) available[i] = keyed[i].cell;
            }

            foreach (var p in available)
            {
                content.objects[p] = rule;
                if (AccessOk(land, With(previous, content))) return true;
                content.objects.Remove(p);
            }
            return false;
        }

        // The kinds to place in a zone with an object budget of `cap`: what each fired rule asks for,
        // then a weighted fill up to a target inside the budget. `guaranteed` collects each fired rule's
        // minimum, for the check after placement.
        public static List<IslandObjectRule> Recipe(IslandRng rng, IslandBiome biome, int cap, Dictionary<IslandObjectRule, int> guaranteed)
        {
            var kinds = new List<IslandObjectRule>();
            if (cap <= 0) return kinds;
            int target = rng.Range(Math.Max(1, cap * 2 / 3), cap);

            foreach (var rule in biome.objects)
            {
                if (rule.maxCount <= 0 || rng.NextDouble() >= rule.chance) continue;
                int count = rng.Range(rule.minCount, rule.maxCount);
                for (int i = 0; i < count; i++) kinds.Add(rule);
                guaranteed[rule] = rule.minCount;
            }

            var fillers = new List<IslandObjectRule>();
            var weights = new List<double>();
            foreach (var rule in biome.objects)
                if (rule.weight > 0f) { fillers.Add(rule); weights.Add(rule.weight); }
            if (fillers.Count > 0)
                while (kinds.Count < target) kinds.Add(rng.WeightedChoice(fillers, weights));

            // Over-asking is an authoring error; the budget is the rule that wins.
            if (kinds.Count > cap) kinds.RemoveRange(cap, kinds.Count - cap);
            return kinds;
        }

        // --- Populate --------------------------------------------------------------------------------

        // Fill `section` (zone number `index` of the island seeded `seed`) with `biome`'s content, given
        // the content of every earlier zone. A non-empty `house` marks the starting zone: that footprint is
        // reserved in the clearing and the zone is regenerated until every fired rule's minimum is met.
        // A non-empty `pier` is given a slot on the zone's east coast (PierSlot) before anything natural
        // is placed, and each of `extras` one beside it (ExtraSlots). Null when no attempt produced a valid
        // zone — the caller decides what to do about it.
        public static IslandSectionContent Populate(int seed, int index, IslandBiome biome, IReadOnlyCollection<Vector2Int> section, IReadOnlyList<IslandSectionContent> previous, Footprint house = default, Footprint pier = default, IReadOnlyList<Footprint> extras = null)
        {
            if (biome == null) throw new ArgumentNullException(nameof(biome));
            biome.Validate();

            var sectionCells = new HashSet<Vector2Int>(section);
            var land = new HashSet<Vector2Int>(sectionCells);
            foreach (var c in previous) land.UnionWith(c.land);
            var oldLand = new HashSet<Vector2Int>(land);
            oldLand.ExceptWith(sectionCells);

            var clearings = Squares(sectionCells, ClearingSize);
            if (clearings.Count == 0)
            {
                Debug.LogError($"IslandContent: zone {index} has no {ClearingSize}×{ClearingSize} clearing; it cannot be populated without changing its shape.");
                return null;
            }

            var guaranteed = new Dictionary<IslandObjectRule, int>();
            var placed = new Dictionary<IslandObjectRule, int>();
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var rng = IslandRng.Derive(seed, (ulong)index, IslandRng.Hash(biome.id), (ulong)attempt);
                var content = new IslandSectionContent(biome, sectionCells, house, pier, extras);
                content.clearing.UnionWith(clearings[attempt % clearings.Count]);
                content.reserved.UnionWith(content.clearing);

                // Preserve every boundary cell that connects this zone to older land.
                foreach (var p in sectionCells)
                    if (HasNeighbourIn(p, oldLand)) content.reserved.Add(p);

                if (content.Starting)
                {
                    var options = Fits(content.clearing, house);
                    if (options.Count == 0)
                    {
                        Debug.LogError($"IslandContent: a {house} house does not fit the {ClearingSize}×{ClearingSize} clearing.");
                        return null;
                    }
                    var footprint = options[attempt % options.Count];
                    content.house.UnionWith(footprint);
                    content.houseOrigin = IslandShape.Bounds(footprint).Min;
                    content.reserved.UnionWith(footprint);
                    // The ring around the house, diagonals included, so its border stays clear too.
                    foreach (var p in footprint)
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                var q = new Vector2Int(p.x + dx, p.y + dy);
                                if (sectionCells.Contains(q)) content.reserved.Add(q);
                            }
                }

                // After the house, so the house keeps its pick of the clearing; the pier's own slot is
                // the whole coast to choose from.
                if (pier.CellCount > 0)
                {
                    var slot = PierSlot(sectionCells, land, content.reserved, pier, out var pierOrigin);
                    if (slot == null) continue;
                    content.pier.UnionWith(slot);
                    content.pierOrigin = pierOrigin;
                    content.reserved.UnionWith(slot);
                }

                // After the pier, which they stand beside.
                if (!PlaceExtras(content, previous, land)) continue;

                ReserveFutureGates(content, previous, land);
                if (!AccessOk(land, With(previous, content))) continue;

                biome.Budgets(sectionCells.Count, out int mountainCap, out int riverCap, out int objectCap);
                AddMountains(rng, content, previous, land, mountainCap);
                AddRiver(rng, content, previous, land, riverCap);

                guaranteed.Clear();
                placed.Clear();
                foreach (var rule in Recipe(rng, biome, objectCap, guaranteed))
                    if (PlaceObject(rng, rule, content, previous, land))
                        placed[rule] = placed.TryGetValue(rule, out int n) ? n + 1 : 1;

                bool short_ = false;
                foreach (var kv in guaranteed)
                    if (!placed.TryGetValue(kv.Key, out int n) || n < kv.Value) { short_ = true; break; }
                if (short_) continue;

                return content;
            }
            return null;
        }

        // --- A start drawn by hand -------------------------------------------------------------------

        // The starting zone as `layout` draws it: the house, the pier and the objects where they stand on it, and
        // the extras put beside the pier as in a generated start, on open land only — a marked cell stays free.
        // Nothing is rolled. Every cell left over is reserved, so whatever grows later finds it kept open. Null,
        // with the reason, when the drawing breaks a rule a generated start keeps: the structures' footprints,
        // open sea in front of the pier, every cell within reach.
        public static IslandSectionContent FromLayout(IslandLayout layout, IslandBiome biome, Footprint house, Footprint pier,
                                                      IReadOnlyList<Footprint> extras, out string problem)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (biome == null) throw new ArgumentNullException(nameof(biome));
            biome.Validate();

            var content = new IslandSectionContent(biome, layout.Land, house, pier, extras);
            var alone = new List<IslandSectionContent> { content };

            if (!Stand(layout.HouseCells, house, content.house, out content.houseOrigin))
            {
                problem = $"the house's cells (H) are not a {house} house";
                return null;
            }
            if (!Stand(layout.PierCells, pier, content.pier, out content.pierOrigin))
            {
                problem = $"the pier's cells (P) are not a {pier} pier";
                return null;
            }
            if (CrossesLane(PierLane(alone), content.land))
            {
                problem = "there is land east of the pier: it has to look out on open sea";
                return null;
            }

            foreach (var kv in layout.Objects)
            {
                var rule = biome.objects.Find(r => ReferenceEquals(r.def, kv.Value));
                if (rule == null)
                {
                    problem = $"it grows '{kv.Value.name}', which is not among the objects of the biome '{biome.id}'";
                    return null;
                }
                content.objects[kv.Key] = rule;
            }

            // The extras are offered the open land alone (ExtraSlots takes what is not reserved).
            content.reserved.UnionWith(content.land);
            content.reserved.ExceptWith(layout.OpenCells);
            if (!PlaceExtras(content, Array.Empty<IslandSectionContent>(), content.land))
            {
                problem = "there is no room on it for the run's extra start structures";
                return null;
            }

            content.reserved.UnionWith(content.land);
            content.reserved.ExceptWith(content.Natural());

            if (!AccessOk(content.land, alone))
            {
                problem = "what stands on it shuts some of its land off";
                return null;
            }
            problem = null;
            return content;
        }

        // The drawn cells as the structure standing on them: false unless they are exactly its footprint. A
        // structure the start does not have (an empty footprint) stands nowhere, whatever is drawn.
        private static bool Stand(IReadOnlyList<Vector2Int> cells, Footprint shape, HashSet<Vector2Int> into, out Vector2Int origin)
        {
            origin = default;
            if (shape.CellCount == 0) return true;
            if (cells.Count != shape.CellCount) return false;

            into.UnionWith(cells);
            origin = IslandShape.Bounds(into).Min;
            foreach (var cell in cells)
                if (!shape.Contains(cell - origin)) return false;
            return true;
        }

        // --- Validation (tests and the seed sweep; nothing in play calls this) ----------------------

        public static void Validate(IslandSectionContent c)
        {
            var biome = c.biome;
            biome.Budgets(c.land.Count, out int mountainCap, out int riverCap, out int objectCap);
            Check(c.mountains.Count <= mountainCap && c.river.Count <= riverCap && c.objects.Count <= objectCap, "budget exceeded");
            Check(c.OpenCells * 100 >= c.land.Count * biome.openPercent, "open land below the biome's minimum");

            var natural = c.Natural();
            Check(natural.IsSubsetOf(c.land) && c.reserved.IsSubsetOf(c.land) && c.house.IsSubsetOf(c.reserved) && c.pier.IsSubsetOf(c.reserved), "content outside the zone");
            Check(!natural.Overlaps(c.reserved), "natural feature on a reserved cell");
            Check(natural.Count == c.mountains.Count + c.river.Count + c.objects.Count, "features overlap");
            foreach (var rule in c.objects.Values) Check(biome.objects.Contains(rule), "object of a rule the biome does not have");

            Check(c.mountains.Count == 0 || (biome.mountainPercent > 0 && IslandShape.Connected(c.mountains) && !IslandShape.NarrowLand(c.mountains, 2)),
                  "mountains must be one thick patch in a biome that allows them");

            if (c.river.Count > 0)
            {
                Check(c.river.Count >= MinRiver && new HashSet<Vector2Int>(c.river).Count == c.river.Count, "river too short or self-overlapping");
                var onPath = new HashSet<Vector2Int>(c.river);
                for (int i = 0; i < c.river.Count; i++)
                {
                    var p = c.river[i];
                    int touching = 0;
                    foreach (var d in IslandShape.Dirs) if (onPath.Contains(p + d)) touching++;
                    int expected = (i > 0 ? 1 : 0) + (i + 1 < c.river.Count ? 1 : 0);
                    Check(touching == expected, "river touches itself");
                }
                Check(c.bridges.Count > 0 && c.millAccess.Count > 0, "a river needs a bridge site and a mill bank");
                var banks = RiverBanks(c.river, c.land, c.Blocked());
                foreach (var kv in c.bridges)
                    Check(banks.TryGetValue(kv.Key, out var b) && b == kv.Value, "bridge site is not a clear straight river cell");
            }

            Check(c.mineAccess.IsSubsetOf(c.reserved) && c.millAccess.IsSubsetOf(c.reserved), "approach cells must be reserved");
            foreach (var p in c.mineAccess) Check(HasNeighbourIn(p, c.mountains), "mine approach not beside the mountains");

            if (c.Starting)
            {
                Check(c.house.Count == c.houseFootprint.CellCount, "house footprint incomplete");
                foreach (var rule in biome.objects)
                {
                    if (rule.chance < 1f || rule.maxCount <= 0) continue;
                    int n = 0;
                    foreach (var r in c.objects.Values) if (r == rule) n++;
                    Check(n >= rule.minCount, "a guaranteed object kind is short");
                }
            }

            if (c.pierFootprint.CellCount > 0)
            {
                Check(c.pier.Count == c.pierFootprint.CellCount && c.pier.Contains(c.pierOrigin + c.pierFootprint.Anchor), "pier footprint incomplete");
                Check(!c.pier.Overlaps(c.house), "pier on the house");
            }
            else Check(c.pier.Count == 0, "a pier in a zone that was not given one");

            int extraCells = 0;
            foreach (var shape in c.extraFootprints) extraCells += shape.CellCount;
            Check(c.extraOrigins.Count == c.extraFootprints.Count && c.extras.Count == extraCells, "a start extra is missing or incomplete");
            Check(c.extras.IsSubsetOf(c.land) && c.extras.IsSubsetOf(c.reserved), "a start extra on a cell not kept for it");
            Check(!c.extras.Overlaps(c.house) && !c.extras.Overlaps(c.pier), "a start extra on the house or the pier");
        }

        // Every zone against its section, and the island as a whole: access with planned bridges, rivers
        // of different zones never touching, and open sea in front of the pier.
        public static void ValidateAll(IReadOnlyList<IslandSection> sections)
        {
            var land = new HashSet<Vector2Int>();
            var contents = new List<IslandSectionContent>();
            foreach (var s in sections)
            {
                land.UnionWith(s.Cells);
                if (s.Content == null) continue;
                Check(s.Content.land.SetEquals(s.Cells), $"zone {s.Index}: content land differs from the section");
                Validate(s.Content);
                contents.Add(s.Content);
            }
            Check(AccessOk(land, contents), "island access broken");
            Check(!CrossesLane(PierLane(contents), land), "land in front of the pier");
            for (int i = 0; i < contents.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    var older = new HashSet<Vector2Int>(contents[j].river);
                    foreach (var p in contents[i].river)
                        Check(!HasNeighbourIn(p, older), "rivers of two zones touch");
                }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("IslandContent: " + message);
        }
    }
}
