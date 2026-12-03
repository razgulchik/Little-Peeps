using UnityEngine;
using UnityEngine.Rendering;

namespace LittlePeeps
{
    // A drop shadow for any sprite: a black, translucent copy of this object's SpriteRenderer, drawn one
    // sorting step behind it (in a SortingGroup — behind all of the group's art, see OrdersBehind) and
    // shifted by a few pixels. Nothing is authored by hand — the shadow object
    // is CREATED at Start from the renderer it sits next to, so the model's sprite is the single source of
    // truth: swap the art and the shadow follows. Every frame it re-copies what shapes the silhouette
    // (sprite, flip, sorting), so an animated unit or a y-sorted sprite keeps a matching shadow for free.
    //
    // Created at Start, on purpose: the placement ghost is the same prefab with every behaviour disabled
    // (PlacementVisuals), and a disabled behaviour never Starts — so a ghost has no shadow by construction
    // and the placement code never has to strip one. The rule the player sees is "a shadow belongs to
    // what stands on the ground": PlacementVisuals leaves the shadow's renderer out of its hover tint,
    // so the building goes red and the shadow stays black.
    //
    // Generic — buildings, animals and units alike; it needs nothing but a SpriteRenderer on the same
    // object. Height is not modelled: the shadow is a silhouette offset, not a ground contact point, so
    // a launched unit's shadow flies with it.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteShadow : MonoBehaviour
    {
        [Tooltip("Off = no shadow object is created. Read once at Start.")]
        [SerializeField] private bool castShadow = true;

        [Tooltip("Where the shadow sits relative to the sprite, in pixels of THIS sprite (+y is up).")]
        [SerializeField] private Vector2Int offsetPixels = new(0, 1);

        [Tooltip("Opacity of the black silhouette.")]
        [SerializeField, Range(0f, 1f)] private float alpha = 30f / 255f;

        private SpriteRenderer source;
        private SpriteRenderer shadow;   // null until Start, and forever when castShadow is off
        private int ordersBehind = 1;    // how many sorting steps under its sprite the shadow sorts; set at Start

        // True for a renderer that is somebody's shadow — PlacementVisuals keeps those out of its tints.
        // Answered by the parent's SpriteShadow, so the "shadow is a child of its source" layout stays
        // this class's business.
        public static bool IsShadow(SpriteRenderer renderer)
        {
            var parent = renderer.transform.parent;
            return parent != null && parent.TryGetComponent<SpriteShadow>(out var owner) && owner.shadow == renderer;
        }

        private void Start()
        {
            if (!castShadow) { enabled = false; return; }

            source = GetComponent<SpriteRenderer>();
            ordersBehind = OrdersBehind(source.sortingOrder, LowestOrderInGroup());   // before the shadow exists

            var go = new GameObject("Shadow");
            go.transform.SetParent(transform, false);
            shadow = go.AddComponent<SpriteRenderer>();
            shadow.sharedMaterial = source.sharedMaterial;
            shadow.drawMode = source.drawMode;
            if (source.drawMode != SpriteDrawMode.Simple) shadow.size = source.size;

            ApplyLook();
            Sync();
        }

        // Guarded: the component can be switched on from outside after a Start that made no shadow.
        private void LateUpdate()
        {
            if (shadow != null) Sync();
        }

        // Inspector tweaks while playing land on the live shadow; in edit mode there is none yet.
        private void OnValidate()
        {
            if (shadow != null) ApplyLook();
        }

        // The shadow's own look: colour and offset. Pixels become local units through the sprite's PPU,
        // so "1 px" is one texel of this art whatever the import settings say.
        private void ApplyLook()
        {
            shadow.color = new Color(0f, 0f, 0f, alpha);
            float ppu = source.sprite != null ? source.sprite.pixelsPerUnit : 1f;
            shadow.transform.localPosition = new Vector3(offsetPixels.x / ppu, offsetPixels.y / ppu, 0f);
        }

        // Copy what shapes the silhouette and where it sorts. The sprite is compared first — assigning
        // it re-uploads the renderer even when nothing changed; the rest are plain field writes.
        private void Sync()
        {
            if (shadow.sprite != source.sprite) shadow.sprite = source.sprite;
            shadow.flipX = source.flipX;
            shadow.flipY = source.flipY;
            shadow.sortingLayerID = source.sortingLayerID;
            shadow.sortingOrder = source.sortingOrder - ordersBehind;
        }

        // How many sorting steps under its sprite the shadow goes: one, or — inside a SortingGroup — down past the
        // group's lowest art. A sprite with cut-outs (the house's windows and door) shows the layers drawn under it
        // through them, and those must cover the shadow, not the other way round. Where the sprite is the group's
        // lowest art (every other building), that is one step, as outside a group.
        public static int OrdersBehind(int sourceOrder, int lowestInGroup) =>
            Mathf.Max(1, sourceOrder - lowestInGroup + 1);

        // The lowest order of the art in this sprite's SortingGroup, other shadows left out; its own order outside a
        // group. Read once: the orders inside a visual are authored in the prefab.
        private int LowestOrderInGroup()
        {
            int lowest = source.sortingOrder;
            var group = GetComponentInParent<SortingGroup>();
            if (group == null) return lowest;

            foreach (var r in group.GetComponentsInChildren<SpriteRenderer>(true))
                if (!IsShadow(r)) lowest = Mathf.Min(lowest, r.sortingOrder);
            return lowest;
        }
    }
}
