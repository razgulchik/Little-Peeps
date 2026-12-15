using System;
using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LittlePeeps
{
    // One build-panel tab button, spawned by BuildTabBar for each visible tab. Shows
    // whatever the prefab has slots for — a label, an icon, or both — and reports clicks to the tab bar,
    // which owns the selection.
    //
    // The root is the fixed layout/click slot: the container's Layout Group owns its position, so the
    // art lives on a `visual` child that slides right while the tab is hovered or open. Hover is read on
    // the fixed root, which keeps the sliding art from moving out from under the pointer and flickering.
    [RequireComponent(typeof(Button))]
    public class BuildTabUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;                 // optional: the tab's name
        [SerializeField] private Image iconImage;                // optional: the tab's icon
        [SerializeField] private GameObject selectedIndicator;   // optional: shown while this tab is open

        [Header("Slide")]
        [SerializeField] private RectTransform visual;           // child holding the art; the root stays put
        [SerializeField] private float slideOffset = 4f;         // px to the right while hovered or open
        [SerializeField, Min(0f)] private float slideDuration = 0.1f;
        [SerializeField] private Ease slideEase = Ease.OutQuad;

        [Tooltip("What the art's colours are multiplied by while the tab is locked (the first run locks the tabs " +
                 "it has no use for yet).")]
        [SerializeField] private Color lockedTint = new(0.5f, 0.5f, 0.5f, 1f);

        private bool hovered;
        private bool selected;
        private bool locked;
        private Graphic[] art;       // everything drawn under `visual`, and its authored colours
        private Color[] artColors;
        private float restX;   // the visual's authored x — the slide is an offset from it
        private MotionHandle slideMotion;

        private float TargetX => restX + ((hovered && !locked) || selected ? slideOffset : 0f);

        private void Reset()
        {
            button = GetComponent<Button>();
        }

        private void Awake()
        {
            if (visual != null) restX = visual.anchoredPosition.x;
        }

        // A slide cut short (the panel hidden mid-way) lands where it was going, not half-way.
        private void OnDisable()
        {
            CancelSlide();
            SetX(TargetX);
        }

        public void Init(BuildTab tab, int index, Action<int> onClick)
        {
            if (label != null) label.text = tab.name;
            if (iconImage != null)
            {
                iconImage.sprite = tab.icon;
                iconImage.enabled = tab.icon != null;   // no sprite would draw a white square
            }

            if (button == null) button = GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke(index));

            SetSelected(false);
        }

        public void SetSelected(bool value)
        {
            selected = value;
            if (selectedIndicator != null) selectedIndicator.SetActive(value);
            Slide();
        }

        // Dimmed, deaf to the click, and still under the pointer.
        public void SetLocked(bool value)
        {
            if (locked == value) return;
            locked = value;
            if (button != null) button.interactable = !value;

            if (art == null)
            {
                art = visual != null ? visual.GetComponentsInChildren<Graphic>(true) : Array.Empty<Graphic>();
                artColors = Array.ConvertAll(art, graphic => graphic.color);
            }
            for (int i = 0; i < art.Length; i++)
                art[i].color = value ? artColors[i] * lockedTint : artColors[i];
            Slide();
        }

        // Leaving normal play with the pointer resting on a tab: the hidden panel may never be told the
        // pointer left, so the panel drops the hover itself and the tab snaps to where it belongs.
        public void ResetHover()
        {
            hovered = false;
            CancelSlide();
            SetX(TargetX);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Slide();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            Slide();
        }

        // Unscaled time, like the cards' motion: UI motion must not slow down or stop with the game's clock.
        private void Slide()
        {
            if (visual == null) return;
            CancelSlide();

            float from = visual.anchoredPosition.x;
            float to = TargetX;
            if (slideDuration <= 0f || Mathf.Approximately(from, to))
            {
                SetX(to);
                return;
            }

            slideMotion = LMotion.Create(from, to, slideDuration)
                .WithEase(slideEase)
                .WithScheduler(MotionScheduler.InitializationIgnoreTimeScale)
                .Bind(SetX);
        }

        private void SetX(float x)
        {
            if (visual == null) return;
            Vector2 position = visual.anchoredPosition;
            position.x = Mathf.Round(x);   // whole UI pixels, as the cards snap theirs
            visual.anchoredPosition = position;
        }

        private void CancelSlide()
        {
            if (slideMotion.IsActive()) slideMotion.Cancel();
            slideMotion = default;
        }
    }
}
