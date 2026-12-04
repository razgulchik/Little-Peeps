using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LittlePeeps.EditorTools
{
    // Inspector for one StatModifier, and for one LevelledModifier — the same stat and scopes with a step
    // per level (perk or meta upgrade) in place of the single value. The two share their field names, so
    // everything below but the value rows is one drawing.
    //
    // The problem it solves: a modifier's six fields are never all meaningful at once. Which scope
    // dimensions a stat actually uses is declared in StatMeta.ScopeOf, and RunStats.MakeKey silently
    // zeroes every other one before the value is ever read. The default inspector drew all six
    // regardless, so an author could set a Resource on SourceRespawn and never learn it was thrown
    // away -- three of the ten modifiers authored so far carry exactly that kind of dead value.
    //
    // This drawer asks the SAME StatMeta.ScopeOf the runtime asks. It deliberately keeps no private
    // table of "which fields matter", so what is editable here is by construction what the game
    // reads: add a stat or change its scope mask and the inspector follows, with no second place to
    // update and nothing that can drift.
    [CustomPropertyDrawer(typeof(StatModifier))]
    [CustomPropertyDrawer(typeof(LevelledModifier))]
    public class StatModifierDrawer : PropertyDrawer
    {
        // One entry per line the drawer puts on screen. Height measurement and drawing walk this same
        // list, which is what stops a conditional row from desynchronising the two.
        private enum Row { Stat, Hint, Unit, Resource, ResourceFromSource, Source, Structure, Kind, Value, Steps, NoEffect, Junk }

        private static readonly StatId[] AllIds = (StatId[])System.Enum.GetValues(typeof(StatId));
        private static readonly ResourceType[] AllRes =
            (ResourceType[])System.Enum.GetValues(typeof(ResourceType));

        private static float Line => EditorGUIUtility.singleLineHeight;
        private static float Gap => EditorGUIUtility.standardVerticalSpacing;
        private static float Box => EditorGUIUtility.singleLineHeight * 2f;

        // The struct's fields, resolved once per pass. Invalid if this drawer is ever pointed at
        // something that only looks like a StatModifier -- see the guard in OnGUI. Exactly one of value
        // (StatModifier) and steps (LevelledModifier) is there.
        private readonly struct Fields
        {
            public readonly SerializedProperty id, unit, anyUnit, res, src, st, kind, value, steps;

            public Fields(SerializedProperty p)
            {
                id = p.FindPropertyRelative("id");
                unit = p.FindPropertyRelative("unitScope");
                anyUnit = p.FindPropertyRelative("anyProfession");
                res = p.FindPropertyRelative("resourceScope");
                src = p.FindPropertyRelative("sourceScope");
                st = p.FindPropertyRelative("structureScope");
                kind = p.FindPropertyRelative("kind");
                value = p.FindPropertyRelative("value");
                steps = p.FindPropertyRelative("steps");
            }

            public bool Valid => id != null && unit != null && anyUnit != null && res != null
                              && src != null && st != null && kind != null && (value != null || steps != null);

            public bool Percent => kind.enumValueIndex == (int)ModifierKind.Percent;

            // Every value the modifier carries: its one value, or each level's step.
            public IEnumerable<float> Values
            {
                get
                {
                    if (value != null)
                    {
                        yield return value.floatValue;
                        yield break;
                    }
                    for (int i = 0; i < steps.arraySize; i++) yield return steps.GetArrayElementAtIndex(i).floatValue;
                }
            }

            public bool NoEffect
            {
                get
                {
                    foreach (float v in Values) if (v != 0f) return false;
                    return true;
                }
            }
        }

        // ---------------------------------------------------------------- layout

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded) return Line;

            var f = new Fields(property);
            if (!f.Valid) return EditorGUI.GetPropertyHeight(property, label, true);

            var rows = new List<Row>();
            BuildRows(f, rows);

            float h = Line;
            foreach (var row in rows) h += Gap + HeightOf(row, f);
            return h;
        }

        private static void BuildRows(Fields f, List<Row> rows)
        {
            var id = IdOf(f.id);
            var scope = StatMeta.ScopeOf(id);

            rows.Add(Row.Stat);
            if (!string.IsNullOrEmpty(HintLine(id, scope))) rows.Add(Row.Hint);

            if ((scope & StatScope.Unit) != 0) rows.Add(Row.Unit);

            // Resource stops being a choice the moment a source is filled in: a source produces exactly
            // one resource and RunStats.MakeKey derives it. An editable field there would offer a
            // decision that changes nothing and can only contradict itself.
            if ((scope & StatScope.Resource) != 0)
                rows.Add(DerivedSource(scope, f) != null ? Row.ResourceFromSource : Row.Resource);

            if ((scope & StatScope.Source) != 0) rows.Add(Row.Source);
            if ((scope & StatScope.Structure) != 0) rows.Add(Row.Structure);

            rows.Add(Row.Kind);
            rows.Add(f.value != null ? Row.Value : Row.Steps);

            if (f.NoEffect) rows.Add(Row.NoEffect);
            if (JunkText(scope, f) != null) rows.Add(Row.Junk);
        }

        private static float HeightOf(Row row, Fields f) => row switch
        {
            // One line per level, none while the perk has not sized its steps yet.
            Row.Steps => Mathf.Max(0f, f.steps.arraySize * (Line + Gap) - Gap),
            Row.NoEffect => Box,
            Row.Junk => Box + Gap + Line,
            _ => Line,
        };

        // ---------------------------------------------------------------- drawing

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var f = new Fields(property);
            if (!f.Valid)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            // The list element's own label ("Element 3") carries no information, so the foldout header
            // is the modifier read back as a sentence instead. Collapsed is the useful default: a whole
            // age's bonuses are then legible without expanding anything.
            var r = new Rect(position.x, position.y, position.width, Line);
            property.isExpanded = EditorGUI.Foldout(r, property.isExpanded, Summary(f), true);

            if (property.isExpanded)
            {
                var id = IdOf(f.id);
                var scope = StatMeta.ScopeOf(id);

                var rows = new List<Row>();
                BuildRows(f, rows);

                EditorGUI.indentLevel++;
                foreach (var row in rows)
                {
                    r.y += r.height + Gap;
                    r.height = HeightOf(row, f);
                    Draw(r, row, property, f, id, scope);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private static void Draw(Rect r, Row row, SerializedProperty property,
                                 Fields f, StatId id, StatScope scope)
        {
            switch (row)
            {
                case Row.Stat:
                {
                    var field = EditorGUI.PrefixLabel(
                        r, new GUIContent("Stat", "What this modifier changes."));
                    var shown = new GUIContent(MenuPath(id).Replace("/", " / "));
                    if (EditorGUI.DropdownButton(field, shown, FocusType.Keyboard))
                        ShowStatMenu(property, id);
                    break;
                }

                case Row.Hint:
                    EditorGUI.LabelField(r, " ", HintLine(id, scope), EditorStyles.miniLabel);
                    break;

                case Row.Unit:
                {
                    // "Any" heads the list but is not one of the professions: it is the separate
                    // anyProfession flag (see StatModifier), so the enum itself keeps no wildcard that
                    // workerYields or a rack could pick. Choosing it also resets the profession
                    // underneath, so no hidden leftover sits under the wildcard.
                    var names = f.unit.enumDisplayNames;
                    var options = new GUIContent[names.Length + 1];
                    options[0] = new GUIContent("Any");
                    for (int i = 0; i < names.Length; i++) options[i + 1] = new GUIContent(names[i]);

                    int current = f.anyUnit.boolValue ? 0 : f.unit.enumValueIndex + 1;
                    EditorGUI.BeginChangeCheck();
                    int picked = EditorGUI.Popup(r,
                        new GUIContent("Unit", "Which profession the bonus applies to. Any = every " +
                                               "profession; on a yield that means everyone the source " +
                                               "pays (its workerYields), never a profession it does not."),
                        current, options);
                    if (EditorGUI.EndChangeCheck())
                    {
                        f.anyUnit.boolValue = picked == 0;
                        f.unit.enumValueIndex = picked == 0 ? 0 : picked - 1;
                    }
                    break;
                }

                case Row.Resource:
                    EditorGUI.PropertyField(r, f.res,
                        new GUIContent("Resource", "Which resource the bonus applies to -- every source " +
                                                   "of it, as long as Source below stays empty."));
                    break;

                case Row.ResourceFromSource:
                {
                    // Guarded even though BuildRows only asks for this row when the source is there:
                    // rows are chosen once per pass, and a reordering that put Source above this one
                    // would let the field be cleared between the two.
                    var src = DerivedSource(scope, f);
                    if (src == null) break;

                    using (new EditorGUI.DisabledScope(true))
                        EditorGUI.LabelField(r,
                            new GUIContent("Resource", "Fixed by the source below: Tree is Wood, Wheat " +
                                                       "is Food. Clear the source to target a whole " +
                                                       "resource across every source instead."),
                            new GUIContent(src.resource + "  (from " + src.name + ")"));
                    break;
                }

                case Row.Source:
                    EditorGUI.PropertyField(r, f.src,
                        new GUIContent("Source", "Which source (Tree, Wheat, Alpaka, ...). Leave EMPTY " +
                                                 "to affect every source -- that is a real value, not a " +
                                                 "blank, and it is what makes a village-wide bonus one " +
                                                 "modifier instead of one per source."));
                    break;

                case Row.Structure:
                    EditorGUI.PropertyField(r, f.st,
                        new GUIContent("Structure", "Which building (House, Stable, ...). Leave EMPTY to " +
                                                    "affect every building this stat applies to."));
                    break;

                case Row.Kind:
                    EditorGUI.PropertyField(r, f.kind,
                        new GUIContent("Kind", "Flat is added to the base value, before percents. Percent: " +
                                               "0.1 = +10%; percents from every source add up first, then " +
                                               "multiply once: final = (base + flat) * (1 + percent)."));
                    break;

                case Row.Value:
                    EditorGUI.PropertyField(r, f.value,
                        new GUIContent(f.Percent ? "Percent" : "Flat", ValueTip(f)));
                    break;

                case Row.Steps:
                {
                    // The elements only, not the list: how many there are is the owner's Levels.
                    var line = new Rect(r.x, r.y, r.width, Line);
                    for (int i = 0; i < f.steps.arraySize; i++)
                    {
                        EditorGUI.PropertyField(line, f.steps.GetArrayElementAtIndex(i),
                            new GUIContent("Level " + (i + 1), "What taking level " + (i + 1) + " ADDS, " +
                                           "not the total so far. 0 = no growth on this level. " + ValueTip(f)));
                        line.y += Line + Gap;
                    }
                    break;
                }

                case Row.NoEffect:
                    EditorGUI.HelpBox(EditorGUI.IndentedRect(r),
                        f.value != null
                            ? "The value is 0 -- this modifier does nothing."
                            : "Every level's step is 0 -- this modifier does nothing.",
                        MessageType.Warning);
                    break;

                case Row.Junk:
                {
                    // The Source field is drawn earlier in this same pass, so clearing it there can
                    // resolve the complaint before this row gets to state it. Leave the space blank for
                    // the one frame rather than warn about something that is no longer true.
                    string text = JunkText(scope, f);
                    if (text == null) break;

                    var box = EditorGUI.IndentedRect(new Rect(r.x, r.y, r.width, Box));
                    EditorGUI.HelpBox(box, text, MessageType.Warning);

                    var btn = EditorGUI.IndentedRect(new Rect(r.x, r.y + Box + Gap, r.width, Line));
                    if (GUI.Button(btn, "Clean up these fields")) Normalise(scope, f);
                    break;
                }
            }
        }

        // Cleaning is a button and not an automatic reaction to changing the stat: switching the stat
        // by accident and back must not cost the author a source reference they had dragged in.
        private static void Normalise(StatScope scope, Fields f)
        {
            if ((scope & StatScope.Unit) == 0)
            {
                f.unit.enumValueIndex = 0;
                f.anyUnit.boolValue = false;
            }
            if ((scope & StatScope.Source) == 0) f.src.objectReferenceValue = null;
            if ((scope & StatScope.Structure) == 0) f.st.objectReferenceValue = null;

            // After the source has been dropped, not before: DerivedSource must see the cleared state
            // and fall through to zeroing, rather than copy a resource off a reference on its way out.
            var derived = DerivedSource(scope, f);
            if (derived != null) f.res.enumValueIndex = System.Array.IndexOf(AllRes, derived.resource);
            else if ((scope & StatScope.Resource) == 0) f.res.enumValueIndex = 0;
        }

        // The source, on a stat that carries BOTH a resource and a source dimension -- the case where
        // the source fixes the resource and Resource stops being an independent choice. Null when there
        // is no such source, which is what keeps "a whole resource, from anywhere" authorable.
        //
        // Unity's == rather than ReferenceEquals: this reference is about to be DEREFERENCED, so a
        // destroyed or missing asset has to read as "no source" instead of throwing mid-repaint.
        private static ResourceSourceDef DerivedSource(StatScope scope, Fields f)
        {
            if ((scope & StatScope.Resource) == 0 || (scope & StatScope.Source) == 0) return null;
            var src = f.src.objectReferenceValue as ResourceSourceDef;
            return src == null ? null : src;
        }

        // A GenericMenu callback runs long after this OnGUI returned, and a SerializedProperty is only
        // valid for the pass that produced it. Capturing the SerializedObject plus the property PATH
        // and re-resolving inside the callback is what survives that gap.
        private static void ShowStatMenu(SerializedProperty property, StatId current)
        {
            var target = property.serializedObject;
            string path = property.propertyPath;

            var menu = new GenericMenu();
            foreach (var id in AllIds)
            {
                menu.AddItem(new GUIContent(MenuPath(id)),
                             id == current,
                             () =>
                             {
                                 if (target == null || target.targetObject == null) return;
                                 target.Update();
                                 var idProp = target.FindProperty(path)?.FindPropertyRelative("id");
                                 if (idProp == null) return;
                                 idProp.enumValueIndex = System.Array.IndexOf(AllIds, id);
                                 target.ApplyModifiedProperties();
                             });
            }
            menu.ShowAsContext();
        }

        // ---------------------------------------------------------------- text

        // The modifier read back as a sentence, e.g. "Lumberjack - Move speed +50%" or
        // "any source - Respawn time -10%". Only dimensions the stat actually uses appear, so the line
        // never claims a scope the runtime will discard.
        private static string Summary(Fields f)
        {
            var id = IdOf(f.id);
            var scope = StatMeta.ScopeOf(id);

            var derived = DerivedSource(scope, f);

            var who = new List<string>();
            // A stat that belongs to a THING (Forge, House) names it first: with no scope to speak of,
            // "Hot yield +50%" alone would not say whose yield.
            if (Owner(id) is string owner) who.Add(owner);
            if ((scope & StatScope.Unit) != 0) who.Add(f.anyUnit.boolValue ? "any profession" : EnumName(f.unit));
            // The resource the RUNTIME will key on, which is the source's own whenever there is one --
            // reading back the raw field here would let the header state something MakeKey overrules.
            if ((scope & StatScope.Resource) != 0)
                who.Add(derived != null ? derived.resource.ToString() : EnumName(f.res));
            if ((scope & StatScope.Source) != 0)
            {
                var s = f.src.objectReferenceValue;
                who.Add(s == null ? "any source" : s.name);
            }
            if ((scope & StatScope.Structure) != 0)
            {
                var st = f.st.objectReferenceValue;
                who.Add(st == null ? "any building" : st.name);
            }

            // A perk's steps in level order: "+10% / +10% / +20%".
            var value = new List<string>();
            foreach (float v in f.Values)
                value.Add(f.Percent ? (v * 100f).ToString("+0.##;-0.##;0") + "%" : v.ToString("+0.##;-0.##;0"));

            return (who.Count > 0 ? string.Join(" / ", who) + " - " : "")
                 + Label(id) + " "
                 + (f.NoEffect ? "no effect" : string.Join(" / ", value));
        }

        private static string ValueTip(Fields f) => f.Percent
            ? "0.1 = +10%."
            : "Added to the base value, before percents.";

        // Where a stat sits in the picker. Two kinds of home: a stat that belongs to a THING (a building's
        // own numbers) is filed under that thing by hand in Group, because no scope mask can say "this is
        // the forge's"; everything else is derived from its mask by Category, so a stat added later still
        // lands in a sensible group whether or not anyone remembers this file.
        private static string MenuPath(StatId id) =>
            (Group(id) ?? Category(StatMeta.ScopeOf(id))) + "/" + Label(id);

        // Hand-kept, and only for stats that HAVE an owner: a building's parameters go under
        // Structures/<building>, however they happen to be scoped. Null = no owner, use Category —
        // which is why UnitStamina, unscoped and owned by nobody, files under Global next to
        // ProductionGlobal: every villager's stamina is one number, and the picker says so. The tap and the
        // carrying hand are not buildings but own their numbers the same way, so each gets a home of its own.
        private static string Group(StatId id) => id switch
        {
            StatId.TapRadius        => "Tap",
            StatId.TapBoostMultiplier => "Tap",
            StatId.CarryCapacity    => "Carry",
            StatId.SpawnerRecharge  => "Structures/House",
            StatId.HouseCapacity    => "Structures/House",
            StatId.ForgeHeatPerHit  => "Structures/Forge",
            StatId.ForgeMaxHeat     => "Structures/Forge",
            StatId.ForgeCoolingTime => "Structures/Forge",
            StatId.ForgeHotYield    => "Structures/Forge",
            StatId.MarketVisitHits  => "Structures/Market",
            StatId.DenCapacity      => "Structures/Den",
            _ => null,
        };

        // The owning thing alone ("Forge"), for the summary line. Last segment of the group path.
        private static string Owner(StatId id)
        {
            string group = Group(id);
            return group == null ? null : group.Substring(group.LastIndexOf('/') + 1);
        }

        private static string Category(StatScope scope)
        {
            if ((scope & StatScope.Resource) != 0) return "Resources";
            if ((scope & StatScope.Unit) != 0) return "Units";
            if ((scope & StatScope.Source) != 0) return "Sources";
            if ((scope & StatScope.Structure) != 0) return "Structures";
            return "Global";
        }

        private static string Label(StatId id) => id switch
        {
            StatId.ProductionGlobal => "All production",
            StatId.ResourceYield => "Yield per hit",
            StatId.UnitSpeed => "Move speed",
            StatId.SpawnerRecharge => "Spawner recharge",
            StatId.UnitStamina => "Stamina",
            StatId.SourceRespawn => "Respawn time",
            StatId.HouseCapacity => "Capacity",
            // Short on purpose: these sit under Structures/Forge, and the summary line names the owner.
            StatId.ForgeHeatPerHit => "Heat per hit",
            StatId.ForgeMaxHeat => "Max heat",
            StatId.ForgeCoolingTime => "Cooling time",
            StatId.ForgeHotYield => "Hot yield",
            StatId.MarketVisitHits => "Hits per visit",
            StatId.DenCapacity => "Animals",
            StatId.StructureLimit => "Build limit",
            StatId.TapRadius => "Radius",
            StatId.TapBoostMultiplier => "Boost multiplier",
            StatId.CarryCapacity => "Units at once",
            StatId.ShootRadius => "Shoot radius",
            StatId.YieldPerStructure => "Yield per building",
            StatId.AdditionalResourcePerHit => "Extra per building hit",
            StatId.ResourcePerLaunch => "Paid per peep leaving",
            StatId.OfferingRefund => "Offering refund",
            StatId.ExpansionDelivery => "Delivery per expansion",
            _ => ObjectNames.NicifyVariableName(id.ToString()),
        };

        // One line of "what the number does". For the duration stats this is the whole point: they
        // scale SECONDS, so faster is a NEGATIVE percent, and that is exactly the sign nobody guesses
        // right from the field name alone.
        //
        // The "no scopes" tail is not decoration. A stat missing from StatMeta.ScopeOf falls through to
        // StatScope.None and silently becomes global; printing it here is what makes that visible to
        // the person authoring the asset instead of a mystery at runtime.
        private static string HintLine(StatId id, StatScope scope)
        {
            string hint = id switch
            {
                StatId.ProductionGlobal => "Multiplies every resource gained from a harvest.",
                StatId.ResourceYield => "How much one hit yields.",
                StatId.UnitSpeed => "Unit movement speed.",
                StatId.SpawnerRecharge => "Seconds a unit rests in a spawner. Negative percent = launches sooner.",
                StatId.UnitStamina => "Seconds a unit lasts on the field before it tires. Negative percent = tires sooner.",
                StatId.SourceRespawn => "Seconds a depleted source takes to regrow. Negative percent = regrows faster.",
                StatId.HouseCapacity => "Worker slots per house. Rounds DOWN: +50% on a 1-slot house does nothing - author Flat +1 for one more slot.",
                StatId.ForgeHeatPerHit => "Heat one paying forge hit adds. Negative percent = more hits before it overheats.",
                StatId.ForgeMaxHeat => "Heat at which the forge overheats and stops paying until it has cooled to zero.",
                StatId.ForgeCoolingTime => "Seconds the forge takes to cool from full to zero. Negative percent = cools faster.",
                StatId.ForgeHotYield => "Multiplies forge yield at full heat, scaling down with heat. Reads x1 until a perk adds percent.",
                StatId.MarketVisitHits => "Counted hits one unit gets per market visit; each pays that worker's coins. Rounds DOWN - author Flat +1 for one more hit.",
                StatId.DenCapacity => "Animals one den (or the stable) keeps out at once. Source = the ANIMAL (Boar, Fox, Alpaka); empty = every den and the stable. Rounds DOWN: +50% on a 1-animal den does nothing, Flat +1 or +100% doubles it.",
                StatId.StructureLimit => "How many of a building may stand at once (its Max Count). Never limits a building left at Max Count 0. Structure empty = every limited building. Rounds DOWN - author Flat +1 for one more.",
                StatId.TapRadius => "Radius of the ring at the cursor, in world units: whom a tap boosts, and whom a hold picks up. Flat adds units, percent scales the radius.",
                StatId.TapBoostMultiplier => "Speed multiplier a unit leaves at, tapped or let go of by the hand, easing back over the boost duration. Percent scales the whole multiplier (+50% turns x2 into x3); never drops below x1.",
                StatId.CarryCapacity => "How many units the hand picks up and carries at once. Base is 0, so the first Flat +N OPENS carrying: until then the hand only taps. Rounds DOWN - author Flat +1 for one more.",
                StatId.ShootRadius => "How far a unit with a bow (the Hunter) sees a target, in world units, from its feet to the animal's. Flat adds units, percent scales the radius.",
                StatId.YieldPerStructure => "Yield bonus to the resource for EVERY such building standing (construction sites count): +5% with 3 mills = +15%, added to the other yield percents, all taken off the base. PERCENT ONLY - a Flat value does nothing. Structure empty = every building.",
                StatId.AdditionalResourcePerHit => "Resource a working hit on the building pays ON TOP of whatever it pays already. On a building that pays something itself (rock, sawmill) only on a hit it paid; a house or a fence, which pay nothing, on every working hit. Base is 0: author Flat for the amount; a percent only scales that flat. Not paid when the hit is refused (overheated forge, spent market visit) or by a construction site. Structure empty = every building.",
                StatId.OfferingRefund => "Share of the resource paid in an offering that comes back to the stock right after it: Percent 0.2 = 20% of the Food offered. PERCENT ONLY - a Flat value does nothing. Capped at 100%.",
                StatId.ExpansionDelivery => "Resource every expansion (age bought, or a free one) puts in the stock. Base is 0: author Flat for the amount; a percent only scales that flat. Only expansions after the modifier lands deliver.",
                StatId.ResourcePerLaunch => "Resource the building pays each time it sends a rested unit back out (a house or a tent), once per launch - never on a hit, so a unit bouncing against the house earns nothing. A house sealed in on every side launches nobody and pays nothing. Base is 0: author Flat for the amount; a percent only scales that flat. Structure empty = every building that sends units out.",
                _ => "",
            };

            // An owned stat (Structures/...) has no scopes by nature, not by omission -- the warning is
            // for a stat that fell into Global by accident, and it would only mislead here.
            if (scope != StatScope.None || Group(id) != null) return hint;

            const string global = "Applies globally - no scopes.";
            return string.IsNullOrEmpty(hint) ? global : hint + " " + global;
        }

        // Values left over from a previous stat choice. Returns null when there is nothing to report.
        //
        // Blind spot worth knowing: Food is enum value 0, so a leftover Food is indistinguishable from
        // an untouched resource field and goes unreported. Harmless -- MakeKey zeroes it either way --
        // but it means a clean inspector is not a proof of a clean file. The unit axis has no such
        // hole any more: its zero is Unassigned, which is "nobody", so every leftover profession shows.
        private static string JunkText(StatScope scope, Fields f)
        {
            List<string> dead = null;
            void Report(string s) => (dead ??= new List<string>()).Add(s);

            if ((scope & StatScope.Unit) == 0 && f.unit.enumValueIndex != 0)
                Report("Unit = " + EnumName(f.unit));
            if ((scope & StatScope.Unit) == 0 && f.anyUnit.boolValue)
                Report("Unit = Any");
            if ((scope & StatScope.Resource) == 0 && f.res.enumValueIndex != 0)
                Report("Resource = " + EnumName(f.res));
            if ((scope & StatScope.Source) == 0 && f.src.objectReferenceValue != null)
                Report("Source = " + f.src.objectReferenceValue.name);
            if ((scope & StatScope.Structure) == 0 && f.st.objectReferenceValue != null)
                Report("Structure = " + f.st.objectReferenceValue.name);

            // Not a dimension the stat ignores, but a value its source overrules: authorable only by
            // hand-edited YAML, by code, or by an asset written before the source axis existed.
            var derived = DerivedSource(scope, f);
            if (derived != null && ResOf(f.res) != derived.resource)
                Report("Resource = " + EnumName(f.res) + ", while " + derived.name
                       + " gives " + derived.resource);

            return dead == null
                ? null
                : "Values the key will not carry: " + string.Join(", ", dead)
                + ". MakeKey normalises them away, so they only mislead the next reader.";
        }

        private static StatId IdOf(SerializedProperty p)
        {
            int i = p.enumValueIndex;
            return i >= 0 && i < AllIds.Length ? AllIds[i] : default;
        }

        private static ResourceType ResOf(SerializedProperty p)
        {
            int i = p.enumValueIndex;
            return i >= 0 && i < AllRes.Length ? AllRes[i] : default;
        }

        private static string EnumName(SerializedProperty p)
        {
            var names = p.enumDisplayNames;
            int i = p.enumValueIndex;
            return i >= 0 && i < names.Length ? names[i] : "?";
        }
    }
}
