using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RacingGame
{
    /// <summary>
    /// Adds responsive visual scale bounce and UI audio cues to buttons on hover and press.
    /// Runs on unscaled time so it works smoothly in menus and pause screens. A click sounds only when the
    /// action itself stayed silent (a purchase, an equip or a screen change already has its own cue), and a
    /// press on a button that cannot act knocks dully instead.
    /// </summary>
    public sealed class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private float hoverScale = 1.008f;
        [SerializeField] private float pressScale = 0.985f;
        [SerializeField] private float smoothSpeed = 16f;
        [SerializeField] private bool playSound = true;

        private Vector3 baseScale = Vector3.one;
        private Vector3 targetScale = Vector3.one;
        private bool isHovered;
        private bool isPressed;
        private Selectable button;
        private Outline focusRing;

        private void Awake()
        {
            baseScale = transform.localScale;
            targetScale = baseScale;
            button = GetComponent<Selectable>();
            // Listeners run in the order added; the factory adds the action first, so its own cue is already known here.
            if (button is Button press) press.onClick.AddListener(ClickCue);
        }

        private void ClickCue()
        {
            if (!playSound) return;
            var player = SfxPlayer.Instance;
            if (player.LastUiFrame != Time.frameCount) player.PlayUi(SfxSynth.UiClick, 0.7f);
        }

        private void OnEnable()
        {
            transform.localScale = baseScale;
            targetScale = baseScale;
            isHovered = false;
            isPressed = false;
            if (focusRing != null) focusRing.enabled = EventSystem.current?.currentSelectedGameObject == gameObject;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, 1f - Mathf.Exp(-smoothSpeed * dt));
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            isHovered = true;
            UpdateTarget();
            // A finger touching a button is about to press it: the click alone is enough.
            if (playSound && !(eventData is ExtendedPointerEventData touch && touch.pointerType == UIPointerType.Touch))
                SfxPlayer.Instance.PlayUi(SfxSynth.UiHover, 0.5f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            isPressed = false;
            UpdateTarget();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            isPressed = true;
            UpdateTarget();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
            UpdateTarget();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (playSound && button != null && !button.interactable && eventData.button == PointerEventData.InputButton.Left)
                SfxPlayer.Instance.PlayUi(SfxSynth.UiDead, 0.6f);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (button != null && !button.interactable) return;
            // Keyboard and gamepad focus moves tick like a hover; focus restored by a screen rebuild stays quiet.
            if (playSound && eventData is AxisEventData) SfxPlayer.Instance.PlayUi(SfxSynth.UiHover, 0.5f);
            if (button != null && button.navigation.mode != Navigation.Mode.None && button.targetGraphic != null)
            {
                if (focusRing == null)
                {
                    focusRing = button.targetGraphic.gameObject.AddComponent<Outline>();
                    focusRing.effectColor = new Color(0.84f, 0.91f, 1f);
                    focusRing.effectDistance = new Vector2(3f, -3f);
                }
                focusRing.enabled = true;
            }
            isHovered = true;
            UpdateTarget();
            // Keep keyboard/gamepad focus visible inside the native scrolling lists.
            var scroll = GetComponentInParent<ScrollRect>();
            if (scroll == null) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, (RectTransform)transform);
            var view = scroll.viewport.rect;
            float delta = bounds.min.y < view.yMin ? view.yMin - bounds.min.y : bounds.max.y > view.yMax ? view.yMax - bounds.max.y : 0f;
            float range = scroll.content.rect.height - view.height;
            if (range > 0f) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - delta / range);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            if (focusRing != null) focusRing.enabled = false;
            isHovered = false;
            isPressed = false;
            UpdateTarget();
        }

        private void UpdateTarget()
        {
            if (button != null && !button.interactable)
            {
                targetScale = baseScale;
                return;
            }

            if (isPressed)
                targetScale = baseScale * pressScale;
            else if (isHovered)
                targetScale = baseScale * hoverScale;
            else
                targetScale = baseScale;
        }
    }
}
