using UnityEngine;

namespace LittlePeeps
{
    // The church's answer to a donation: its bell swings. Presentation only: it hears the ResourceSource next to
    // it pay and never writes to it, so removing this component leaves the mechanic untouched.
    //
    // Paid, not the hit itself: the bell says "that was a coin", so a hit that paid nothing — a tired unit's
    // bounce — leaves it still. The squash and the waves of every hit are BumpView's.
    //
    // A donation while the bell still swings carries the swing on from where it is and starts the count of swings
    // over: a crowd keeps the bell going, and no hit makes it jump back to the start.
    //
    // The bell is a layer cut out of the model — its opening is in the bell's frames, not in the model — so the
    // two never draw the same pixel twice (a sale tint is translucent). The renderer is authored with the bell at
    // rest, which is what the placement ghost and the construction blueprint show (the same prefab with this
    // behaviour off), and what the bell comes back to.
    [RequireComponent(typeof(ResourceSource))]
    public class ChurchView : MonoBehaviour
    {
        [Tooltip("The bell in its opening, above the Model. Author it with the bell at rest.")]
        [SerializeField] private SpriteRenderer bell;

        [Tooltip("One swing, in order: to one side, through the middle, to the other, back through the middle.")]
        [SerializeField] private Sprite[] swing;

        [Tooltip("Seconds each frame of the swing stays on screen.")]
        [SerializeField, Min(0.01f)] private float secondsPerFrame = 0.08f;

        [Tooltip("Whole swings per donation, before the bell comes to rest.")]
        [SerializeField, Min(1)] private int swings = 2;

        private const int AtRest = -1;

        private ResourceSource source;
        private Sprite rest;         // the sprite authored on the bell
        private bool ringing;
        private float rung;          // seconds into the swings

        private void Awake()
        {
            source = GetComponent<ResourceSource>();
            swing ??= new Sprite[0];
            if (bell != null) rest = bell.sprite;

            if (bell == null)
                Debug.LogError($"ChurchView on '{name}' has no bell assigned.", this);
            if (swing.Length == 0 || System.Array.IndexOf(swing, null) >= 0)
                Debug.LogError($"ChurchView on '{name}' has no swing frames, or an empty slot among them.", this);
        }

        private void OnEnable() { if (source != null) source.Paid += Ring; }

        private void OnDisable()
        {
            if (source != null) source.Paid -= Ring;
            ringing = false;
            Show(AtRest);
        }

        private void Ring()
        {
            if (swing.Length == 0) return;

            rung = ringing ? Mathf.Repeat(rung, secondsPerFrame * swing.Length) : 0f;
            ringing = true;
        }

        private void Update()
        {
            if (!ringing) return;

            int frame = FrameAt(rung, secondsPerFrame, swing.Length, swings);
            rung += Time.deltaTime;
            ringing = frame != AtRest;
            Show(frame);
        }

        private void Show(int frame)
        {
            if (bell != null) bell.sprite = frame == AtRest ? rest : swing[frame];
        }

        // The frame of the swing on screen `rung` seconds after the bell was set going; -1 = it has come to rest.
        public static int FrameAt(float rung, float secondsPerFrame, int frames, int swings)
        {
            int step = Mathf.FloorToInt(rung / secondsPerFrame);
            return step < frames * swings ? step % frames : AtRest;
        }
    }
}
