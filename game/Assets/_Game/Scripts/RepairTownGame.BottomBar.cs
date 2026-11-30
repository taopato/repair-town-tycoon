using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Portrait bottom bar: one solid tray down to the screen edge, four tabs with a raised round Manage button
    // in the middle, and a light shop card above it. Replaces the floating dark strip and the double safe-area gap.
    public sealed partial class RepairTownGame
    {
        private const float BarHeight = 118f;
        private const float CardHeight = 96f;
        // Top edge of the shop card, in safe-area units from the bottom; floating buttons sit above it.
        private float bottomCardTop = 226f;
        private static Sprite wrenchSprite, discSprite;

        private void LayoutBottomBar(GameObject statusPill, float bottomInset, float safeBottom)
        {
            // Tray: from the very bottom of the screen (below the safe area) up to the top of the tabs.
            RectTransform tray = safeRoot.Find("Mobile navigation tray").GetComponent<RectTransform>();
            tray.anchorMin = new Vector2(0f, 0f);
            tray.anchorMax = new Vector2(1f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.anchoredPosition = new Vector2(0f, -safeBottom - 30f); // a little past the screen edge, never short of it
            tray.sizeDelta = new Vector2(0f, safeBottom + 30f + bottomInset + BarHeight);
            Image trayImage = tray.GetComponent<Image>();
            trayImage.color = new Color(1f, 0.99f, 0.96f, 1f);
            Shadow trayShadow = tray.gameObject.AddComponent<Shadow>();
            trayShadow.effectColor = new Color(0.05f, 0.10f, 0.15f, 0.16f);
            trayShadow.effectDistance = new Vector2(0f, 5f);

            // Five slots: town, goals, [manage], workers, rewards.
            // Workers open from the crew counter at the top; the bar keeps the five main places.
            buttons["mobileWorkers"].gameObject.SetActive(false);
            string[] keys = { "mobileMap", "mobileGoals", null, "mobileShop", "mobileRewards" };
            for (int slot = 0; slot < keys.Length; slot++)
            {
                if (keys[slot] == null) continue;
                RectTransform tab = buttons[keys[slot]].GetComponent<RectTransform>();
                tab.anchorMin = new Vector2(slot * 0.2f, 0f);
                tab.anchorMax = new Vector2((slot + 1) * 0.2f, 0f);
                tab.pivot = new Vector2(0.5f, 0f);
                tab.anchoredPosition = new Vector2(0f, bottomInset + 6f);
                tab.sizeDelta = new Vector2(-6f, BarHeight - 12f);
                Image face = tab.GetComponent<Image>();
                face.color = new Color(1f, 1f, 1f, 0f); // still catches taps
                Shadow tabShadow = tab.GetComponent<Shadow>();
                if (tabShadow != null) tabShadow.enabled = false;
                RectTransform badge = (RectTransform)tab.Find("Navigation icon badge");
                if (badge != null)
                {
                    badge.anchoredPosition = new Vector2(0f, 14f);
                    badge.sizeDelta = new Vector2(58f, 58f);
                    RectTransform symbol = (RectTransform)badge.Find("Navigation icon");
                    if (symbol != null) symbol.sizeDelta = new Vector2(58f, 58f);
                }
                Text caption = labels[keys[slot]];
                caption.rectTransform.anchoredPosition = new Vector2(0f, -36f);
                caption.rectTransform.sizeDelta = new Vector2(170f, 30f);
                caption.fontSize = 20;
                caption.resizeTextMaxSize = 20;
                caption.color = Navy;
            }

            // Raised round Manage button in the middle.
            Button manage = buttons["mobileManage"];
            RectTransform manageRect = manage.GetComponent<RectTransform>();
            SetUiRect(manageRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, bottomInset + 76f), new Vector2(122f, 122f));
            Image manageFace = manage.GetComponent<Image>();
            manageFace.sprite = DiscSprite();
            manageFace.type = Image.Type.Simple;
            manageFace.color = new Color(1f, 0.82f, 0.36f);
            Shadow manageShadow = manage.GetComponent<Shadow>();
            if (manageShadow == null) manageShadow = manage.gameObject.AddComponent<Shadow>();
            manageShadow.effectColor = new Color(0.45f, 0.16f, 0.10f, 0.45f);
            manageShadow.effectDistance = new Vector2(0f, -6f);
            GameObject rim = new GameObject("Manage rim", typeof(RectTransform), typeof(Image));
            rim.transform.SetParent(manage.transform, false);
            RectTransform rimRect = rim.GetComponent<RectTransform>();
            rimRect.anchorMin = rimRect.anchorMax = rimRect.pivot = new Vector2(0.5f, 0.5f);
            rimRect.sizeDelta = new Vector2(122f, 122f);
            Image rimImage = rim.GetComponent<Image>();
            rimImage.sprite = RingSprite();
            rimImage.color = new Color(1f, 1f, 1f, 0.9f);
            rimImage.raycastTarget = false;
            GameObject wrench = new GameObject("Manage icon", typeof(RectTransform), typeof(Image));
            wrench.transform.SetParent(manage.transform, false);
            RectTransform wrenchRect = wrench.GetComponent<RectTransform>();
            wrenchRect.anchorMin = wrenchRect.anchorMax = wrenchRect.pivot = new Vector2(0.5f, 0.5f);
            wrenchRect.anchoredPosition = new Vector2(0f, 14f);
            wrenchRect.sizeDelta = new Vector2(68f, 68f);
            Image wrenchImage = wrench.GetComponent<Image>();
            wrenchImage.sprite = UiArtIcon("manage") ?? WrenchSprite();
            wrenchImage.raycastTarget = false;
            Text manageCaption = labels["mobileManage"];
            manageCaption.rectTransform.anchorMin = manageCaption.rectTransform.anchorMax = manageCaption.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            manageCaption.rectTransform.anchoredPosition = new Vector2(0f, -30f);
            manageCaption.rectTransform.sizeDelta = new Vector2(110f, 28f);
            manageCaption.fontSize = 20;
            manageCaption.resizeTextMaxSize = 20;
            manageCaption.color = Navy;

            // Light shop card above the bar, with the renovate button on its right.
            float cardBottom = bottomInset + BarHeight + 24f; // clear of the raised Manage button (top at 137)
            SetBottomStatus(statusPill.GetComponent<RectTransform>(), 12, -24, cardBottom, CardHeight);
            Image card = statusPill.GetComponent<Image>();
            card.color = new Color(1f, 1f, 1f, 0.97f);
            Shadow cardShadow = statusPill.AddComponent<Shadow>();
            cardShadow.effectColor = new Color(0.05f, 0.10f, 0.15f, 0.22f);
            cardShadow.effectDistance = new Vector2(0f, -4f);
            SetBottomStatus(labels["selected"].rectTransform, 30, -240, cardBottom + 48f, 36);
            SetBottomStatus(labels["stats"].rectTransform, 30, -240, cardBottom + 14f, 30);
            labels["selected"].color = Navy;
            labels["selected"].font = headlineFont;
            labels["stats"].color = new Color(0.33f, 0.40f, 0.45f);
            SetUiRect(buttons["mobileInvest"].GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26f, cardBottom + 18f), new Vector2(170f, 60f));
            bottomCardTop = cardBottom + CardHeight;
        }

        // Smooth filled circle for the round Manage button.
        private static Sprite DiscSprite()
        {
            if (discSprite != null) return discSprite;
            discSprite = SmoothSprite(128, (x, y) => (x - 64f) * (x - 64f) + (y - 64f) * (y - 64f) <= 62f * 62f);
            return discSprite;
        }

        // Wrench: a round head with an open jaw at the top left and a handle to the bottom right.
        private static Sprite WrenchSprite()
        {
            if (wrenchSprite != null) return wrenchSprite;
            wrenchSprite = SmoothSprite(96, (x, y) =>
            {
                float hx = x - 34f, hy = y - 62f;
                bool head = hx * hx + hy * hy <= 23f * 23f;
                float jx = x - 21f, jy = y - 77f;
                bool jaw = jx * jx + jy * jy <= 12f * 12f;
                // Handle: a thick segment from the head towards (74, 20).
                float ax = 74f - 34f, ay = 20f - 62f;
                float t = Mathf.Clamp01(((x - 34f) * ax + (y - 62f) * ay) / (ax * ax + ay * ay));
                float dx = x - (34f + ax * t), dy = y - (62f + ay * t);
                bool handle = dx * dx + dy * dy <= 9.5f * 9.5f;
                float ex = x - 74f, ey = y - 20f;
                bool end = ex * ex + ey * ey <= 11f * 11f;
                return (head && !jaw) || handle || end;
            });
            return wrenchSprite;
        }
    }
}
