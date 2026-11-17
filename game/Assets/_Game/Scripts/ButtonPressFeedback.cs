using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RepairTown
{
    // Pushes a button down onto its shadow while pressed, so every tap feels physical.
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Depth = 3f;
        private RectTransform rect;
        private Shadow shadow;
        private Selectable selectable;
        private bool pressed;
        private Vector2 restPosition;
        private Vector2 restShadow;

        private void Awake()
        {
            rect = (RectTransform)transform;
            shadow = GetComponent<Shadow>();
            selectable = GetComponent<Selectable>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pressed || (selectable != null && !selectable.IsInteractable())) return;
            pressed = true;
            restPosition = rect.anchoredPosition;
            rect.anchoredPosition = restPosition + new Vector2(0f, -Depth);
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
            rect.anchoredPosition = restPosition;
            if (shadow != null) shadow.effectDistance = restShadow;
        }
    }
}
