using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // A softer, rounder look for every modal: big-radius cards with a drop shadow, glossy coloured title
    // ribbons with shadowed titles, and a celebratory "welcome back" card with a spinning sunburst behind
    // a gold coin. Also the round "town" button that zooms the camera back out from a shop.
    public sealed partial class RepairTownGame
    {
        private static Sprite cardSprite;
        private static Sprite ribbonSprite;
        private static Sprite sunburstSprite;
        private RectTransform offlineSunburst;
        private Button zoomOutButton;

        private void PolishModals()
        {
            GameObject[] panels =
            {
                upgradesPanel, settingsPanel, profilePanel, goalsPanel, workerPanel, rewardsPanel, cityPanel, investmentPanel,
                storePanel, offlinePanel, companyPanel, miniGamePanel, campaignPanel, moveCityPanel, cityCelebrationPanel
            };
            foreach (GameObject panel in panels)
            {
                if (panel == null || panel.transform.childCount == 0) continue;
                Image card = panel.transform.GetChild(0).GetComponent<Image>();
                if (card == null) continue;
                card.sprite = CardSprite();
                card.type = Image.Type.Sliced;
                AddShadow(card.gameObject, new Vector2(0f, -12f), new Color(0.02f, 0.05f, 0.09f, 0.45f));
                Color accent = RibbonColor(panel.name);
                foreach (Transform child in card.transform)
                {
                    Image image = child.GetComponent<Image>();
                    if (image != null && child.GetComponent<Button>() == null && child.name.ToLowerInvariant().Contains("header"))
                    {
                        image.sprite = RibbonSprite();
                        image.type = Image.Type.Sliced;
                        image.color = accent;
                        AddShadow(child.gameObject, new Vector2(0f, -5f), new Color(0.02f, 0.05f, 0.09f, 0.3f));
                    }
                    Text text = child.GetComponent<Text>();
                    if (text != null && text.fontSize >= 32 && text.color == Color.white) AddShadow(child.gameObject, new Vector2(0f, -2f), new Color(0f, 0f, 0f, 0.35f));
                }
            }
        }

        private static void AddShadow(GameObject target, Vector2 distance, Color color)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectDistance = distance;
            shadow.effectColor = color;
        }

        private static Color RibbonColor(string panel)
        {
            if (panel.StartsWith("Store")) return new Color(0.45f, 0.36f, 0.74f);
            if (panel.StartsWith("Welcome back")) return Teal;
            if (panel.StartsWith("Company")) return Coral;
            if (panel.StartsWith("Campaigns")) return new Color(0.93f, 0.56f, 0.20f);
            if (panel.StartsWith("Quick fix")) return new Color(0.30f, 0.55f, 0.85f);
            if (panel.StartsWith("Move city")) return new Color(0.20f, 0.58f, 0.50f);
            return new Color(0.20f, 0.32f, 0.45f);
        }

        private static Sprite CardSprite()
        {
            if (cardSprite == null) cardSprite = RoundedSprite(96, 30f, 0f);
            return cardSprite;
        }

        // Rounded ribbon with a light top half, so header bars look glossy instead of flat.
        private static Sprite RibbonSprite()
        {
            if (ribbonSprite == null) ribbonSprite = RoundedSprite(96, 40f, 0.22f);
            return ribbonSprite;
        }

        private static Sprite RoundedSprite(int size, float radius, float gloss)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x - 0.5f, 0f, x - (size - radius) + 0.5f);
                float dy = Mathf.Max(radius - y - 0.5f, 0f, y - (size - radius) + 0.5f);
                float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                float shade = 1f - gloss + gloss * (y > size * 0.5f ? 1f : 0.55f + 0.45f * y / (size * 0.5f));
                byte v = (byte)(255f * Mathf.Clamp01(shade));
                pixels[y * size + x] = new Color32(v, v, v, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            float border = radius + 2f;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite SunburstSprite()
        {
            if (sunburstSprite != null) return sunburstSprite;
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - size * 0.5f + 0.5f, dy = y - size * 0.5f + 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                float ray = Mathf.Sin(Mathf.Atan2(dy, dx) * 12f) > 0.2f ? 1f : 0.35f;
                float alpha = Mathf.Clamp01(1f - r) * ray;
                pixels[y * size + x] = new Color32(255, 236, 170, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            sunburstSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return sunburstSprite;
        }

        // Welcome back: ribbon, a gold coin in front of a slowly turning sunburst, a big amount, two buttons.
        private void BuildOfflinePanel()
        {
            offlinePanel = ModalCard("Welcome back", new Vector2(700f, 660f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 262f), new Vector2(640f, 96f));
            ModalLabel("welcomeBack", new Vector2(0f, 262f), new Vector2(600f, 65f), 38, Color.white, card);
            offlineSunburst = UiImage("Offline sunburst", card, new Vector2(0f, 120f), new Vector2(260f, 260f), SunburstSprite(), Color.white);
            UiImage("Offline coin ring", card, new Vector2(0f, 120f), new Vector2(128f, 128f), MobileIconFactory.Circle(), new Color(0.98f, 0.70f, 0.18f));
            UiImage("Offline coin", card, new Vector2(0f, 120f), new Vector2(104f, 104f), CoinSprite(), Color.white);
            ModalLabel("offlineAmount", new Vector2(0f, 10f), new Vector2(600f, 80f), 58, new Color(0.98f, 0.66f, 0.12f), card);
            Outline outline = labels["offlineAmount"].gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.24f, 0.04f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            ModalLabel("offlineBody", new Vector2(0f, -63f), new Vector2(610f, 63f), 24, Road, card);
            MakeButton("offlineDouble", "", new Vector2(0f, -145f), new Vector2(560f, 86f), DoubleOfflineReward, false, Gold, false, card);
            MakeButton("offlineCollect", "", new Vector2(0f, -245f), new Vector2(560f, 72f), () => offlinePanel.SetActive(false), false, Teal, false, card);
        }

        private static RectTransform UiImage(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        // Shown only while the camera is down in a shop.
        private void BuildZoomOutButton()
        {
            zoomOutButton = MakeButton("zoomOut", "", new Vector2(14f, UsePortraitLayout ? bottomCardTop + 14f : 120f), new Vector2(170f, 66f), () => cameraController.ZoomOut(), false, new Color(0.20f, 0.32f, 0.45f));
            zoomOutButton.gameObject.SetActive(false);
        }

        private void TickModals(float dt)
        {
            if (offlineSunburst != null && offlinePanel != null && offlinePanel.activeSelf) offlineSunburst.Rotate(0f, 0f, -dt * 20f);
            if (zoomOutButton == null || cameraController == null) return;
            bool show = cameraController.ZoomedIn && !MonetizationPanelOpen() && !upgradesPanel.activeSelf && !settingsPanel.activeSelf;
            if (zoomOutButton.gameObject.activeSelf != show) zoomOutButton.gameObject.SetActive(show);
        }
    }
}
