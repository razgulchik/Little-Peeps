using LitMotion;
using UnityEngine;

namespace LittlePeeps
{
    // Shows and hides one CanvasGroup, either at once or as a fade over real time — the menus fade while the
    // game is frozen, so the scaled clock would never move them. Optionally the group also drifts by `slide`
    // canvas pixels as it goes: it leaves toward that offset and arrives from it.
    //
    // It can also POP in: at full strength at once, growing from nothing about its middle along a curve that may
    // overshoot — for a panel that is news, rather than one coming back.
    //
    // Clicks follow the TARGET, not the alpha: a group on its way in takes clicks at once, one on its way out
    // stops taking them at once, so a fading panel never swallows or loses a click it should not.
    //
    // Owned by whoever owns the group — a UIVisibility row, or a window that sets its own visibility — and by
    // nobody else, for the rule UIVisibility states: two owners overwrite each other.
    public sealed class CanvasGroupFader
    {
        private readonly CanvasGroup group;
        private readonly RectTransform rect;
        private readonly Vector2 rest;          // where the group sits when shown, as authored
        private readonly Vector3 restScale;     // and its size
        private bool popping;                   // a pop is under way: the size is off restScale
        private MotionHandle motion;
        private float shown;                    // 0 hidden .. 1 shown — the alpha, and how far along the slide is
        private Vector2 slide;

        public bool Visible { get; private set; }

        // Takes the group as it stands (authored alpha and position) as the starting point.
        public CanvasGroupFader(CanvasGroup group)
        {
            this.group = group;
            rect = group != null ? group.transform as RectTransform : null;
            rest = rect != null ? rect.anchoredPosition : Vector2.zero;
            restScale = rect != null ? rect.localScale : Vector3.one;
            shown = group != null ? group.alpha : 0f;
            Visible = shown > 0f;
        }

        // At once: the boot, and switches that are not a change of screen (the build panel's own button).
        public void Set(bool visible)
        {
            Stop();
            Visible = visible;
            ApplyClicks();
            Apply(visible ? 1f : 0f);
        }

        // Over `duration` real seconds after `delay`; a zero duration is Set. Starts from wherever the group
        // is, so a fade interrupted halfway turns round instead of jumping.
        public void Fade(bool visible, float duration, float delay = 0f, Vector2 slide = default)
        {
            float target = visible ? 1f : 0f;
            if (visible == Visible && (motion.IsActive() || Mathf.Approximately(shown, target))) return;

            if (duration <= 0f)
            {
                this.slide = slide;
                Set(visible);
                return;
            }

            Stop();
            Visible = visible;
            this.slide = slide;
            ApplyClicks();

            motion = LMotion.Create(shown, target, duration)
                            .WithDelay(Mathf.Max(0f, delay))
                            .WithEase(Ease.OutCubic)
                            .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                            .Bind(Apply);
        }

        // Shown over `duration` real seconds by its size alone: `scale` is the share of its own size it has across
        // the pop (0..1), and ends at 1. Nothing happens to a group that is shown already, or on its way in.
        public void Pop(float duration, AnimationCurve scale)
        {
            if (Visible) return;
            if (duration <= 0f || rect == null || scale == null)
            {
                Set(true);
                return;
            }

            Stop();
            Visible = true;
            slide = Vector2.zero;
            ApplyClicks();
            Apply(1f);

            popping = true;
            ApplyScale(scale.Evaluate(0f));
            motion = LMotion.Create(0f, 1f, duration)
                            .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                            .WithOnComplete(EndPop)
                            .Bind(t => ApplyScale(scale.Evaluate(t)));
        }

        private void EndPop()
        {
            popping = false;
            ApplyScale(1f);
        }

        // About the group's middle, wherever its pivot is: a panel anchored by its corner would otherwise grow out
        // of that corner.
        private void ApplyScale(float share)
        {
            if (rect == null) return;

            rect.localScale = restScale * share;
            Vector2 pivotToMiddle = Vector2.Scale((new Vector2(0.5f, 0.5f) - rect.pivot) * rect.rect.size, restScale);
            rect.anchoredPosition = rest + pivotToMiddle * (1f - share);
        }

        private void ApplyClicks()
        {
            if (group == null) return;

            group.interactable = Visible;
            group.blocksRaycasts = Visible;
        }

        private void Apply(float value)
        {
            shown = value;
            if (group == null) return;

            group.alpha = value;
            // Only a group that slides is moved: the rest may be placed by a layout group, which owns its position.
            if (rect != null && slide != Vector2.zero) rect.anchoredPosition = rest + slide * (1f - value);
        }

        private void Stop()
        {
            if (motion.IsActive()) motion.Cancel();
            if (popping) EndPop();   // cut short: never left part-grown
        }
    }
}
