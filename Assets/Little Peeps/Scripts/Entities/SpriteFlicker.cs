using UnityEngine;

namespace LittlePeeps
{
    // A fire that won't keep still: while its renderer is on, it shows one of a row of frames, from the dimmest to
    // the brightest, as the noise moves. Presentation only, and only the frame — who lights the fire and puts it
    // out (switches the renderer on and off) is the building's own view: ForgeHeatView for the forge's overheat,
    // BloomeryView for the furnace's embers. So the two never argue over the renderer.
    //
    // The frames are sprites, never a colour: the pixels stay the art's, a tint (the sell hover) is not fought
    // over, and an owner that fades the renderer's alpha (the forge's overlays as it cools) fades whatever frame is
    // showing. The brightest frame is the art as drawn and burns most of the time (Steadiness); the ones before it
    // are the dips. Author the renderer with the brightest.
    //
    // Each fire reads its own row of the noise, so two fires — the furnace's two embers, two forges — never
    // flicker in step. The placement ghost is the prefab with every behaviour disabled: it keeps the authored
    // sprite. A house's candle (HouseView) flickers by the same rule, FlickerLevel, with its own fading around it.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteFlicker : MonoBehaviour
    {
        [Tooltip("The frames from dimmest to brightest. The brightest burns most of the time; the others are the " +
                 "dips, the deeper the rarer.")]
        [SerializeField] private Sprite[] frames;

        [Tooltip("Roughly the share of the time the fire burns at its brightest. 1 = steady, never flickers.")]
        [SerializeField, Range(0f, 1f)] private float steadiness = 0.5f;

        [Tooltip("How fast the fire wavers. Higher = more nervous.")]
        [SerializeField, Min(0.01f)] private float flickerSpeed = 4f;

        [Tooltip("Shortest time a frame is shown, seconds — so the fire does not chatter between two frames " +
                 "frame to frame.")]
        [SerializeField, Min(0f)] private float minHold = 0.06f;

        private SpriteRenderer fire;
        private int shown = -1;      // the frame shown, -1 = none chosen yet
        private float nextChange;    // Time.time from which the frame may change again
        private float noiseRow;      // this fire's own row of the noise

        private void Awake()
        {
            fire = GetComponent<SpriteRenderer>();
            noiseRow = Random.value * 100f;
            frames ??= new Sprite[0];

            if (frames.Length == 0)
                Debug.LogError($"SpriteFlicker on '{name}' has no frames.", this);
            else if (System.Array.IndexOf(frames, null) >= 0)
                Debug.LogError($"SpriteFlicker on '{name}' has an empty slot among its frames.", this);
        }

        private void Update()
        {
            if (!fire.enabled || frames.Length == 0 || Time.time < nextChange) return;

            int brightest = frames.Length - 1;
            int goal = FlickerLevel(Mathf.PerlinNoise(noiseRow, Time.time * flickerSpeed), brightest, 0, steadiness);
            if (goal == shown) return;

            shown = goal;
            if (frames[goal] != null) fire.sprite = frames[goal];
            nextChange = Time.time + minHold;
        }

        // The level a flame burns at for a noise value 0..1: the brightest while the noise is in the top
        // `steadiness` of its range, and down to `firstFlicker` as it falls from there toward 0.
        public static int FlickerLevel(float noise, int brightest, int firstFlicker, float steadiness)
        {
            int dips = brightest - firstFlicker;   // how many levels the flame can dip
            float full = 1f - steadiness;          // the noise from here up burns at the brightest
            if (dips <= 0 || noise >= full) return brightest;

            float depth = (full - Mathf.Max(0f, noise)) / full;   // 0 just under `full` .. 1 at noise 0
            return brightest - Mathf.Clamp(Mathf.CeilToInt(depth * dips), 1, dips);
        }
    }
}
