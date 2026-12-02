using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LittlePeeps
{
    // One row of the ResourcePanel: an icon plus an abbreviated amount label (e.g. "42.3", "1256k").
    // Owns its own ReactiveValue subscription so it auto-updates and cleans itself up in OnDestroy
    // (no reliance on the panel to unsubscribe). The panel just maps a type to an icon and binds it.
    //
    // The same unit also serves as a PRICE tag (AgeCostPanel, and any cost readout added later) via the
    // fixed-amount Bind overload: a price is a number the player reads in exactly the same visual
    // language as their wallet, so it shares the prefab and the abbreviation rules rather than growing
    // a parallel widget that would drift from them.
    public class ResourceUnit : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text label;

        [Tooltip("Optional outline around the icon's silhouette, drawn by the icon ring material. Off unless a " +
                 "caller asks for it (ShowRing) — the age price rings what the player can't pay, a tooltip " +
                 "only reddens the number.")]
        [SerializeField] private Image ring;

        private ReactiveValue<float> reactive;

        // The colour the prefab authored for the label. Captured before anything can tint it, so
        // ClearTint restores the designed look instead of a hard-coded white. Also by the first Tint: a
        // unit under an inactive parent (a build card in a hidden panel) is tinted before its Awake runs.
        private Color baseLabelColor = Color.white;
        private bool baseCaptured;

        private void Awake() => CaptureBaseColor();

        private void CaptureBaseColor()
        {
            if (baseCaptured || label == null) return;
            baseLabelColor = label.color;
            baseCaptured = true;
        }

        // Wire this unit to a resource: show its icon and start tracking its amount. Renders the
        // current value immediately so the unit is correct before the first change arrives.
        public void Bind(Sprite iconSprite, ReactiveValue<float> value)
        {
            Unsubscribe();
            SetIcon(iconSprite);

            reactive = value;
            if (reactive == null) return;

            reactive.OnChanged += OnValueChanged;
            OnValueChanged(reactive.Value);
        }

        // Show a FIXED amount — a price, not a running total. Drops any live subscription first: a unit
        // that was tracking a wallet and is then re-bound to a price must stop following the wallet, or
        // the next harvest would overwrite the price with the player's balance.
        // A fixed amount drops a trailing ".0" (a price of 50 reads "50"); the live balance keeps it.
        public void Bind(Sprite iconSprite, float amount)
        {
            Unsubscribe();
            SetIcon(iconSprite);
            if (label != null) label.text = ResourceFormat.Abbreviate(amount);
        }

        // The ring outlines the icon's own sprite, so it follows every re-bind.
        private void SetIcon(Sprite iconSprite)
        {
            if (icon != null) icon.sprite = iconSprite;
            if (ring != null) ring.sprite = iconSprite;
        }

        // Width the unit to its number: the room its label has beyond the text, taken off the unit, so the
        // backing ends one pixel past the last digit as it does in the full cell. For a line of units laid
        // out one after another (OfferingWarning); the bar and the price grids keep the prefab's fixed cell.
        // Whole pixels; calling it again after a new amount refits it.
        public void FitToAmount()
        {
            if (label == null) return;

            var rt = (RectTransform)transform;
            float spare = label.rectTransform.rect.width - Mathf.Round(label.GetPreferredValues(label.text).x);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Round(rt.rect.width - spare));
        }

        // Recolour the amount label — used by cost panels to flag a price the player can't pay yet.
        public void Tint(Color color)
        {
            CaptureBaseColor();
            if (label != null) label.color = color;
        }

        // Never tinted = nothing to undo.
        public void ClearTint()
        {
            if (baseCaptured) label.color = baseLabelColor;
        }

        // A louder flag than the tint: the outline around the icon. Its colour is the ring Image's own.
        public void ShowRing(bool show)
        {
            if (ring != null) ring.enabled = show;
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (reactive != null) reactive.OnChanged -= OnValueChanged;
            reactive = null;
        }

        private void OnValueChanged(float newValue)
        {
            if (label != null) label.text = ResourceFormat.AbbreviateBalance(newValue);
        }
    }
}
