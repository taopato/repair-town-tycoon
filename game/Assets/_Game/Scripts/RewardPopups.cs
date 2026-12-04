using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Gold "+24" labels that rise from a finished repair and fade out. A fixed pool, no allocations per job.
    public sealed class RewardPopups
    {
        private const int PoolSize = 10;
        private const float Lifetime = 1.15f;
        private readonly RectTransform canvasRoot;
        private readonly Camera camera;
        private readonly Text[] labels = new Text[PoolSize];
        private readonly Vector3[] origins = new Vector3[PoolSize];
        private readonly float[] bornAt = new float[PoolSize];
        private int next;
        private readonly System.Func<bool> isBlocked;

        public RewardPopups(RectTransform canvasRoot, Camera camera, Font font, System.Func<bool> isBlocked)
        {
            this.canvasRoot = canvasRoot;
            this.camera = camera;
            this.isBlocked = isBlocked;
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject obj = new GameObject("Reward popup", typeof(RectTransform), typeof(Text), typeof(Outline));
                obj.transform.SetParent(canvasRoot, false);
                RectTransform rect = obj.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(240f, 64f);
                Text text = obj.GetComponent<Text>();
                text.font = font;
                text.fontSize = 40;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = new Color(1f, 0.84f, 0.22f);
                text.raycastTarget = false;
                Outline outline = obj.GetComponent<Outline>();
                outline.effectColor = new Color(0.25f, 0.14f, 0.02f, 0.9f);
                outline.effectDistance = new Vector2(2f, -2f);
                obj.SetActive(false);
                labels[i] = text;
            }
        }

        public void Show(Vector3 worldPosition, string message)
        {
            if (isBlocked()) return;
            int slot = next;
            next = (next + 1) % PoolSize;
            labels[slot].text = message;
            origins[slot] = worldPosition;
            bornAt[slot] = Time.time;
            labels[slot].gameObject.SetActive(true);
            labels[slot].transform.SetAsLastSibling();
            Place(slot, 0f);
        }

        public void Clear()
        {
            foreach (Text label in labels) label.gameObject.SetActive(false);
        }

        public void Tick()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (!labels[i].gameObject.activeSelf) continue;
                float t = (Time.time - bornAt[i]) / Lifetime;
                if (t >= 1f) { labels[i].gameObject.SetActive(false); continue; }
                Place(i, t);
            }
        }

        private void Place(int slot, float t)
        {
            Vector3 screen = camera.WorldToScreenPoint(origins[slot] + Vector3.up * (1.1f * t));
            bool visible = screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
            labels[slot].enabled = visible;
            if (!visible) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, null, out Vector2 local);
            RectTransform rect = (RectTransform)labels[slot].transform;
            rect.anchoredPosition = local;
            float pop = t < 0.12f ? Mathf.Lerp(0.5f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.12f) / 0.1f));
            rect.localScale = Vector3.one * pop;
            Color c = labels[slot].color;
            c.a = 1f - t * t;
            labels[slot].color = c;
        }
    }
}
