using UnityEngine;

namespace RepairTown
{
    // Opens a modal with a short scale-and-fade instead of popping in. The first child is the card.
    public sealed class PanelPop : MonoBehaviour
    {
        private const float Duration = 0.18f;
        private RectTransform card;
        private CanvasGroup group;
        private Vector3 baseScale;
        private float startedAt;
        private bool running;

        private void OnEnable()
        {
            if (transform.childCount == 0) return;
            card = transform.GetChild(0) as RectTransform;
            if (card == null) return;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            // Layout code may change the card scale while the panel is closed, so read it on every open.
            baseScale = card.localScale;
            startedAt = Time.unscaledTime;
            running = true;
            Apply(0f);
        }

        private void OnDisable()
        {
            if (running) Finish();
        }

        private void Update()
        {
            if (!running) return;
            float t = (Time.unscaledTime - startedAt) / Duration;
            if (t >= 1f) Finish();
            else Apply(t);
        }

        private void Apply(float t)
        {
            // Ease-out with a slight overshoot.
            float u = t - 1f;
            float ease = 1f + 2.2f * u * u * u + 1.2f * u * u;
            card.localScale = baseScale * Mathf.LerpUnclamped(0.88f, 1f, ease);
            group.alpha = Mathf.Lerp(0.2f, 1f, t);
        }

        private void Finish()
        {
            running = false;
            if (card != null) card.localScale = baseScale;
            if (group != null) group.alpha = 1f;
        }
    }
}
