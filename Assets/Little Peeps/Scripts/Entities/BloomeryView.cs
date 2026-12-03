using UnityEngine;

namespace LittlePeeps
{
    // The bloomery's embers: one lights per charge, and with all of them lit the bloom shows on the sill — Metal
    // on the next hit. Presentation only — reads the Bloomery next to it (Charges) and never writes to it, so
    // removing this leaves the furnace working with its authored look. Sits on the root, like every view; the
    // renderers it drives are wired in.
    //
    // Two things change with the charges. The furnace's sprite (byCharge): the cold mouth, then the embers drawn
    // in, then the bloom on the sill. And the embers' own layer over it, inside the Visual's SortingGroup: one
    // renderer per ember, each with a SpriteFlicker, so the fire in the mouth is alive and the two embers flicker
    // out of step. They sit exactly over the embers drawn in the furnace's sprite and cover them; this view only
    // lights and puts out each one, the flicker picks its frame.
    //
    // Cold state rule (as ForgeHeatView): author the furnace renderer with byCharge[0] and the ember renderers
    // OFF. The placement ghost is this prefab with every behaviour disabled and a site's blueprint copies only
    // the enabled renderers, so both show a cold furnace.
    //
    // The swap is instant: a stoking or smelting hit is Useful, and BumpView already squashes the whole Visual
    // for it. Read in LateUpdate rather than off an event: a loaded run sets the charges with no hit at all, and
    // the smelt empties the furnace on the source's Paid — by LateUpdate both have landed.
    public class BloomeryView : MonoBehaviour
    {
        [Tooltip("The furnace renderer. Author it with the first look (no charges).")]
        [SerializeField] private SpriteRenderer furnace;

        [Tooltip("The look by charges held: [0] cold, [1] one ember, [2] both and the bloom. The last one holds " +
                 "for any more charges.")]
        [SerializeField] private Sprite[] byCharge;

        [Tooltip("The live embers over the furnace's mouth, in the order they light: the first with the first " +
                 "charge, and so on. Author them OFF; each carries a SpriteFlicker.")]
        [SerializeField] private SpriteRenderer[] embers;

        private Bloomery bloomery;

        private void Awake()
        {
            bloomery = GetComponent<Bloomery>();
            if (bloomery == null)
                Debug.LogError($"BloomeryView on '{name}' has no Bloomery on it.", this);
            if (furnace == null)
                Debug.LogError($"BloomeryView on '{name}' has no furnace renderer assigned.", this);
            embers ??= new SpriteRenderer[0];
        }

        private void LateUpdate()
        {
            if (bloomery == null) return;
            int charges = bloomery.Charges;

            if (furnace != null && byCharge != null && byCharge.Length > 0)
            {
                var look = byCharge[LookIndex(charges, byCharge.Length)];
                if (look != null && furnace.sprite != look) furnace.sprite = look;
            }

            for (int i = 0; i < embers.Length; i++)
            {
                var ember = embers[i];
                bool lit = EmberLit(i, charges);
                if (ember != null && ember.enabled != lit) ember.enabled = lit;
            }
        }

        // Which of `count` looks shows with `charges` held: one per charge, the last one holding.
        public static int LookIndex(int charges, int count) => Mathf.Clamp(charges, 0, count - 1);

        // Whether the ember at `index` (0 = the first to light) burns with `charges` held.
        public static bool EmberLit(int index, int charges) => index < charges;
    }
}
