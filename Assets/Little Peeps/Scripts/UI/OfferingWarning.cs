using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LittlePeeps
{
    // Under the time strip: the offering is close and the stock is short of it. One line — the prefix
    // ("NOT ENOUGH FOR OFFERING:") and every resource still missing as a resource unit (its icon and how
    // much is missing), comma-separated. Up within Warn Segments of the offering, and only while something
    // is short: its point is the player who has to do something about it — sell a building, say — so a
    // quota already covered says nothing. Live: the numbers fall as the stock grows, the warning fades out
    // the moment the quota is covered and comes back if the stock is spent below it again. Gone when the
    // time is up — the offering window takes over from there.
    //
    // While up it breathes: the alpha swings slowly between two values, a reminder rather than an alarm.
    // The breathing and the fades run on real time, so a screen that stops the game cannot freeze the
    // warning half-faded over it; whether it is up at all follows the offering clock, which those screens
    // stop.
    //
    // The amounts are the resource bar's own unit, unchanged — icon first, then the number, the way every
    // resource in the game reads — tinted the prefix's colour (as the quota tooltip reddens what is short)
    // and cut to the length of its number. The line is built from the unit: the prefix is authored in the
    // unit's number font and on its number's row, so words and numbers read as one line; the commas are
    // copies of the prefix. All laid out here in whole pixels, left to right, the whole line centred in
    // this object's width; everything hangs from its top edge, as the unit does.
    //
    // Never takes a click — the CanvasGroup here stops raycasts — so the strip under it still opens the
    // offering's tooltip, and the tooltip (the next sibling) is drawn over it.
    [RequireComponent(typeof(CanvasGroup))]
    public class OfferingWarning : MonoBehaviour, IUIElement
    {
        [Tooltip("How many segments (years) before the offering the warning may come up. 0 = never.")]
        [SerializeField, Min(0)] private int warnSegments = 3;

        [Header("Line")]
        [Tooltip("The prefix label, as authored: its text, font, size, colour and vertical place — the unit's " +
                 "number font, on its number's row. The commas are copies of it, the units take its colour. " +
                 "A child of this object.")]
        [SerializeField] private TMP_Text prefix;

        [Tooltip("One missing resource: its icon and amount — the resource bar's unit. Cut to its number's " +
                 "length here; its number is tinted the prefix's colour.")]
        [SerializeField] private ResourceUnit unitPrefab;
        [SerializeField] private ResourceIconSet iconSet;

        [Tooltip("Pixels between the prefix and the first resource, and after each comma.")]
        [SerializeField, Min(0)] private int wordGap = 3;

        [Tooltip("Pixels between a resource and the comma after it.")]
        [SerializeField, Min(0)] private int commaGap = 1;

        [Header("Breathing")]
        [Tooltip("The alpha the breathing swings between.")]
        [SerializeField, Range(0f, 1f)] private float alphaLow = 0.35f;
        [SerializeField, Range(0f, 1f)] private float alphaHigh = 0.8f;

        [Tooltip("Seconds for one breath, low to high and back.")]
        [SerializeField, Min(0.1f)] private float breathSeconds = 2f;

        [Tooltip("Seconds to fade in when it comes up and out when it goes.")]
        [SerializeField, Min(0f)] private float fadeSeconds = 0.3f;

        private OfferingSystem offerings;
        private ResourceSystem resources;
        private CanvasGroup group;
        private RectTransform line;
        private bool ready;

        // Made on demand and reused for good; the extras switched off.
        private readonly List<ResourceUnit> units = new();
        private readonly List<TMP_Text> commas = new();

        // What is short now and what the line shows, each amount as the label prints it: laid out again
        // only when a printed amount, or which resources are short, has changed.
        private readonly List<(ResourceType type, float amount, string text)> missing = new();
        private readonly List<(ResourceType type, float amount, string text)> shown = new();

        private float appear;   // 0 hidden … 1 fully up, before the breathing
        private float breath;   // seconds into the breathing, from the moment it came up

        // From UIRoot (UIServices).
        public void Initialize(UIServices ui)
        {
            offerings = ui.OfferingSystem;
            resources = ui.ResourceSystem;
        }

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0f;

            line = (RectTransform)transform;
            if (prefix == null || prefix.transform.parent != transform || unitPrefab == null)
            {
                Debug.LogWarning("[OfferingWarning] the prefix (a child of this object) or the unit prefab is " +
                                 "not assigned — no warning.", this);
                return;
            }

            HoldLeft(prefix.rectTransform);
            ready = true;
        }

        private void Update()
        {
            bool up = ready && Due() && CollectMissing();
            if (up && !SameAsShown()) Layout();

            float dt = Time.unscaledDeltaTime;
            appear = Mathf.MoveTowards(appear, up ? 1f : 0f, fadeSeconds > 0f ? dt / fadeSeconds : 1f);
            breath = appear > 0f ? breath + dt : 0f;

            // From the top of the breath: it comes up as loud as it gets, then eases off.
            float wave = 0.5f + 0.5f * Mathf.Cos(breath / breathSeconds * 2f * Mathf.PI);
            group.alpha = appear * Mathf.Lerp(alphaLow, alphaHigh, wave);
        }

        // Within Warn Segments of an offering that is still ahead.
        private bool Due() =>
            warnSegments > 0 && offerings != null && offerings.IsActive && !offerings.IsOver &&
            offerings.TimeLeft <= warnSegments * offerings.SegmentSeconds;

        // Fills `missing` with what the stock is short of, in the quota's order; true if anything is.
        private bool CollectMissing()
        {
            missing.Clear();
            if (resources == null) return false;

            IReadOnlyList<ResourceCost> quota = offerings.Quota;
            for (int i = 0; i < quota.Count; i++)
            {
                float lack = quota[i].amount - resources.GetResource(quota[i].resourceType);
                if (lack <= 0f) continue;

                float amount = RoundUp(lack);
                missing.Add((quota[i].resourceType, amount, ResourceFormat.Abbreviate(amount)));
            }
            return missing.Count > 0;
        }

        // Up to the step the label shows — tenths below 100, whole units above. The label floors, and a
        // shortfall of 0.05 floored would read "0": a warning that nothing is missing while something is.
        private static float RoundUp(float amount)
        {
            decimal v = (decimal)amount;   // drops float noise first, ResourceFormat's reason
            decimal step = v < 100m ? 0.1m : 1m;
            return (float)(Math.Ceiling(v / step) * step);
        }

        private bool SameAsShown()
        {
            if (missing.Count != shown.Count) return false;
            for (int i = 0; i < missing.Count; i++)
                if (missing[i].type != shown[i].type || missing[i].text != shown[i].text) return false;
            return true;
        }

        // The prefix, then per resource its unit and a comma unless it is the last. Widths first, then the
        // whole line centred in this object, Floor-rounded, from its left edge.
        private void Layout()
        {
            shown.Clear();
            shown.AddRange(missing);

            var pieces = new List<(RectTransform piece, float width, int gapBefore)>
            {
                (prefix.rectTransform, Width(prefix), 0)
            };

            for (int i = 0; i < shown.Count; i++)
            {
                ResourceUnit unit = Unit(i);
                unit.Bind(iconSet != null ? iconSet.IconFor(shown[i].type) : null, shown[i].amount);
                unit.FitToAmount();
                var rt = (RectTransform)unit.transform;
                pieces.Add((rt, rt.rect.width, wordGap));

                if (i < shown.Count - 1)
                {
                    TMP_Text comma = Comma(i);
                    pieces.Add((comma.rectTransform, Width(comma), commaGap));
                }
            }

            for (int i = shown.Count; i < units.Count; i++) units[i].gameObject.SetActive(false);
            for (int i = Mathf.Max(0, shown.Count - 1); i < commas.Count; i++) commas[i].gameObject.SetActive(false);

            float total = 0f;
            foreach (var p in pieces) total += p.gapBefore + p.width;

            float x = Mathf.Floor((line.rect.width - total) / 2f);
            foreach (var p in pieces)
            {
                x += p.gapBefore;
                p.piece.anchoredPosition = new Vector2(x, p.piece.anchoredPosition.y);
                x += p.width;
            }
        }

        // A unit hangs from the line's top-left corner, wherever the prefab anchors it: the line is placed
        // from there. Tinted once — nothing here ever clears it.
        private ResourceUnit Unit(int index)
        {
            if (index == units.Count)
            {
                ResourceUnit made = Instantiate(unitPrefab, line);
                var rt = (RectTransform)made.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = Vector2.zero;
                made.Tint(prefix.color);
                units.Add(made);
            }

            ResourceUnit unit = units[index];
            if (!unit.gameObject.activeSelf) unit.gameObject.SetActive(true);
            return unit;
        }

        // A copy of the prefix that reads ",".
        private TMP_Text Comma(int index)
        {
            if (index == commas.Count)
            {
                TMP_Text comma = Instantiate(prefix, line);
                comma.gameObject.name = "Comma";
                comma.text = ",";
                commas.Add(comma);
            }

            TMP_Text text = commas[index];
            if (!text.gameObject.activeSelf) text.gameObject.SetActive(true);
            return text;
        }

        // The label's width by its text's advance, whole pixels, and its box set to it, so the next piece
        // starts where this one's text ends.
        private static float Width(TMP_Text label)
        {
            float width = Mathf.Round(label.GetPreferredValues(label.text).x);
            RectTransform rt = label.rectTransform;
            rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            return width;
        }

        // Held by the line's left edge and left-aligned, whatever the prefab says: the line is placed from
        // there. The commas copy this.
        private static void HoldLeft(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
            rt.anchorMax = new Vector2(0f, rt.anchorMax.y);
            rt.pivot = new Vector2(0f, rt.pivot.y);
            if (rt.TryGetComponent(out TMP_Text text)) text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        }
    }
}
