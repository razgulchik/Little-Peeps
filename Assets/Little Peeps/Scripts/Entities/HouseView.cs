using UnityEngine;

namespace LittlePeeps
{
    // Life signs of a house: while anyone rests inside, a candle burns in the windows, a far light glows deep in
    // the doorway and smoke rises from the chimney; an empty house is dark and cold. Only a view — it reads the
    // house's Spawner (IsOccupied) every frame and changes nothing in the game.
    //
    // The light is a layer in the middle of three, kept in order by the Visual's SortingGroup: the insides (the
    // dark of the windows and the doorway) at the bottom, the light over them, the house with its windows and
    // door cut out on top. So the light shows only through the cut-outs. It is a row of sprites from dim to
    // bright, never a colour: the pixels stay the art's, and a tint (the sell hover) is not fought over. Lit, it
    // flickers over the brightest levels like a candle; it comes up through the levels when someone comes in and
    // goes down through them when the last one leaves.
    //
    // Cold state rule (as ForgeHeatView): in the prefab the light renderer is OFF and the smoke's Play On Awake is
    // off. The placement ghost is the prefab with this view disabled and a site's blueprint copies only the
    // enabled renderers, so both show a dark, cold house.
    [RequireComponent(typeof(Spawner))]
    public class HouseView : MonoBehaviour
    {
        private const int Off = -1;

        [Header("Light")]
        [Tooltip("The light layer between the insides and the house sprite, inside the Visual's SortingGroup. " +
                 "Its renderer is OFF in the prefab — the view switches it on.")]
        [SerializeField] private SpriteRenderer windowLight;

        [Tooltip("The light from dimmest to brightest. The candle flickers over the last Flicker Levels of them; " +
                 "the ones below are only passed through while the light comes up or goes out.")]
        [SerializeField] private Sprite[] lightLevels;

        [Tooltip("How many of the brightest levels the candle flickers over.")]
        [SerializeField, Min(1)] private int flickerLevels = 3;

        [Tooltip("Roughly the share of the time the candle burns at its brightest. 1 = steady, never flickers.")]
        [SerializeField, Range(0f, 1f)] private float steadiness = 0.5f;

        [Tooltip("How fast the candle wavers. Higher = more nervous.")]
        [SerializeField, Min(0.01f)] private float flickerSpeed = 3f;

        [Tooltip("Shortest time a level is shown while flickering, seconds — so the candle does not chatter " +
                 "between two levels frame to frame.")]
        [SerializeField, Min(0f)] private float minHold = 0.06f;

        [Tooltip("Seconds per level while the light comes up or goes out.")]
        [SerializeField, Min(0.01f)] private float fadeStep = 0.08f;

        [Header("Smoke")]
        [Tooltip("Looping ParticleSystem at the chimney with Play On Awake OFF. Played while anyone is inside; " +
                 "when the house empties it stops emitting, and the puffs in flight finish on their own.")]
        [SerializeField] private ParticleSystem smoke;

        private Spawner spawner;
        private int level = Off;     // the light level shown, Off = renderer off
        private float nextChange;    // Time.time from which the level may change again
        private float noiseRow;      // this house's own row of the noise, so houses don't flicker in step
        private bool smoking;        // whether the smoke was last told to play, so Play / Stop fire once

        private int Brightest => lightLevels.Length - 1;
        private int FirstFlicker => Mathf.Max(0, lightLevels.Length - flickerLevels);

        private void Awake()
        {
            spawner = GetComponent<Spawner>();
            noiseRow = Random.value * 100f;
            lightLevels ??= new Sprite[0];

            if (windowLight == null)
                Debug.LogError($"HouseView on '{name}' has no window light renderer assigned.", this);
            else if (lightLevels.Length == 0)
                Debug.LogError($"HouseView on '{name}' has no light level sprites.", this);
            else
                windowLight.enabled = false;

            if (smoke != null) PrepareSmoke();
        }

        // Authored silent, started by the view: a ghost or a blueprint must not smoke.
        private void PrepareSmoke()
        {
            var main = smoke.main;
            if (main.playOnAwake)
                Debug.LogError($"HouseView on '{name}': the smoke '{smoke.name}' has Play On Awake on; turn it " +
                               "off — the view starts it when someone comes in, and the ghost must not smoke.", smoke);
            if (!main.loop)
                Debug.LogError($"HouseView on '{name}': the smoke '{smoke.name}' must be Looping — a one-shot " +
                               "system stops itself after its Duration, with the house still lived in.", smoke);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Update()
        {
            bool occupied = spawner.IsOccupied;
            ApplySmoke(occupied);
            if (windowLight != null && lightLevels.Length > 0) ApplyLight(occupied);
        }

        private void ApplySmoke(bool occupied)
        {
            if (smoke == null || occupied == smoking) return;
            smoking = occupied;
            if (occupied) smoke.Play();
            else smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void ApplyLight(bool occupied)
        {
            if (Time.time < nextChange) return;

            int goal = occupied
                ? FlickerLevel(Mathf.PerlinNoise(noiseRow, Time.time * flickerSpeed), Brightest, FirstFlicker, steadiness)
                : Off;
            if (goal == level) return;

            // Coming up or going out, the light walks the levels one at a time; lit, it jumps where the candle is.
            bool fading = !occupied || level < FirstFlicker;
            Show(fading ? level + (goal > level ? 1 : -1) : goal);
            nextChange = Time.time + (fading ? fadeStep : minHold);
        }

        private void Show(int newLevel)
        {
            level = newLevel;
            windowLight.enabled = level != Off;
            if (level != Off) windowLight.sprite = lightLevels[level];
        }

        // The level the candle burns at for a noise value 0..1: the brightest while the noise is in the top
        // `steadiness` of its range, and down to `firstFlicker` as it falls from there toward 0.
        public static int FlickerLevel(float noise, int brightest, int firstFlicker, float steadiness)
        {
            int dips = brightest - firstFlicker;   // how many levels the candle can dip
            float full = 1f - steadiness;          // the noise from here up burns at the brightest
            if (dips <= 0 || noise >= full) return brightest;

            float depth = (full - Mathf.Max(0f, noise)) / full;   // 0 just under `full` .. 1 at noise 0
            return brightest - Mathf.Clamp(Mathf.CeilToInt(depth * dips), 1, dips);
        }
    }
}
