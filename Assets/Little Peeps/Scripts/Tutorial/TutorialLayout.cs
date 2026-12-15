using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's sums and wording, kept pure so they are tested without a scene: what several copies of a
    // structure cost together, whether the stock covers it, and how a price reads on the goal line.
    // TutorialDirector feeds it the live numbers.
    public static class TutorialLayout
    {
        // Add to `total` what `more` further copies of `def` cost with `standing` of it there already: each at its
        // own, grown price (StructureDef.CostAt). One row for a resource, in ResourceType's order.
        public static void AddPrice(List<ResourceCost> total, StructureDef def, int standing, int more)
        {
            if (def == null || def.cost == null) return;
            for (int i = 0; i < def.cost.Count; i++)
            {
                if (def.cost[i] == null) continue;

                float sum = 0f;
                for (int k = 0; k < more; k++) sum += def.CostAt(i, standing + k);
                if (sum > 0f) Add(total, def.cost[i].resourceType, sum);
            }
        }

        private static void Add(List<ResourceCost> total, ResourceType type, float amount)
        {
            int at = 0;
            while (at < total.Count && total[at].resourceType < type) at++;

            if (at < total.Count && total[at].resourceType == type) total[at].amount += amount;
            else total.Insert(at, new ResourceCost { resourceType = type, amount = amount });
        }

        // Whether what is held covers all that is asked.
        public static bool Covers(IReadOnlyList<ResourceCost> asked, Func<ResourceType, float> held)
        {
            if (asked == null) return true;
            for (int i = 0; i < asked.Count; i++)
                if (asked[i] != null && held(asked[i].resourceType) < asked[i].amount) return false;
            return true;
        }

        // "Food 2/3, Wood 4/4": what is held of each resource asked, up to what is asked, in whole units.
        public static string Amounts(IReadOnlyList<ResourceCost> asked, Func<ResourceType, float> held)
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
