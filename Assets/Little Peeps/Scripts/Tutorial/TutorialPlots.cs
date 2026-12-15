using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's plots: the cells its start island marks for the wheat and for the bamboo (a letter of
    // StartConfigDef.layout, TutorialDef.wheatMark / bambooMark), one to be built on each. How many are still to
    // be built, what they cost together, which cells take them — everything the gathering and the building step
    // ask. Read off the live grid and the run, never saved: a continued run finds its plots as they stand.
    //
    // Every answer is looked up as it is asked for (Look). A field is paid for and placed in the middle of a frame,
    // and the house may ask in that same frame whether the stock still covers the rest
    // (TutorialDirector.HouseLaunches): an answer kept from before would price the field just built once more.
    //
    // Plain, given the grid and the count by whoever owns them (TutorialDirector), so it runs in a test as it is.
    public sealed class TutorialPlots
    {
        private sealed class Bed
        {
            public StructureDef Def;
            public IReadOnlyList<Vector2Int> Marked;
            public Color Tint;
            public readonly List<Vector2Int> Free = new();
            public int Standing = Unread;

            public int Wanted => Marked.Count;
            public int Left => Mathf.Max(0, Wanted - Mathf.Max(0, Standing));
        }

        private const int Unread = -1;

        private readonly List<Bed> beds = new();
        private readonly List<ResourceCost> price = new();
        private readonly Func<IslandGrid> grid;
        private readonly Func<StructureDef, int> countOf;
        private int version;

        public TutorialPlots(Func<IslandGrid> grid, Func<StructureDef, int> countOf)
        {
            this.grid = grid;
            this.countOf = countOf;
        }

        // One more kind of plot: `def` on these cells, marked in this colour.
        public void Add(StructureDef def, IReadOnlyList<Vector2Int> marked, Color tint)
        {
            if (def != null) beds.Add(new Bed { Def = def, Marked = marked, Tint = tint });
        }

        // What is still to be built, priced together: each copy at its own, grown price.
        public IReadOnlyList<ResourceCost> Price
        {
            get
            {
                Look();
                return price;
            }
        }

        // Moves on whenever what stands on the plots has changed, for whoever redraws something then.
        public int Version
        {
            get
            {
                Look();
                return version;
            }
        }

        // Another run: nothing read before holds for it.
        public void Forget()
        {
            foreach (var bed in beds) bed.Standing = Unread;
        }

        // What stands now — and, only when that has changed, what is free and what the rest costs.
        private void Look()
        {
            bool changed = false;
            foreach (var bed in beds)
            {
                int standing = countOf(bed.Def);
                if (standing == bed.Standing) continue;
                bed.Standing = standing;
                changed = true;
            }
            if (!changed) return;

            version++;
            var land = grid();
            price.Clear();
            foreach (var bed in beds)
            {
                bed.Free.Clear();
                foreach (var cell in bed.Marked)
                    if (land != null && land.CanPlace(cell, bed.Def)) bed.Free.Add(cell);
                TutorialLayout.AddPrice(price, bed.Def, bed.Standing, bed.Left);
            }
        }

        public int Wanted(StructureDef def) => Find(def)?.Wanted ?? 0;
        public int Built(StructureDef def) => Find(def) is Bed bed ? bed.Wanted - bed.Left : 0;
        public bool IsLeft(StructureDef def) => Find(def) is Bed bed && bed.Left > 0;

        // Every plot has its structure — a construction site counts as one.
        public bool AllTaken
        {
            get
            {
                Look();
                foreach (var bed in beds)
                    if (bed.Left > 0) return false;
                return true;
            }
        }

        // `def` goes on its own free plots and nowhere else — unless fewer of them are free than are still to be
        // built (an island that is not as it was drawn): then anywhere, so the step can always be finished.
        public bool Allows(StructureDef def, Vector2Int cell) =>
            Find(def) is not Bed bed || bed.Free.Count < bed.Left || bed.Free.Contains(cell);

        // The plot the player is shown now: the first free one of `def`'s. Null when none is.
        public Vector2Int? Next(StructureDef def) => Find(def) is Bed bed && bed.Free.Count > 0 ? bed.Free[0] : null;

        // Where `def`'s plots begin: its first marked cell, built on or not. Null when none is marked.
        public Vector2Int? First(StructureDef def) => Find(def) is Bed bed && bed.Wanted > 0 ? bed.Marked[0] : null;

        // The free plots still to be built on, a block for each kind.
        public List<ZonePreviewOverlay.Block> Marks(float outlineAlpha)
        {
            Look();
            var blocks = new List<ZonePreviewOverlay.Block>();
            foreach (var bed in beds)
            {
                if (bed.Left == 0 || bed.Free.Count == 0) continue;
                var outline = bed.Tint;
                outline.a = outlineAlpha;
                blocks.Add(new ZonePreviewOverlay.Block(new HashSet<Vector2Int>(bed.Free), bed.Tint, outline));
            }
            return blocks;
        }

        private Bed Find(StructureDef def)
        {
            Look();
            foreach (var bed in beds)
                if (ReferenceEquals(bed.Def, def)) return bed;
            return null;
        }
    }
}
