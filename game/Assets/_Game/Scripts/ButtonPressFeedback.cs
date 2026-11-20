using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RepairTown
{
    // Presses the label down and flattens the shadow; the button itself stays put so taps always land.
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Depth = 3f;
        private RectTransform label;
        private Shadow shadow;
        private Selectable selectable;
        private bool pressed;
        private Vector2 restPosition;
        private Vector2 restShadow;

        private void Awake()
        {
            label = transform.childCount > 0 ? transform.GetChild(0) as RectTransform : null;
            shadow = GetComponent<Shadow>();
            selectable = GetComponent<Selectable>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pressed || (selectable != null && !selectable.IsInteractable())) return;
            if (label == null && transform.childCount > 0) label = transform.GetChild(0) as RectTransform;
            pressed = true;
            Haptics.Tap();
            if (label != null)
            {
                restPosition = label.anchoredPosition;
                label.anchoredPosition = restPosition + new Vector2(0f, -Depth);
            }
            if (shadow == null) return;
            restShadow = shadow.effectDistance;
            shadow.effectDistance = new Vector2(restShadow.x, restShadow.y + Depth * 0.7f);
        }

        public void OnPointerUp(PointerEventData eventData) { Release(); }

        public void OnPointerExit(PointerEventData eventData) { Release(); }

        private void OnDisable() { Release(); }

        private void Release()
        {
            if (!pressed) return;
            pressed = false;
            if (label != null) label.anchoredPosition = restPosition;
            if (shadow != null) shadow.effectDistance = restShadow;
        }
    }
}
