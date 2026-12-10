using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RepairTown
{
    // The Shop tab as a scrolling storefront: a starter offer, chest cards, gold and diamond packs for real money
    // (Apple / Google in-app purchases), time skips and no-ads. Tiles have a coloured top with a picture, a name,
    // one line of detail and a price chip.
    public sealed partial class RepairTownGame
    {
        private ScrollRect shopScroll;
        private RectTransform shopScrollHint;
        private Text shopScrollHintLabel;
        private static Sprite bottomFadeSprite;
        private RectTransform shopContent;
        private float shopDiamondsY;
        private float fullShopHeight, fullShopDiamondsY;
        private Vector2[] fullShopPositions;
        private int shopFeaturesLayout = -1;
        private readonly System.Collections.Generic.List<(int start, int end, float height, Feature feature)> shopSections
            = new System.Collections.Generic.List<(int, int, float, Feature)>();
        private static Sprite gemSprite;

        private string SV(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "offerTitle": return tr ? "BAŞLANGIÇ PAKETİ" : "STARTER PACK";
                case "offerBody": return tr ? "100 elmas  •  5.000 altın  •  reklamsız ödüller" : "100 diamonds  •  5,000 gold  •  ad-free rewards";
                case "offerOnce": return tr ? "Tek seferlik fırsat" : "One-time offer";
                case "chests": return tr ? "SANDIKLAR" : "CHESTS";
                case "gold": return tr ? "ALTIN" : "GOLD";
                case "diamonds": return tr ? "ELMAS" : "DIAMONDS";
                case "more": return tr ? "DAHA FAZLASI" : "MORE";
                case "free": return tr ? "ÜCRETSİZ" : "FREE";
                case "freeChest": return tr ? "Ücretsiz" : "Free";
                case "silverChest": return tr ? "Gümüş" : "Silver";
                case "goldChest": return tr ? "Altın" : "Gold";
                case "freeSub": return tr ? "6 dk altın · %20: 2 elmas" : "6 min of gold · 20%: 2 gems";
                case "silverSub": return tr ? "30 dk altın · %50 hız, %15 elmas" : "30 min gold · 50% speed, 15% gems";
                case "goldSub": return tr ? "2 sa altın · %25: 30 elmas" : "2 h of gold · 25%: 30 gems";
                case "ironChest": return tr ? "Metal" : "Iron";
                case "ironSub": return tr ? "15 dk altın · %25 hız, %15 elmas" : "15 min gold · 25% speed, 15% gems";
                case "diamondChest": return tr ? "Elmas" : "Diamond";
                case "diamondSub": return tr ? "4 sa altın + 25 elmas · %30: +25" : "4 h gold + 25 gems · 30%: +25";
                case "legend": return tr ? "EFSANEVİ" : "LEGENDARY";
                case "bundleTitle": return tr ? "3 Altın Sandık" : "3 Gold Chests";
                case "bundleSub":
                    int goldHours = BoxRules.GoldChestGoldMinutes / 60;
                    int speedMinutes = BoxRules.GoldChestSpeedMinutes;
                    int diamonds = BoxRules.GoldChestDiamonds;
                    int chance = BoxRules.GoldChestDiamondChancePercent;
                    return tr
                        ? $"Her sandık: {goldHours} sa altın\n+ {speedMinutes} dk hızlı tamir\nElmas: {diamonds} (%{chance}) · 0 (%{100 - chance})"
                        : $"Each chest: {goldHours} h of gold\n+ {speedMinutes} min repair boost\nGems: {diamonds} ({chance}%) · 0 ({100 - chance}%)";
                case "goldSmall": return tr ? "4 saatlik altın" : "4 hours of gold";
                case "goldBig": return tr ? "24 saatlik altın" : "24 hours of gold";
                case "skipHour": return tr ? "1 saat ileri" : "Skip 1 hour";
                case "skipAdRow": return tr ? "Reklam izle: 30 dk ileri sar" : "Watch an ad: skip 30 min";
                case "popular": return tr ? "EN POPÜLER" : "POPULAR";
                case "bestValue": return tr ? "EN İYİ DEĞER" : "BEST VALUE";
                case "owned": return tr ? "Alındı" : "Owned";
                case "wait": return tr ? "Bekle" : "Wait";
                case "packGold": return tr ? "Altın paketi eklendi:" : "Gold pack added:";
                default: return key;
            }
        }

        private void BuildShopPanelV2()
        {
            RestoreSpeedBoost();
            shopPanel = ModalCard("Shop", new Vector2(860f, 1560f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 718f), new Vector2(820f, 96f));
            StyleRibbonHeader(card, new Color(0.22f, 0.42f, 0.60f));
            ModalLabel("shopTitle", new Vector2(-20f, 718f), new Vector2(620f, 62f), 40, Color.white, card);
            MakeButton("shopX", "×", new Vector2(365f, 718f), new Vector2(66f, 58f), CloseShopPanel, false, Coral, false, card);

            GameObject viewport = new GameObject("Shop viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewport.transform.SetParent(card, false);
            RectTransform viewRect = viewport.GetComponent<RectTransform>();
            viewRect.anchorMin = viewRect.anchorMax = viewRect.pivot = new Vector2(0.5f, 0.5f);
            viewRect.anchoredPosition = new Vector2(0f, -38f);
            viewRect.sizeDelta = new Vector2(830f, 1440f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            GameObject content = new GameObject("Shop content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            shopContent = content.GetComponent<RectTransform>();
            shopContent.anchorMin = new Vector2(0.5f, 1f);
            shopContent.anchorMax = new Vector2(0.5f, 1f);
            shopContent.pivot = new Vector2(0.5f, 1f);
            shopContent.anchoredPosition = Vector2.zero;
            shopScroll = card.gameObject.AddComponent<ScrollRect>();
            shopScroll.viewport = viewRect;
            shopScroll.content = shopContent;
            shopScroll.horizontal = false;
            shopScroll.vertical = true;
            shopScroll.movementType = ScrollRect.MovementType.Elastic;
            shopScroll.scrollSensitivity = 30f;

            float y = -12f;
            // Starter offer.
            Tile("shopOffer", new Vector2(0f, y - 110f), new Vector2(800f, 220f), new Color(0.98f, 0.60f, 0.20f), null, 0, () => PurchaseService.Buy(MonetizationRules.StarterPack), wide: true);
            OfferArt(buttons["shopOffer"].transform);
            y -= 244f;
            int chestStart = shopContent.childCount;
            float beforeChests = y;
            y = SectionTitle("shopSectionChests", y);
            // My chests: earned in the game (wood on a timer), opened here. Not sold for diamonds.
            Color[] chestTops = { new Color(0.55f, 0.75f, 0.52f), new Color(0.58f, 0.62f, 0.68f), new Color(0.98f, 0.74f, 0.30f), new Color(0.45f, 0.80f, 0.98f) };
            string[] chestKeys = { "shopFree", "shopIron", "shopGold", "shopDiamond" };
            for (int i = 0; i < chestKeys.Length; i++)
            {
                int kind = BoxRules.DisplayOrder[i];
                Tile(chestKeys[i], new Vector2(-300f + i * 200f, y - 150f), new Vector2(190f, 300f), chestTops[i], null, 0, () => TapChestTile(kind));
                ChestPicture(buttons[chestKeys[i]].transform, kind);
            }
            Ribbon(buttons["shopDiamond"].transform, "shopDiamondTag", new Color(0.45f, 0.32f, 0.78f));
            ((RectTransform)buttons["shopDiamond"].transform.Find("Tile ribbon")).sizeDelta = new Vector2(166f, 36f);
            y -= 318f;
            shopSections.Add((chestStart, shopContent.childCount, beforeChests - y, Feature.Rewards));
            Tile("shopBundle", new Vector2(0f, y - 110f), new Vector2(800f, 220f), new Color(0.90f, 0.55f, 0.20f), null, 0, () => PurchaseService.Buy(MonetizationRules.ChestBundle), wide: true, artWidth: 195f);
            ChestPicture(buttons["shopBundle"].transform, BoxRules.Gold, wideRow: true);
            Text chestOdds = labels["shopBundleSub"];
            chestOdds.color = Navy;
            chestOdds.fontSize = 23;
            chestOdds.resizeTextMaxSize = 23;
            chestOdds.resizeTextMinSize = 17;
            chestOdds.resizeTextForBestFit = true;
            chestOdds.lineSpacing = 0.92f;
            // Three lines of odds need the full lower half and a little more.
            Stretch(chestOdds.rectTransform, 8f + 195f + 18f, 210f, 10f, 128f);
            Stretch(labels["shopBundleTitle"].rectTransform, 8f + 195f + 18f, 210f, 142f, 62f);
            y -= 238f;
            y = SectionTitle("shopSectionGold", y);
            Tile("shopGoldSmall", new Vector2(-268f, y - 150f), new Vector2(256f, 300f), new Color(0.99f, 0.82f, 0.38f), CoinSprite(), 3, () => PurchaseService.Buy(MonetizationRules.GoldSmall));
            Tile("shopGoldBig", new Vector2(0f, y - 150f), new Vector2(256f, 300f), new Color(0.98f, 0.70f, 0.24f), CoinSprite(), 6, () => PurchaseService.Buy(MonetizationRules.GoldBig));
            Tile("shopSkip", new Vector2(268f, y - 150f), new Vector2(256f, 300f), new Color(0.62f, 0.56f, 0.86f), HourglassSprite(), 1, SkipHourWithDiamonds);
            Ribbon(buttons["shopGoldBig"].transform, "shopGoldBigTag", new Color(0.86f, 0.25f, 0.30f));
            y -= 318f;
            int skipAdStart = shopContent.childCount;
            Tile("shopSkipAd", new Vector2(0f, y - 54f), new Vector2(800f, 108f), new Color(0.99f, 0.78f, 0.30f), HourglassSprite(), 1, SkipWithAd, wide: true);
            y -= 126f;
            shopSections.Add((skipAdStart, shopContent.childCount, 126f, Feature.TimeSkip));
            shopDiamondsY = -y;
            y = SectionTitle("shopSectionDiamonds", y);
            Tile("shopGems50", new Vector2(-268f, y - 150f), new Vector2(256f, 300f), new Color(0.80f, 0.92f, 0.99f), GemArtSprite(), 1, () => PurchaseService.Buy(MonetizationRules.Gems50));
            Tile("shopGems300", new Vector2(0f, y - 150f), new Vector2(256f, 300f), new Color(0.70f, 0.86f, 0.99f), GemArtSprite(), 3, () => PurchaseService.Buy(MonetizationRules.Gems300));
            Tile("shopGems1000", new Vector2(268f, y - 150f), new Vector2(256f, 300f), new Color(0.58f, 0.76f, 0.98f), GemArtSprite(), 5, () => PurchaseService.Buy(MonetizationRules.Gems1000));
            foreach (string gemKey in new[] { "shopGems50", "shopGems300", "shopGems1000" })
                UiPart("Gem glow", (RectTransform)buttons[gemKey].transform.Find("Tile top"), Vector2.zero, new Vector2(170f, 170f), SunburstSprite(), new Color(1f, 1f, 1f, 0.55f)).SetAsFirstSibling();
            Ribbon(buttons["shopGems300"].transform, "shopGems300Tag", new Color(0.86f, 0.25f, 0.30f));
            Ribbon(buttons["shopGems1000"].transform, "shopGems1000Tag", new Color(0.20f, 0.55f, 0.40f));
            y -= 318f;
            y = SectionTitle("shopSectionMore", y);
            int friendsStart = shopContent.childCount;
            Tile("shopFriends", new Vector2(0f, y - 54f), new Vector2(800f, 108f), new Color(0.50f, 0.48f, 0.72f), GiftSprite(), 1, () => { shopPanel.SetActive(false); OpenFriendsPanel(); }, wide: true);
            y -= 126f;
            shopSections.Add((friendsStart, shopContent.childCount, 126f, Feature.Friends));
            MakeButton("shopRestore", "", new Vector2(0f, y - 36f), new Vector2(460f, 66f), PurchaseService.Restore, false, Navy, false, shopContent);
            TopAnchor(buttons["shopRestore"].GetComponent<RectTransform>(), new Vector2(0f, y - 36f));
            y -= 84f;
            Text legal = ContentText("shopLegal", new Vector2(0f, y - 30f), new Vector2(780f, 56f), 20, Road);
            legal.alignment = TextAnchor.MiddleCenter;
            y -= 72f;
            shopContent.sizeDelta = new Vector2(820f, -y);
            fullShopHeight = -y;
            fullShopDiamondsY = shopDiamondsY;
            fullShopPositions = new Vector2[shopContent.childCount];
            for (int index = 0; index < fullShopPositions.Length; index++)
                fullShopPositions[index] = ((RectTransform)shopContent.GetChild(index)).anchoredPosition;
            BuildShopScrollHint(card);
            BuildChestPanel();
        }

        // Fades the bottom edge of the shop into the card and shows a pill while more content is below.
        private void BuildShopScrollHint(Transform card)
        {
            const float viewportBottom = -38f - 720f;
            shopScrollHint = UiPart("Shop scroll hint", card, new Vector2(0f, viewportBottom + 70f), new Vector2(830f, 140f), BottomFadeSprite(), Cream);
            RectTransform pill = UiPart("Hint pill", shopScrollHint, new Vector2(0f, -22f), new Vector2(250f, 50f), CandyButtonSprite(), new Color(0.13f, 0.22f, 0.34f, 0.92f));
            pill.GetComponent<Image>().type = Image.Type.Sliced;
            shopScrollHintLabel = UiText("Hint text", pill, new Vector2(0f, 2f), new Vector2(230f, 40f), 24, Color.white);
            shopScroll.onValueChanged.AddListener(_ => UpdateShopScrollHint());
        }

        private void UpdateShopScrollHint()
        {
            if (shopScrollHint == null) return;
            shopScrollHintLabel.text = ST("scrollHint");
            shopScrollHint.gameObject.SetActive(shopScroll.verticalNormalizedPosition > 0.02f);
        }

        // Transparent at the top, opaque at the bottom; the Image colour supplies the card tint.
        private static Sprite BottomFadeSprite()
        {
            if (bottomFadeSprite != null) return bottomFadeSprite;
            const int height = 64;
            Texture2D texture = new Texture2D(1, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < height; y++) texture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, 1f - y / (height - 1f))));
            texture.Apply();
            bottomFadeSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, height), new Vector2(0.5f, 0.5f), 100f);
            return bottomFadeSprite;
        }

        private void CloseShopPanel()
        {
            shopPanel.SetActive(false);
            RefreshAll();
        }

        // ---------- building blocks ----------

        private static void TopAnchor(RectTransform rect, Vector2 centre)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
        }

        private float SectionTitle(string key, float y)
        {
            Text title = ContentText(key, new Vector2(-300f, y - 26f), new Vector2(220f, 40f), 26, Road);
            title.font = buttonFont;
            title.alignment = TextAnchor.MiddleLeft;
            RectTransform line = UiPart("Section line", shopContent, Vector2.zero, new Vector2(560f, 3f), null, new Color(0.27f, 0.36f, 0.41f, 0.25f));
            TopAnchor(line, new Vector2(110f, y - 26f));
            return y - 56f;
        }

        private Text ContentText(string key, Vector2 centre, Vector2 size, int fontSize, Color color)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(shopContent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            TopAnchor(rect, centre);
            Text text = obj.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 17;
            text.resizeTextMaxSize = fontSize;
            text.raycastTarget = false;
            labels[key] = text;
            return text;
        }

        // A tile: coloured top with a picture, then name, detail and a price chip. Wide tiles lay out in a row.
        private void Tile(string key, Vector2 centre, Vector2 size, Color top, Sprite icon, int iconCount, UnityAction action, bool wide = false, float artWidth = 0f)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(shopContent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            TopAnchor(rect, centre);
            Image face = obj.GetComponent<Image>();
            face.sprite = RoundedUiSprite();
            face.type = Image.Type.Sliced;
            face.color = new Color(1f, 0.995f, 0.975f);
            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.05f, 0.10f, 0.15f, 0.22f);
            shadow.effectDistance = new Vector2(0f, -4f);
            obj.AddComponent<ButtonPressFeedback>();
            Button button = obj.GetComponent<Button>();
            button.onClick.AddListener(action);
            buttons[key] = button;

            RectTransform band = UiPart("Tile top", obj.transform, Vector2.zero, Vector2.zero, RoundedUiSprite(), top);
            band.GetComponent<Image>().type = Image.Type.Sliced;
            float wideArtWidth = artWidth > 0f ? artWidth : size.y * 1.25f;
            if (wide)
            {
                band.anchorMin = new Vector2(0f, 0f); band.anchorMax = new Vector2(0f, 1f); band.pivot = new Vector2(0f, 0.5f);
                band.anchoredPosition = new Vector2(8f, 0f); band.sizeDelta = new Vector2(wideArtWidth, -16f);
            }
            else
            {
                band.anchorMin = new Vector2(0f, 1f); band.anchorMax = new Vector2(1f, 1f); band.pivot = new Vector2(0.5f, 1f);
                band.anchoredPosition = new Vector2(0f, -8f); band.sizeDelta = new Vector2(-16f, size.y * 0.48f);
            }
            if (icon != null) IconPile(band, icon, iconCount, wide ? size.y * 0.62f : 92f);

            Text title = TileText(key + "Title", obj.transform, 27, Navy, true);
            Text sub = TileText(key + "Sub", obj.transform, 20, Road, false);
            RectTransform chip = UiPart("Price chip", obj.transform, Vector2.zero, Vector2.zero, CandyButtonSprite(), Teal);
            chip.GetComponent<Image>().type = Image.Type.Sliced;
            Text price = TileText(key + "Price", chip, 26, Color.white, true);
            price.rectTransform.anchorMin = Vector2.zero; price.rectTransform.anchorMax = Vector2.one;
            price.rectTransform.offsetMin = new Vector2(8f, 2f); price.rectTransform.offsetMax = new Vector2(-8f, -2f);
            price.alignment = TextAnchor.MiddleCenter;
            if (wide)
            {
                float left = 8f + wideArtWidth + 18f;
                Stretch(title.rectTransform, left, 210f, size.y * 0.5f, size.y * 0.5f - 6f);
                Stretch(sub.rectTransform, left, 210f, 6f, size.y * 0.5f - 4f);
                title.alignment = TextAnchor.LowerLeft; sub.alignment = TextAnchor.UpperLeft;
                chip.anchorMin = chip.anchorMax = new Vector2(1f, 0.5f); chip.pivot = new Vector2(1f, 0.5f);
                chip.anchoredPosition = new Vector2(-16f, 0f); chip.sizeDelta = new Vector2(180f, 66f);
            }
            else
            {
                Stretch(title.rectTransform, 10f, 10f, 106f, size.y * 0.52f - 110f);
                Stretch(sub.rectTransform, 10f, 10f, 74f, 32f);
                chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0f); chip.pivot = new Vector2(0.5f, 0f);
                chip.anchoredPosition = new Vector2(0f, 12f); chip.sizeDelta = new Vector2(size.x - 34f, 58f);
            }
            labels[key + "Chip"] = price;
        }

        // Positions a child by margins from the left, right and bottom, with a height.
        private static void Stretch(RectTransform rect, float left, float right, float bottom, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
        }

        private Text TileText(string key, Transform parent, int fontSize, Color color, bool bold)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            Text text = obj.GetComponent<Text>();
            text.font = bold ? buttonFont : font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = fontSize;
            text.raycastTarget = false;
            labels[key] = text;
            return text;
        }

        // One to six of the same picture, slightly fanned, centred in the band.
        private void IconPile(RectTransform band, Sprite icon, int count, float size)
        {
            count = Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1) - 0.5f;
                Vector2 at = new Vector2(t * size * (count > 3 ? 1.3f : 0.9f), (i % 2 == 0 ? -6f : 8f) * (count > 1 ? 1f : 0f));
                RectTransform part = UiPart("Tile icon", band, at, new Vector2(size, size), icon, Color.white);
                part.localRotation = Quaternion.Euler(0f, 0f, t * -18f);
                if (icon == GemSprite()) part.GetComponent<Image>().color = new Color(0.80f, 0.95f, 1f);
            }
        }

        private void ChestPicture(Transform tile, int kind, bool wideRow = false)
        {
            RectTransform band = (RectTransform)tile.Find("Tile top");
            float scale = wideRow ? 0.26f : 0.5f;
            int copies = wideRow ? 3 : 1;
            for (int i = 0; i < copies; i++)
            {
                float x = copies == 1 ? 0f : (i - 1) * 40f;
                UiPart("Chest body", band, new Vector2(x, -14f * scale * 2f), new Vector2(256f * scale, 160f * scale), ChestArt.Body(kind), Color.white);
                UiPart("Chest lid", band, new Vector2(x, (80f + 56f - 14f) * scale), new Vector2(256f * scale, 112f * scale), ChestArt.Lid(kind), Color.white);
            }
        }

        private void OfferArt(Transform tile)
        {
            RectTransform band = (RectTransform)tile.Find("Tile top");
            UiPart("Offer glow", band, Vector2.zero, new Vector2(230f, 230f), SunburstSprite(), new Color(1f, 0.95f, 0.70f, 0.45f));
            UiPart("Offer coins", band, new Vector2(-36f, -28f), new Vector2(96f, 96f), CoinSprite(), Color.white);
            UiPart("Offer gem", band, new Vector2(38f, 22f), new Vector2(100f, 100f), GemArtSprite(), Color.white);
        }

        private void Ribbon(Transform tile, string key, Color color)
        {
            RectTransform tag = UiPart("Tile ribbon", tile, Vector2.zero, new Vector2(200f, 40f), RoundedUiSprite(), color);
            tag.GetComponent<Image>().type = Image.Type.Sliced;
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1f);
            tag.pivot = new Vector2(0.5f, 0.5f);
            tag.anchoredPosition = new Vector2(0f, 0f);
            Text text = TileText(key, tag, 20, Color.white, true);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        }

        private static Sprite GemSprite()
        {
            if (gemSprite != null) return gemSprite;
            Vector2[] shape = { new Vector2(48f, 8f), new Vector2(90f, 56f), new Vector2(74f, 80f), new Vector2(22f, 80f), new Vector2(6f, 56f) };
            gemSprite = SmoothSprite(96, (x, y) =>
            {
                if (!InPolygon(shape, x, y)) return false;
                // Facet lines left as gaps.
                bool table = Mathf.Abs(y - 58f) < 1.6f && x > 12f && x < 84f;
                bool facetL = Mathf.Abs((x - 34f) - (y - 58f) * -0.6f) < 1.4f && y < 58f;
                bool facetR = Mathf.Abs((x - 62f) - (y - 58f) * 0.6f) < 1.4f && y < 58f;
                return !table && !facetL && !facetR;
            });
            return gemSprite;
        }

        private static Sprite gemArtSprite;

        // A shaded brilliant-cut gem for the store: dark outline, lit crown facets, shaded pavilion and a sparkle.
        private static Sprite GemArtSprite()
        {
            if (gemArtSprite != null) return gemArtSprite;
            const int size = 128;
            Vector2[] outer = { new Vector2(33f, 108f), new Vector2(95f, 108f), new Vector2(123f, 82f), new Vector2(64f, 6f), new Vector2(5f, 82f) };
            Vector2[] body = { new Vector2(36f, 103f), new Vector2(92f, 103f), new Vector2(116f, 81f), new Vector2(64f, 15f), new Vector2(12f, 81f) };
            Vector2[][] facets =
            {
                new[] { new Vector2(36f, 103f), new Vector2(12f, 81f), new Vector2(42f, 81f) },                       // crown left
                new[] { new Vector2(36f, 103f), new Vector2(92f, 103f), new Vector2(86f, 81f), new Vector2(42f, 81f) }, // table
                new[] { new Vector2(92f, 103f), new Vector2(116f, 81f), new Vector2(86f, 81f) },                       // crown right
                new[] { new Vector2(12f, 81f), new Vector2(42f, 81f), new Vector2(64f, 15f) },                         // pavilion left
                new[] { new Vector2(42f, 81f), new Vector2(86f, 81f), new Vector2(64f, 15f) },                         // pavilion middle
                new[] { new Vector2(86f, 81f), new Vector2(116f, 81f), new Vector2(64f, 15f) },                        // pavilion right
            };
            Color[] shades =
            {
                new Color(0.55f, 0.88f, 1f), new Color(0.80f, 0.97f, 1f), new Color(0.42f, 0.78f, 0.98f),
                new Color(0.30f, 0.66f, 0.95f), new Color(0.50f, 0.84f, 1f), new Color(0.18f, 0.48f, 0.86f),
            };
            Color outline = new Color(0.10f, 0.25f, 0.52f);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color sum = Color.clear;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float px = x + (sx + 0.5f) / 3f, py = y + (sy + 0.5f) / 3f;
                    if (!InPolygon(outer, px, py)) continue;
                    Color c = outline;
                    if (InPolygon(body, px, py))
                    {
                        c = shades[1];
                        for (int f = 0; f < facets.Length; f++) if (InPolygon(facets[f], px, py)) { c = shades[f]; break; }
                        // Soft gloss across the upper left.
                        float gloss = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(px, py), new Vector2(46f, 94f)) / 26f);
                        c = Color.Lerp(c, Color.white, gloss * 0.45f);
                    }
                    sum += c;
                }
                Color pixel = sum / 9f;
                // Sparkle on the table's top-left corner.
                float sdx = Mathf.Abs(x - 40f), sdy = Mathf.Abs(y - 98f);
                float star = Mathf.Clamp01(1f - Mathf.Min(sdx * 0.25f + sdy * 1.4f, sdx * 1.4f + sdy * 0.25f) / 3f);
                if (star > 0f) pixel = Color.Lerp(pixel, new Color(1f, 1f, 1f, Mathf.Max(pixel.a, star)), star);
                pixels[y * size + x] = pixel;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            gemArtSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return gemArtSprite;
        }

        // ---------- refresh ----------

        private void RefreshShopUiV2()
        {
            if (!shopPanel.activeSelf) return;
            ApplyShopFeatureLayout();
            ResetShopDayIfNeeded();
            DateTime now = DateTime.UtcNow;
            labels["shopTitle"].text = ST("shopTitle");
            UpdateShopScrollHint();
            labels["shopSectionChests"].text = CHT("myChests");
            labels["shopSectionGold"].text = SV("gold");
            labels["shopSectionDiamonds"].text = SV("diamonds");
            labels["shopSectionMore"].text = SV("more");
            labels["shopLegal"].text = T("storeLegal");
            labels["shopRestore"].text = T("storeRestore");
            buttons["shopRestore"].interactable = PurchaseService.Ready;

            bool offer = !save.starterPackClaimed;
            if (buttons["shopOffer"].gameObject.activeSelf != offer) buttons["shopOffer"].gameObject.SetActive(offer);
            SetTile("shopOffer", SV("offerTitle"), SV("offerBody") + "\n" + SV("offerOnce"), Price(MonetizationRules.StarterPack), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));

            bool freeReady = BoxRules.FreeBoxReady(save.freeChestReadyUtcTicks, now);
            bool adOpen = !freeReady && RewardReady && save.freeChestAdsToday < BoxRules.FreeBoxAdsPerDay;
            TimeSpan wait = new TimeSpan(Math.Max(0L, save.freeChestReadyUtcTicks - now.Ticks));
            string countdown = ((int)wait.TotalHours).ToString("00") + ":" + wait.Minutes.ToString("00") + ":" + wait.Seconds.ToString("00");
            EnsureChestArray();
            SetTile("shopFree", CHT("wood"), CHT("woodSub"), freeReady ? CHT("open") : adOpen ? VT("watchAd") : countdown, freeReady || adOpen, freeReady ? new Color(0.20f, 0.62f, 0.40f) : adOpen ? Gold : Road);
            ChestTile("shopIron", BoxRules.Iron, "ironSub");
            ChestTile("shopGold", BoxRules.Gold, "goldSub");
            ChestTile("shopDiamond", BoxRules.Diamond, "diamondSub");
            labels["shopDiamondTag"].text = SV("legend");
            labels["shopSectionChests"].text = CHT("myChests");
            SetTile("shopBundle", SV("bundleTitle"), SV("bundleSub"), Price(MonetizationRules.ChestBundle), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));

            SetTile("shopGoldSmall", SV("goldSmall"), "+" + PackGold(MonetizationRules.GoldSmall).ToString("N0"), Price(MonetizationRules.GoldSmall), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));
            SetTile("shopGoldBig", SV("goldBig"), "+" + PackGold(MonetizationRules.GoldBig).ToString("N0"), Price(MonetizationRules.GoldBig), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));
            labels["shopGoldBigTag"].text = SV("popular");
            SetTile("shopSkip", SV("skipHour"), "+" + TimeSkipCoins(3600).ToString("N0") + " " + T("coins"), BoxRules.SkipHourDiamonds + " " + T("diamonds"), true, new Color(0.30f, 0.62f, 0.85f));
            bool skipAd = save.skipAdsToday < BoxRules.SkipAdsPerDay && RewardReady;
            SetTile("shopSkipAd", SV("skipAdRow"), ST("today") + " " + save.skipAdsToday + "/" + BoxRules.SkipAdsPerDay + "  •  +" + TimeSkipCoins(1800).ToString("N0") + " " + T("coins"), skipAd ? VT("watchAd") : SV("wait"), skipAd, Gold);

            SetTile("shopGems50", "50", T("diamonds"), Price(MonetizationRules.Gems50), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));
            SetTile("shopGems300", "300", T("diamonds"), Price(MonetizationRules.Gems300), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));
            SetTile("shopGems1000", "1000", T("diamonds"), Price(MonetizationRules.Gems1000), PurchaseService.Ready, new Color(0.20f, 0.62f, 0.40f));
            labels["shopGems300Tag"].text = SV("popular");
            labels["shopGems1000Tag"].text = SV("bestValue");
            string[] friends = ST("friendsLink").Split('\n');
            SetTile("shopFriends", friends[0], friends.Length > 1 ? friends[1] : "", ">", true, Navy);
        }

        private void ApplyShopFeatureLayout()
        {
            if (fullShopPositions == null) return;
            bool timeSkip = FeatureEnabled(Feature.TimeSkip);
            int layout = (FeatureEnabled(Feature.Rewards) ? 1 : 0) | (timeSkip ? 2 : 0)
                | (FeatureEnabled(Feature.Friends) ? 4 : 0);
            if (shopFeaturesLayout == layout) return;
            shopFeaturesLayout = layout;
            float offset = 0f;
            float diamondOffset = 0f;
            int sectionIndex = 0;
            for (int index = 0; index < fullShopPositions.Length; index++)
            {
                if (sectionIndex < shopSections.Count && index == shopSections[sectionIndex].start)
                {
                    var section = shopSections[sectionIndex++];
                    if (!FeatureEnabled(section.feature))
                    {
                        for (int child = section.start; child < section.end; child++)
                            SetVisible(shopContent.GetChild(child).gameObject, false);
                        offset += section.height;
                        if (section.feature != Feature.Friends) diamondOffset += section.height;
                        index = section.end - 1;
                        continue;
                    }
                    for (int child = section.start; child < section.end; child++)
                        SetVisible(shopContent.GetChild(child).gameObject, true);
                }
                ((RectTransform)shopContent.GetChild(index)).anchoredPosition = fullShopPositions[index] + Vector2.up * offset;
            }
            SetFeatureButton("shopSkip", timeSkip);
            if (!timeSkip)
            {
                var small = (RectTransform)buttons["shopGoldSmall"].transform;
                var big = (RectTransform)buttons["shopGoldBig"].transform;
                small.anchoredPosition = new Vector2(-138f, small.anchoredPosition.y);
                big.anchoredPosition = new Vector2(138f, big.anchoredPosition.y);
            }
            shopContent.sizeDelta = new Vector2(820f, fullShopHeight - offset);
            shopDiamondsY = fullShopDiamondsY - diamondOffset;
        }

        // An earned chest: "Open (2)" while some wait, otherwise how to earn one (the tile stays tappable for the hint).
        private void ChestTile(string key, int kind, string subKey)
        {
            int owned = save.chests[kind];
            SetTile(key, ChestName(kind), owned > 0 ? CHT("owned") + " " + owned : CHT(subKey), owned > 0 ? CHT("open") + (owned > 1 ? " (" + owned + ")" : "") : CHT("earn"), true, owned > 0 ? new Color(0.20f, 0.62f, 0.40f) : new Color(0.62f, 0.66f, 0.68f));
        }

        private void SetTile(string key, string title, string sub, string price, bool interactable, Color chip)
        {
            if (labels[key + "Title"].text != title) labels[key + "Title"].text = title;
            if (labels[key + "Sub"].text != sub) labels[key + "Sub"].text = sub;
            if (labels[key + "Price"].text != price) labels[key + "Price"].text = price;
            buttons[key].interactable = interactable;
            Image chipImage = labels[key + "Price"].transform.parent.GetComponent<Image>();
            chipImage.color = interactable ? chip : new Color(0.62f, 0.66f, 0.68f);
        }

        private static string Price(string productId) { return PurchaseService.PriceText(productId); }

        // Gold a pack gives now: hours of this town's income, never less than a floor.
        private long PackGold(string productId)
        {
            double seconds = MonetizationRules.PackSeconds(productId);
            long floor = MonetizationRules.PackFloor(productId);
            return Math.Max(floor, TimeSkipCoins(seconds));
        }

        // Purchases that pay out in game terms (gold by income, chests) are turned into rewards here.
        private void ClaimPendingPacks()
        {
            if (save.pendingPackSeconds > 0)
            {
                double seconds = save.pendingPackSeconds;
                long floor = MonetizationRules.FloorForSeconds(seconds);
                save.pendingPackSeconds = 0;
                long gold = Math.Max(floor, TimeSkipCoins(seconds));
                PlayerProfileStats.CreditCoins(save, gold);
                Celebrate();
                Notice(SV("packGold") + " +" + gold.ToString("N0") + " " + T("coins"));
                Debug.Log("[Mağaza] Altın paketi: " + gold);
            }
            if (save.pendingGoldChests > 0)
            {
                int count = save.pendingGoldChests;
                save.pendingGoldChests = 0;
                AddChest(BoxRules.Gold, count);
            }
            Save();
        }

        // Several gold chests at once: rewards added together, shown with one reveal.
        private void RevealChestBundle(int count)
        {
            long gold = 0; int diamonds = 0, speed = 0;
            for (int i = 0; i < count; i++)
            {
                BoxRules.Reward reward = BoxRules.Open(BoxRules.Gold, UnityEngine.Random.value);
                gold += Math.Max(50, TimeSkipCoins(reward.goldMinutes * 60d));
                diamonds += reward.diamonds;
                speed += reward.speedMinutes;
            }
            PlayerProfileStats.CreditCoins(save, gold);
            save.diamonds += diamonds;
            if (speed > 0)
            {
                long from = Math.Max(save.speedBoostUntilUtcTicks, DateTime.UtcNow.Ticks);
                save.speedBoostUntilUtcTicks = from + TimeSpan.FromMinutes(speed).Ticks;
                RestoreSpeedBoost();
            }
            Save();
            string lines = count + " × " + SV("goldChest") + "\n+" + gold.ToString("N0") + " " + T("coins");
            if (diamonds > 0) lines += "\n+" + diamonds + " " + T("diamonds");
            if (speed > 0) lines += "\n" + speed + " " + ST("fasterRepairs");
            if (shopPanel != null) shopPanel.SetActive(false);
            StartCoroutine(PlayChestReveal(BoxRules.Gold, lines));
            RefreshAll();
        }

        private void OpenShopAtDiamonds()
        {
            OpenShopPanel();
            Canvas.ForceUpdateCanvases();
            float span = Mathf.Max(1f, shopContent.sizeDelta.y - shopScroll.viewport.rect.height);
            shopScroll.verticalNormalizedPosition = Mathf.Clamp01(1f - (shopDiamondsY - 10f) / span);
        }
    }
}
