using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's geometry and wording, kept pure so it is tested without a scene: which way the house aims
    // its peep, which cells lie on that line, and how a price reads on the goal line. TutorialDirector feeds it
    // the live island.
    public static class TutorialLayout
    {
        // Of the house's open sides (`exits`, unit directions from its centre `from`), the one with most of
        // `targets` ahead of it: no further than `reach` along it, no further than `corridor` to either side.
        // The first of equals. -1 when there are no exits.
        public static int BestDirection(IReadOnlyList<Vector2> exits, Vector2 from, IReadOnlyList<Vector2> targets,
                                        float reach, float corridor)
        {
            int best = -1, bestCount = -1;
            for (int i = 0; i < exits.Count; i++)
            {
                int count = 0;
                for (int t = 0; t < targets.Count; t++)
                {
                    Vector2 to = targets[t] - from;
                    float along = Vector2.Dot(to, exits[i]);
                    if (along <= 0f || along > reach) continue;

                    float across = Mathf.Abs(to.x * exits[i].y - to.y * exits[i].x);
                    if (across <= corridor) count++;
                }

                if (count > bestCount)
                {
                    best = i;
                    bestCount = count;
                }
            }
            return best;
        }

        // The cells the line from `from` along `dir` (unit length) crosses, nearest first, each once: from
        // `start` to `reach` world units out, tested every quarter of a cell — fine enough that a diagonal
        // does not jump a cell it crosses.
        public static List<Vector2Int> CellsAlong(IslandGrid grid, Vector2 from, Vector2 dir, float start, float reach)
        {
            var cells = new List<Vector2Int>();
            float step = grid.CellSize / 4f;
            for (float t = start; t <= reach; t += step)
            {
                Vector2Int cell = grid.WorldToGrid(from + dir * t);
                if (!cells.Contains(cell)) cells.Add(cell);
            }
            return cells;
        }

        // "Food 2/3, Wood 4/4": what is held of each resource asked, up to what is asked, in whole units.
        public static string Amounts(IReadOnlyList<ResourceCost> asked, System.Func<ResourceType, float> held)
        {
            var text = new StringBuilder();
            if (asked == null) return string.Empty;

            for (int i = 0; i < asked.Count; i++)
            {
                if (asked[i] == null) continue;
                int need = Mathf.CeilToInt(asked[i].amount);
                int have = Mathf.Min(need, Mathf.FloorToInt(held(asked[i].resourceType)));

                if (text.Length > 0) text.Append(", ");
                text.Append(asked[i].resourceType).Append(' ').Append(have).Append('/').Append(need);
            }
            return text.ToString();
        }
    }
}
