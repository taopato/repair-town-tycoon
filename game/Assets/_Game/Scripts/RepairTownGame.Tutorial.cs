using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // First-session guide: a pulsing ring and a bouncing arrow show a new player the Manage button,
    // then the first upgrade they can afford. It ends after that first purchase (save.guideDone).
    public sealed partial class RepairTownGame
    {
        private RectTransform guideRing, guideArrow;
        private Button guideTarget;
        private bool guideOnRow;
        private static Sprite ringSprite, arrowSprite;

        private void BuildGuide()
        {
            // Players who already bought an upgrade do not need the guide.
            if (save.appliances.stations > 1 || save.appliances.speedLevel > 0 || save.appliances.queueLevel > 0 || save.phones.unlocked) save.guideDone = true;
            if (save.guideDone || smokeMode || renderMode) return; // no guide in tests and store screenshots
            guideRing = GuideImage("Guide ring", RingSprite(), new Color(1f, 0.82f, 0.22f));
            guideArrow = GuideImage("Guide arrow", ArrowSprite(), new Color(1f, 0.82f, 0.22f));
            guideArrow.gameObject.AddComponent<Shadow>().effectColor = new Color(0.05f, 0.1f, 0.15f, 0.6f);
        }

        private RectTransform GuideImage(string name, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(safeRoot, false);
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            obj.SetActive(false);
            return obj.GetComponent<RectTransform>();
        }

        private void TickGuide()
        {
            if (guideRing == null) return;
            if (save.guideDone) { ShowGuide(null, false); return; }
            bool panelOpen = upgradesPanel.activeSelf;
            if (panelOpen && upgradePurchasesWhileOpen > 0)
            {
                save.guideDone = true;
                MarkSaveDirty();
                Haptics.Success();
                ShowGuide(null, false);
                Destroy(guideRing.gameObject);
                Destroy(guideArrow.gameObject);
                guideRing = guideArrow = null;
                return;
            }
            bool blocked = settingsPanel.activeSelf || workerPanel.activeSelf || goalsPanel.activeSelf || rewardsPanel.activeSelf
                || cityPanel.activeSelf || investmentPanel.activeSelf || MonetizationPanelOpen() || photoMode || (ratePanel != null && ratePanel.activeSelf);
            Button target = null;
            bool row = false;
            if (!blocked && panelOpen)
            {
                foreach (string key in new[] { "station", "speed", "queue" })
                    if (buttons.TryGetValue(key, out Button candidate) && candidate.gameObject.activeInHierarchy && candidate.interactable) { target = candidate; row = true; break; }
            }
            else if (!blocked && save.hintManageShown)
            {
                buttons.TryGetValue(UsePortraitLayout ? "mobileManage" : "upgrades", out target);
                if (target != null && !target.gameObject.activeInHierarchy) target = null;
            }
            ShowGuide(target, row);
            if (guideTarget == null) return;
            float t = Time.unscaledTime;
            guideRing.localScale = Vector3.one * (1f + 0.10f * Mathf.Sin(t * 5f));
            if (!guideOnRow) guideArrow.anchoredPosition = new Vector2(0f, ((RectTransform)guideTarget.transform).rect.height * 0.5f + 46f + 10f * Mathf.Abs(Mathf.Sin(t * 4f)));
        }

        // The guide lives inside the target, so it follows the layout and is drawn above the button.
        private void ShowGuide(Button target, bool row)
        {
            if (target == guideTarget && row == guideOnRow) return;
            guideTarget = target;
            guideOnRow = row;
            if (guideRing == null) return;
            bool show = target != null;
            guideRing.gameObject.SetActive(show);
            guideArrow.gameObject.SetActive(show && !row);
            if (!show) return;
            RectTransform box = (RectTransform)target.transform;
            foreach (RectTransform part in new[] { guideRing, guideArrow })
            {
                part.SetParent(box, false);
                part.anchorMin = part.anchorMax = part.pivot = new Vector2(0.5f, 0.5f);
                part.SetAsLastSibling();
            }
            // On an upgrade row the ring circles the price on the right; on Manage it circles the whole button.
            guideRing.sizeDelta = row ? new Vector2(118f, 118f) : new Vector2(box.rect.width + 40f, box.rect.height + 40f);
            guideRing.anchoredPosition = row ? new Vector2(box.rect.width * 0.5f - 78f, 0f) : Vector2.zero;
            guideArrow.sizeDelta = new Vector2(54f, 64f);
        }

        private static Sprite RingSprite()
        {
            if (ringSprite != null) return ringSprite;
            ringSprite = SmoothSprite(96, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 48f) * (x - 48f) + (y - 48f) * (y - 48f));
                return d <= 46f && d >= 39f;
            });
            return ringSprite;
        }

        // A downward arrow: a short shaft and a wide head.
        private static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            Vector2[] shape =
            {
                new Vector2(36f, 94f), new Vector2(60f, 94f), new Vector2(60f, 44f), new Vector2(86f, 44f),
                new Vector2(48f, 4f), new Vector2(10f, 44f), new Vector2(36f, 44f)
            };
            arrowSprite = SmoothSprite(96, (x, y) => InPolygon(shape, x, y));
            return arrowSprite;
        }

        // White shape with 4×4 supersampled edges; the Image colour tints it.
        private static Sprite SmoothSprite(int size, System.Func<float, float, bool> inside)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (inside(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hits++;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
