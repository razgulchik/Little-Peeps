using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The watermill's life on screen: its wheel turning in the river, and crates piling up in its yard as the
    // sacks are ground. Presentation only: reads Mill.Stored every frame and never writes to it, so removing
    // this component leaves the mechanic untouched. Sits on the mill's root, next to Mill, like every view;
    // the renderers it drives are wired in.
    //
    // Every spot's art (WaterSideVisual: one root per spot, one shown) has a wheel and a yard of its own. The
    // view drives all of them, shown root or not, the SluiceView way: the spot is decided when the mill lands
    // and may be decided again when the river next to it changes, and the hidden ones cost next to nothing.
    //
    // The wheel is a layer over the model, cut out of it, so the two never draw the same pixel twice (a sale
    // tint is translucent). Its frames turn it by a fixed step; it turns whether the mill grinds or stands full.
    // Each mill starts at its own point of the turn, so two mills side by side do not turn in step.
    //
    // A yard holds as many crates as are drawn in its art, and that many mean a FULL mill: the first sack
    // already brings a crate, the last crate comes only with the last sack (CratesFor). Each crate is a clone
    // of a template, set down on a spot of its own inside the yard's area, on the pixel grid, as far from the
    // others as a few tries find — the GoosePenView way. A small yard makes them pile up; the yard's
    // SortingGroup sorts them by height, so the lower crate stands in front. When the sacks are taken, the
    // crates go, and the next ones find new spots.
    //
    // Authored for the cold state, which the placement ghost and the construction blueprint show (the same
    // prefab with this behaviour off): the wheel's first frame on, the crate templates off — a still wheel and
    // an empty yard. The clones are made at Start, which a disabled behaviour never reaches; made all at once,
    // before anyone can hover the mill, so the sale tint, which remembers every renderer it finds, finds them.
    public class MillView : MonoBehaviour
    {
        [Serializable]
        private class Wheel
        {
            [Tooltip("The wheel layer of one spot's art, next to its Model: same canvas and pivot, above it.")]
            public SpriteRenderer renderer;

            [Tooltip("The wheel turning, in order. The first is the one authored on the renderer.")]
            public Sprite[] frames;
        }

        [Serializable]
        private class Yard
        {
            [Tooltip("Inactive child cloned once per crate: the sprite and the sorting are authored on it. " +
                     "Its pivot is the crate's bottom-left corner.")]
            public SpriteRenderer crateTemplate;

            [Tooltip("Where a crate's pivot may stand, in the template's parent's space (world units). The yellow " +
                     "frame in the Scene view. Shape it to the yard in the art.")]
            public Rect area;

            [Tooltip("Crates in a full yard — as many as the art has room for.")]
            [Min(1)] public int crates = 3;

            [NonSerialized] public SpriteRenderer[] clones;
            [NonSerialized] public int shown;
        }

        [Tooltip("One per spot's art.")]
        [SerializeField] private Wheel[] wheels;

        [Tooltip("Seconds each frame of the wheel stays on screen.")]
        [SerializeField, Min(0.01f)] private float secondsPerFrame = 0.09f;

        [Tooltip("One per spot's art.")]
        [SerializeField] private Yard[] yards;

        // Samples per new crate: the one furthest from the crates already down wins, so they spread out.
        private const int SpotTries = 6;

        private Mill mill;
        private float startTime;     // Time.time this mill's wheel counts its turn from
        private int tick = -1;       // the wheel step on screen, so renderers are only touched on change
        private int sacks;           // the sacks the yards show

        // Crates on screen for `stored` sacks: none for none, all of them only when full, the rest spread
        // evenly in between — the first sack already shows one.
        public static int CratesFor(int stored, int capacity, int crates)
        {
            if (stored <= 0 || crates <= 0) return 0;
            if (stored >= capacity || capacity <= 1) return crates;
            return 1 + (stored - 1) * (crates - 1) / (capacity - 1);
        }

        private void Awake()
        {
            mill = GetComponentInParent<Mill>();
            if (mill == null)
                Debug.LogError($"MillView on '{name}' has no Mill above it in the hierarchy.", this);
            wheels ??= new Wheel[0];
            yards ??= new Yard[0];
        }

        private void Start()
        {
            // Anywhere in a long stretch of turns, so every mill is at its own point of the wheel.
            startTime = Time.time - UnityEngine.Random.Range(0f, 64f) * secondsPerFrame;

            foreach (var yard in yards)
            {
                if (yard?.crateTemplate == null) continue;
                yard.clones = new SpriteRenderer[yard.crates];
                for (int i = 0; i < yard.crates; i++)
                    yard.clones[i] = Instantiate(yard.crateTemplate, yard.crateTemplate.transform.parent);
            }
        }

        private void Update()
        {
            TurnWheels();
            if (mill != null && mill.Stored != sacks)
            {
                sacks = mill.Stored;
                foreach (var yard in yards)
                    if (yard?.clones != null) Show(yard, CratesFor(sacks, mill.Capacity, yard.crates));
            }
        }

        private void TurnWheels()
        {
            int now = Mathf.FloorToInt((Time.time - startTime) / secondsPerFrame);
            if (now == tick) return;

            tick = now;
            foreach (var wheel in wheels)
                if (wheel?.renderer != null && wheel.frames != null && wheel.frames.Length > 0)
                    wheel.renderer.sprite = wheel.frames[tick % wheel.frames.Length];
        }

        private static void Show(Yard yard, int count)
        {
            for (int i = yard.shown; i < count; i++)
            {
                var crate = yard.clones[i];
                crate.transform.localPosition = PickSpot(yard, i);
                crate.gameObject.SetActive(true);
            }
            for (int i = count; i < yard.shown; i++) yard.clones[i].gameObject.SetActive(false);

            yard.shown = count;
        }

        private static Vector3 PickSpot(Yard yard, int index)
        {
            Vector2 best = Sample(yard);
            float bestDistance = -1f;
            for (int t = 0; t < SpotTries; t++)
            {
                Vector2 candidate = Sample(yard);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < index; i++)
                    nearest = Mathf.Min(nearest, (candidate - (Vector2)yard.clones[i].transform.localPosition).sqrMagnitude);
                if (nearest > bestDistance)
                {
                    bestDistance = nearest;
                    best = candidate;
                }
            }
            return best;
        }

        private static Vector2 Sample(Yard yard)
        {
            var sprite = yard.crateTemplate.sprite;
            float ppu = sprite != null ? sprite.pixelsPerUnit : 16f;
            return new Vector2(
                Mathf.Round(UnityEngine.Random.Range(yard.area.xMin, yard.area.xMax) * ppu) / ppu,
                Mathf.Round(UnityEngine.Random.Range(yard.area.yMin, yard.area.yMax) * ppu) / ppu);
        }

        // The yard of the shown spot only: six frames on top of each other say nothing.
        private void OnDrawGizmosSelected()
        {
            if (yards == null) return;

            Gizmos.color = Color.yellow;
            foreach (var yard in yards)
            {
                var parent = yard?.crateTemplate != null ? yard.crateTemplate.transform.parent : null;
                if (parent == null || !parent.gameObject.activeInHierarchy) continue;

                Gizmos.matrix = parent.localToWorldMatrix;
                Gizmos.DrawWireCube(yard.area.center, yard.area.size);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
