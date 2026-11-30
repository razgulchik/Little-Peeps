using UnityEngine;

namespace LittlePeeps
{
    // The bloomery's embers: one lights per charge, and with all of them lit the bloom shows on the sill — Metal
    // on the next hit. Presentation only — reads the Bloomery next to it (Charges) and never writes to it, so
    // removing this leaves the furnace working with its authored look. Sits on the root, like every view; the
    // renderer it drives is wired in.
    //
    // Author the renderer with byCharge[0], the cold furnace: the placement ghost is this prefab with every
    // behaviour disabled, so it shows what is authored.
    //
    // The swap is instant: a stoking or smelting hit is Useful, and BumpView already squashes the whole Visual
    // for it. Read in LateUpdate rather than off an event: a loaded run sets the charges with no hit at all, and
    // the smelt empties the furnace on the source's Paid — by LateUpdate both have landed. One int compare.
    public class BloomeryView : MonoBehaviour
    {
        [Tooltip("The furnace renderer. Author it with the first look (no charges).")]
        [SerializeField] private SpriteRenderer furnace;

        [Tooltip("The look by charges held: [0] cold, [1] one ember, [2] both and the bloom. The last one holds " +
                 "for any more charges.")]
        [SerializeField] private Sprite[] byCharge;

        private Bloomery bloomery;

        private void Awake()
        {
            bloomery = GetComponent<Bloomery>();
            if (bloomery == null)
                Debug.LogError($"BloomeryView on '{name}' has no Bloomery on it.", this);
            if (furnace == null)
                Debug.LogError($"BloomeryView on '{name}' has no furnace renderer assigned.", this);
        }

        private void LateUpdate()
        {
            if (bloomery == null || furnace == null || byCharge == null || byCharge.Length == 0) return;

            var look = byCharge[LookIndex(bloomery.Charges, byCharge.Length)];
            if (look != null && furnace.sprite != look) furnace.sprite = look;
        }

        // Which of `count` looks shows with `charges` held: one per charge, the last one holding.
        public static int LookIndex(int charges, int count) => Mathf.Clamp(charges, 0, count - 1);
    }
}
