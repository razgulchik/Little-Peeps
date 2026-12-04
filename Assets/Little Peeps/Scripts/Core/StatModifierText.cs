using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LittlePeeps
{
    // Turns an authored StatModifier into the line the player reads on a card. GENERATED rather than
    // typed, so a balance pass can never leave a stale label behind: AgeDef.bonusOverride exists for
    // wording one card by hand, and an empty override keeps that card following the data forever.
    //
    // The grammar is deliberately mechanical — "+5% FOOD (FARMER)", not prose. That is the point: it
    // is a always-correct starting line on an 82px card, and the override is where it becomes English.
    //
    // Durations are named as DURATIONS ("REGROW TIME", "SPAWN DELAY"), never as speeds. That is what
    // keeps the sign honest with no inversion anywhere: a modifier scales SECONDS (see the duration
    // note in StatId), so SourceRespawn +20% really is a penalty and "+20% REGROW TIME" says so.
    // Naming one of them "REGROW SPEED" would silently invert the meaning of every sign under it.
    public static class StatModifierText
    {
        // Empty for a modifier that changes nothing (a zero value) — a card shows nothing rather than
        // "+0%", and the AgeDef inspector flags it as the authoring mistake it almost always is.
        public static string Describe(StatModifier m)
        {
            if (Mathf.Approximately(m.value, 0f)) return string.Empty;

            (string text, StatScope spoken) subject = Subject(m);
            string scope = Scope(m, subject.spoken);

            return scope.Length > 0
                ? $"{Magnitude(m)} {subject.text} ({scope})"
                : $"{Magnitude(m)} {subject.text}";
        }

        // One line per modifier, for a card with room for more than one (a perk's description). A
        // modifier that changes nothing is skipped rather than left as a blank line, so an empty result
        // means the whole list changes nothing — the same signal the single form gives. Null-safe.
        public static string Describe(IReadOnlyList<StatModifier> modifiers) =>
            Lines(modifiers?.Count ?? 0, i => Describe(modifiers[i]));

        // A levelled bonus (a perk's) on the card of one level: what that level adds, then — when
        // the run already holds some of it — what it comes to: "+20% TAP RADIUS [TOTAL +40%]". Level 1 is the
        // step alone, since the two are the same number. Square brackets, because the parentheses already
        // belong to the scope. Empty when the level adds nothing to this bonus: the card says what changes.
        public static string Describe(LevelledModifier m, int level)
        {
            string line = Describe(m.With(m.StepAt(level)));
            if (line.Length == 0) return line;

            float total = m.TotalAt(level);
            return Mathf.Approximately(total, m.StepAt(level))
                ? line
                : $"{line} [TOTAL {Magnitude(m.With(total))}]";
        }

        public static string Describe(IReadOnlyList<LevelledModifier> modifiers, int level) =>
            Lines(modifiers?.Count ?? 0, i => Describe(modifiers[i], level));

        private static string Lines(int count, System.Func<int, string> lineAt)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string line = lineAt(i);
                if (line.Length == 0) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(line);
            }
            return sb.ToString();
        }

        private static string Magnitude(StatModifier m) =>
            m.kind == ModifierKind.Percent ? $"{Signed(m.value * 100f)}%" : Signed(m.value);

        // The noun the magnitude applies to, plus the scope dimension that noun already spoke — kept
        // together so the parenthetical below can never repeat it, and so a stat whose subject IS one
        // of its scopes says so in exactly one place.
        private static (string text, StatScope spoken) Subject(StatModifier m) => m.id switch
        {
            StatId.ProductionGlobal => ("ALL PRODUCTION", StatScope.None),

            // The resource is the subject here ("+5% FOOD"), so it is not listed again as a scope.
            StatId.ResourceYield    => (Upper(m.resourceScope.ToString()), StatScope.Resource),

            StatId.UnitSpeed        => ("SPEED", StatScope.None),
            StatId.SpawnerRecharge  => ("SPAWN DELAY", StatScope.None),
            StatId.UnitStamina      => ("STAMINA", StatScope.None),
            StatId.SourceRespawn    => ("REGROW TIME", StatScope.None),
            StatId.HouseCapacity    => ("HOUSE SLOTS", StatScope.None),
            StatId.ForgeHeatPerHit  => ("FORGE HEAT PER HIT", StatScope.None),
            StatId.ForgeMaxHeat     => ("FORGE HEAT CAP", StatScope.None),
            StatId.ForgeCoolingTime => ("FORGE COOLING TIME", StatScope.None),
            StatId.ForgeHotYield    => ("HOT FORGE YIELD", StatScope.None),
            StatId.MarketVisitHits  => ("HITS PER MARKET VISIT", StatScope.None),
            StatId.DenCapacity      => ("ANIMALS PER DEN", StatScope.None),
            StatId.TapRadius        => ("TAP RADIUS", StatScope.None),
            StatId.TapBoostMultiplier => ("TAP BOOST", StatScope.None),
            StatId.CarryCapacity    => ("PEEPS IN HAND", StatScope.None),
            StatId.ShootRadius      => ("SHOOT RADIUS", StatScope.None),

            // The building is the subject ("+1 HOUSE LIMIT"); empty = every limited building.
            StatId.StructureLimit   => (m.structureScope != null
                                            ? Upper(m.structureScope.ShownName) + " LIMIT"
                                            : "BUILD LIMIT", StatScope.Structure),

            // Both scopes are the subject ("+5% FOOD PER MILL"); empty = every building.
            StatId.YieldPerStructure => (Upper(m.resourceScope.ToString()) + " PER "
                                         + (m.structureScope != null ? Upper(m.structureScope.ShownName) : "BUILDING"),
                                         StatScope.Resource | StatScope.Structure),

            // "+0.1 COINS PER HOUSE HIT"; empty = every building.
            StatId.AdditionalResourcePerHit => (Upper(m.resourceScope.ToString()) + " PER "
                                                + (m.structureScope != null ? Upper(m.structureScope.ShownName) : "BUILDING")
                                                + " HIT",
                                                StatScope.Resource | StatScope.Structure),

            // "+1 COINS PER PEEP LEAVING HOUSE"; empty = every building that sends peeps out, i.e. their home.
            StatId.ResourcePerLaunch => (Upper(m.resourceScope.ToString()) + " PER PEEP LEAVING "
                                         + (m.structureScope != null ? Upper(m.structureScope.ShownName) : "HOME"),
                                         StatScope.Resource | StatScope.Structure),

            // "+20% FOOD OFFERING REFUND", "+8 WOOD PER EXPANSION".
            StatId.OfferingRefund    => (Upper(m.resourceScope.ToString()) + " OFFERING REFUND", StatScope.Resource),
            StatId.ExpansionDelivery => (Upper(m.resourceScope.ToString()) + " PER EXPANSION", StatScope.Resource),

            // A stat added to the enum but not named here falls back to its own name. Visibly ugly on
            // the card, which is the right failure: it asks for a name instead of hiding the bonus.
            _                       => (Upper(m.id.ToString()), StatScope.None),
        };

        // Only the dimensions StatMeta declares live for this stat, minus whatever the subject said.
        // Asking the same ScopeOf the runtime asks is what stops the text from advertising a scope
        // RunStats.MakeKey has already zeroed away.
        private static string Scope(StatModifier m, StatScope spoken)
        {
            StatScope mask = StatMeta.ScopeOf(m.id) & ~spoken;
            var parts = new List<string>(3);

            if ((mask & StatScope.Resource) != 0) parts.Add(Upper(m.resourceScope.ToString()));
            // Any profession is the wide default on this axis, exactly as an empty source is below, and is
            // silent for the same reason.
            if ((mask & StatScope.Unit) != 0 && !m.anyProfession) parts.Add(Upper(m.unitScope.ToString()));

            // An unset source means EVERY source (see StatModifier.sourceScope), which is the default
            // and needs no words — naming it would turn the widest bonus into the narrowest-looking one.
            if ((mask & StatScope.Source) != 0 && m.sourceScope != null) parts.Add(Upper(SourceName(m.sourceScope)));
            if ((mask & StatScope.Structure) != 0 && m.structureScope != null) parts.Add(Upper(m.structureScope.ShownName));

            return string.Join(", ", parts);
        }

        // A source has no name for the player, so its id stands in for one; the asset name covers a
        // source whose id was left blank.
        private static string SourceName(ResourceSourceDef def) =>
            !string.IsNullOrEmpty(def.id) ? def.id : def.name;

        private static string Signed(float value) =>
            (value > 0f ? "+" : "") + value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Upper(string value) => value.ToUpperInvariant();
    }
}
