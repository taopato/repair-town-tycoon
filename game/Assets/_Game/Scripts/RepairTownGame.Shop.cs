using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Shop tab: a free chest every few hours (or with an ad), silver and gold chests for diamonds, time skips
    // and a link to the diamond packs. Opening a chest plays a short reveal on a dimmed screen.
    public sealed partial class RepairTownGame
    {
        private GameObject shopPanel, chestPanel;
        private RectTransform chestRoot, chestLid, chestGlow, chestRays, chestFlash, chestChipsRoot;
        private const float ChestLidRest = 115f;
        private static readonly Color ChestDimColor = new Color(0.03f, 0.06f, 0.10f, 0.92f);
        private Image chestBody, chestLidImage, chestDim;
        private Text chestTitle;
        private static Sprite softGlowSprite;
        private Button chestCollect;
        private float nextShopRefresh;
        private static Sprite giftSprite;


        // "1 diamond" but "5 diamonds"; Turkish does not inflect the word after a number.
        private string DiamondCount(long amount)
        {
            if (save.language == "tr" || amount != 1) return amount + " " + T("diamonds");
            return amount + " diamond";
        }

        private string ST(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "shopTab": return tr ? "Mağaza" : "Shop";
                case "shopTitle": return tr ? "MAĞAZA" : "SHOP";
                case "chests": return tr ? "SANDIKLAR" : "CHESTS";
                case "timeSkips": return tr ? "ZAMANI İLERİ SAR" : "SKIP AHEAD";
                case "diamondPacks": return tr ? "ELMAS" : "DIAMONDS";
                case "freeChest": return tr ? "Ücretsiz sandık" : "Free chest";
                case "freeOpen": return tr ? "Hemen aç" : "Open now";
                case "freeAd": return tr ? "Reklam izle ve aç" : "Watch an ad to open";
                case "freeOdds": return tr ? "15 dk altın • %20: +2 elmas" : "15 min of gold • 20%: +2 diamonds";
                case "silverChest": return tr ? "Gümüş sandık" : "Silver chest";
                case "silverOdds": return tr ? "90 dk altın • %50: 10 dk hızlı tamir • %15: +8 elmas" : "90 min of gold • 50%: 10 min faster repairs • 15%: +8 diamonds";
                case "goldChest": return tr ? "Altın sandık" : "Gold chest";
                case "goldOdds": return tr ? "5 saat altın + 15 dk hızlı tamir • %25: +30 elmas" : "5 h of gold + 15 min faster repairs • 25%: +30 diamonds";
                case "skipHour": return tr ? "1 saat ileri sar" : "Skip 1 hour";
                case "skipAd": return tr ? "Reklam izle: 30 dk ileri sar" : "Watch an ad: skip 30 min";
                case "earnNow": return tr ? "Şimdi kazan:" : "Earn now:";
                case "today": return tr ? "Bugün" : "Today";
                case "diamondPacksRow": return tr ? "Elmas paketleri" : "Diamond packs";
                case "diamondPacksHint": return tr ? "Elmas, başlangıç paketi ve reklamsız oyun" : "Diamonds, starter pack and no ads";
                case "chestOpened": return tr ? "SANDIK AÇILDI!" : "CHEST OPENED!";
                case "collect": return tr ? "Topla" : "Collect";
                case "fasterRepairs": return tr ? "dk hızlı tamir" : "min faster repairs";
                case "skipped": return tr ? "Zaman ileri sarıldı:" : "Skipped ahead:";
                case "close": return tr ? "Kapat" : "Close";
                case "scrollHint": return tr ? "Aşağı kaydır" : "Scroll for more";
                case "friendsLink": return tr ? "Arkadaşlar ve hediyeler\nKodunu paylaş, her gün hediye gönder" : "Friends and gifts\nShare your code, send a gift every day";
                default: return key;
            }
        }

        // The saved chest boost becomes the in-game timer (also right after launch).
        private void RestoreSpeedBoost()
        {
            double seconds = (save.speedBoostUntilUtcTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond;
            if (seconds > 0d) partsBoostUntil = Mathf.Max(partsBoostUntil, Time.time + (float)seconds);
        }

        private void BuildShopPanel()
        {
            BuildShopPanelV2();
            ReplaceRowIcon("luckyLink", GiftSprite());
        }

        // v19 list layout, kept for reference; v20 builds the storefront in RepairTownGame.StoreV2.cs.
        private void BuildShopPanelV19()
        {
            RestoreSpeedBoost();
            shopPanel = ModalCard("Shop", new Vector2(760f, 1080f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 478f), new Vector2(720f, 92f));
            ModalLabel("shopTitle", new Vector2(0f, 478f), new Vector2(600f, 62f), 37, Color.white, card);
            StyleRibbonHeader(card, new Color(0.22f, 0.42f, 0.60f));
            MakeButton("shopX", "×", new Vector2(318f, 478f), new Vector2(64f, 56f), () => { shopPanel.SetActive(false); RefreshAll(); }, false, Coral, false, card);
            ModalLabel("shopChests", new Vector2(0f, 398f), new Vector2(680f, 36f), 22, Road, card);
            MakeButton("shopFree", "", new Vector2(0f, 330f), new Vector2(680f, 88f), () => OpenChest(BoxRules.Free), false, new Color(0.40f, 0.62f, 0.42f), false, card);
            MakeButton("shopSilver", "", new Vector2(0f, 232f), new Vector2(680f, 88f), () => OpenChest(BoxRules.Silver), false, new Color(0.42f, 0.56f, 0.70f), false, card);
            MakeButton("shopGold", "", new Vector2(0f, 134f), new Vector2(680f, 88f), () => OpenChest(BoxRules.Gold), false, new Color(0.85f, 0.58f, 0.18f), false, card);
            ModalLabel("shopTime", new Vector2(0f, 58f), new Vector2(680f, 36f), 22, Road, card);
            MakeButton("shopSkip", "", new Vector2(0f, -10f), new Vector2(680f, 88f), SkipHourWithDiamonds, false, Teal, false, card);
            MakeButton("shopSkipAd", "", new Vector2(0f, -108f), new Vector2(680f, 88f), SkipWithAd, false, Gold, false, card);
            ModalLabel("shopDiamondsLabel", new Vector2(0f, -184f), new Vector2(680f, 36f), 22, Road, card);
            MakeButton("shopDiamonds", "", new Vector2(0f, -252f), new Vector2(680f, 88f), () => { shopPanel.SetActive(false); OpenStore(); }, false, new Color(0.30f, 0.62f, 0.85f), false, card);
            MakeButton("shopClose", "", new Vector2(0f, -400f), new Vector2(560f, 72f), () => { shopPanel.SetActive(false); RefreshAll(); }, false, Coral, false, card);
            StyleUpgradeRow("shopFree", 0, new Color(0.40f, 0.62f, 0.42f));
            StyleUpgradeRow("shopSilver", 0, new Color(0.42f, 0.56f, 0.70f));
            StyleUpgradeRow("shopGold", 0, new Color(0.85f, 0.58f, 0.18f));
            StyleUpgradeRow("shopSkip", 5, Teal);
            StyleUpgradeRow("shopSkipAd", 5, Gold);
            StyleUpgradeRow("shopDiamonds", 9, new Color(0.30f, 0.62f, 0.85f));
            foreach (string key in new[] { "shopFree", "shopSilver", "shopGold" }) ReplaceRowIcon(key, GiftSprite());
            ReplaceRowIcon("luckyLink", GiftSprite());
            BuildChestPanel();
        }

        private void OpenShopPanel()
        {
            if (shopPanel == null) return;
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (cityPanel != null) cityPanel.SetActive(false);
            shopPanel.SetActive(true);
            RefreshShopUi();
        }

        private bool ShopPanelOpen() { return (shopPanel != null && shopPanel.activeSelf) || (chestPanel != null && chestPanel.activeSelf); }

        // Called every frame while the shop is open (countdown), otherwise from RefreshAll.
        private void RefreshShopUi()
        {
            if (shopPanel == null) return;
            if (labels.ContainsKey("mobileShop")) labels["mobileShop"].text = ST("shopTab");
            if (labels.ContainsKey("friendsLink")) labels["friendsLink"].text = ST("friendsLink");
            if (labels.ContainsKey("luckyLink")) labels["luckyLink"].text = SideGamesRowText(0);
            if (labels.ContainsKey("matchLink")) labels["matchLink"].text = SideGamesRowText(1);
            if (!shopPanel.activeSelf) return;
            RefreshShopUiV2();
        }

        private void RefreshShopUiV19()
        {
            DateTime now = DateTime.UtcNow;
            labels["shopTitle"].text = ST("shopTitle");
            labels["shopChests"].text = ST("chests");
            labels["shopTime"].text = ST("timeSkips");
            labels["shopDiamondsLabel"].text = ST("diamondPacks");
            labels["shopClose"].text = ST("close");
            bool freeReady = BoxRules.FreeBoxReady(save.freeChestReadyUtcTicks, now);
            bool adOpen = !freeReady && AdService.RewardedReady && save.freeChestAdsToday < BoxRules.FreeBoxAdsPerDay;
            TimeSpan wait = new TimeSpan(Math.Max(0L, save.freeChestReadyUtcTicks - now.Ticks));
            string countdown = ((int)wait.TotalHours).ToString("00") + ":" + wait.Minutes.ToString("00") + ":" + wait.Seconds.ToString("00");
            labels["shopFree"].text = ST("freeChest") + "  •  " + (freeReady ? ST("freeOpen") : adOpen ? ST("freeAd") : countdown) + "\n" + ST("freeOdds");
            buttons["shopFree"].interactable = freeReady || adOpen;
            labels["shopSilver"].text = ST("silverChest") + "  " + BoxRules.DiamondCost[BoxRules.Silver] + " " + T("diamonds") + "\n" + ST("silverOdds");
            buttons["shopSilver"].interactable = save.diamonds >= BoxRules.DiamondCost[BoxRules.Silver];
            labels["shopGold"].text = ST("goldChest") + "  " + BoxRules.DiamondCost[BoxRules.Gold] + " " + T("diamonds") + "\n" + ST("goldOdds");
            buttons["shopGold"].interactable = save.diamonds >= BoxRules.DiamondCost[BoxRules.Gold];
            labels["shopSkip"].text = ST("skipHour") + "  " + BoxRules.SkipHourDiamonds + " " + T("diamonds") + "\n" + ST("earnNow") + " " + TimeSkipCoins(3600).ToString("N0") + " " + T("coins");
            buttons["shopSkip"].interactable = save.diamonds >= BoxRules.SkipHourDiamonds;
            labels["shopSkipAd"].text = ST("skipAd") + "\n" + ST("today") + " " + save.skipAdsToday + "/" + BoxRules.SkipAdsPerDay + "  •  " + TimeSkipCoins(1800).ToString("N0") + " " + T("coins");
            buttons["shopSkipAd"].interactable = save.skipAdsToday < BoxRules.SkipAdsPerDay && AdService.RewardedReady;
            labels["shopDiamonds"].text = ST("diamondPacksRow") + "\n" + ST("diamondPacksHint");
        }

        private void TickShop()
        {
            if (shopPanel == null || !shopPanel.activeSelf || Time.unscaledTime < nextShopRefresh) return;
            nextShopRefresh = Time.unscaledTime + 1f;
            RefreshShopUi();
        }

        private void OpenChest(int kind)
        {
            DateTime now = DateTime.UtcNow;
            if (kind == BoxRules.Free)
            {
                if (BoxRules.FreeBoxReady(save.freeChestReadyUtcTicks, now)) { save.freeChestReadyUtcTicks = BoxRules.NextFreeBox(now); RevealChest(kind); return; }
                if (save.freeChestAdsToday >= BoxRules.FreeBoxAdsPerDay || !AdService.RewardedReady) return;
                AdService.ShowRewarded(ok =>
                {
                    if (!ok) return;
                    save.freeChestAdsToday++;
                    RevealChest(kind);
                });
                return;
            }
            int cost = BoxRules.DiamondCost[kind];
            if (save.diamonds < cost) { OpenStore(); return; }
            save.diamonds -= cost;
            RevealChest(kind);
        }

        // Rewards are granted at once (and saved), then shown with the reveal.
        private void RevealChest(int kind)
        {
            BoxRules.Reward reward = BoxRules.Open(kind, UnityEngine.Random.value);
            long gold = Math.Max(50, TimeSkipCoins(reward.goldMinutes * 60d));
            save.coins += gold;
            save.totalEarned += gold;
            save.diamonds += reward.diamonds;
            if (reward.speedMinutes > 0)
            {
                long from = Math.Max(save.speedBoostUntilUtcTicks, DateTime.UtcNow.Ticks);
                save.speedBoostUntilUtcTicks = from + TimeSpan.FromMinutes(reward.speedMinutes).Ticks;
                RestoreSpeedBoost();
            }
            Save();
            string lines = "+" + gold.ToString("N0") + " " + T("coins");
            if (reward.diamonds > 0) lines += "\n+" + reward.diamonds + " " + T("diamonds");
            if (reward.speedMinutes > 0) lines += "\n" + reward.speedMinutes + " " + ST("fasterRepairs");
            Debug.Log("[Mağaza] Sandık " + kind + " açıldı: " + gold + " altın, " + reward.diamonds + " elmas, " + reward.speedMinutes + " dk hız");
            if (shopPanel != null) shopPanel.SetActive(false);
            if (chestPanel != null) StartCoroutine(PlayChestReveal(kind, lines));
            else Notice(lines.Replace("\n", "  "));
            RefreshAll();
        }

        private void SkipHourWithDiamonds()
        {
            if (save.diamonds < BoxRules.SkipHourDiamonds) { OpenStore(); return; }
            save.diamonds -= BoxRules.SkipHourDiamonds;
            GrantTimeSkip(3600d);
        }

        private void SkipWithAd()
        {
            if (save.skipAdsToday >= BoxRules.SkipAdsPerDay || !AdService.RewardedReady) return;
            AdService.ShowRewarded(ok =>
            {
                if (!ok) return;
                save.skipAdsToday++;
                GrantTimeSkip(1800d);
            });
        }

        private void GrantTimeSkip(double seconds)
        {
            long gold = Math.Max(50, TimeSkipCoins(seconds));
            save.coins += gold;
            save.totalEarned += gold;
            AdvanceBuilds(seconds);
            Save();
            Notice(ST("skipped") + " +" + gold.ToString("N0") + " " + T("coins"));
            Celebrate();
            PlaySound(purchaseSound);
            RefreshAll();
        }

        // ---------- chest reveal ----------

        private void BuildChestPanel()
        {
            chestPanel = Panel("Chest reveal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ChestDimColor);
            chestDim = chestPanel.GetComponent<Image>();
            Transform root = chestPanel.transform;
            chestRays = UiPart("Chest rays", root, new Vector2(0f, 190f), new Vector2(900f, 900f), SunburstSprite(), new Color(1f, 0.88f, 0.45f, 0.42f));
            chestGlow = UiPart("Chest glow", root, new Vector2(0f, 190f), new Vector2(520f, 520f), SoftGlowSprite(), new Color(1f, 0.85f, 0.35f, 0.75f));
            chestRoot = UiPart("Chest", root, new Vector2(0f, 120f), new Vector2(300f, 260f), null, Color.clear);
            chestBody = UiPart("Chest body", chestRoot, new Vector2(0f, -40f), new Vector2(300f, 188f), null, Color.white).GetComponent<Image>();
            chestLid = UiPart("Chest lid", chestRoot, new Vector2(0f, ChestLidRest), new Vector2(300f, 131f), null, Color.white);
            chestLidImage = chestLid.GetComponent<Image>();
            chestFlash = UiPart("Chest flash", root, new Vector2(0f, 190f), new Vector2(520f, 520f), SoftGlowSprite(), new Color(1f, 1f, 1f, 0f));
            chestTitle = UiText("Chest title", root, new Vector2(0f, 400f), new Vector2(760f, 80f), 46, new Color(1f, 0.86f, 0.40f));
            chestChipsRoot = UiPart("Chest rewards", root, new Vector2(0f, -150f), new Vector2(620f, 260f), null, Color.clear);
            chestCollect = MakeButton("chestCollect", "", new Vector2(0f, -360f), new Vector2(460f, 86f), () => { chestPanel.SetActive(false); RefreshAll(); }, false, Teal, false, root);
            chestPanel.SetActive(false);
        }

        private RectTransform UiPart(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private Text UiText(string name, Transform parent, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Text text = obj.GetComponent<Text>();
            text.font = headlineFont;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.5f);
            return text;
        }

        // Overshoot easing for pop-ins: reaches 1 with a small bounce past it on the way.
        private static float EaseOutBack(float k)
        {
            k = Mathf.Clamp01(k) - 1f;
            return 1f + k * k * (2.70158f * k + 1.70158f);
        }

        // Soft radial falloff used for the glow behind the chest and the flash when the lid pops.
        private static Sprite SoftGlowSprite()
        {
            if (softGlowSprite != null) return softGlowSprite;
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) / 64f;
                    float a = Mathf.Clamp01(1f - d);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            texture.Apply();
            softGlowSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return softGlowSprite;
        }

        // Anticipation shake, a flash as the lid flies off, a burst of coins, then the prizes pop in one by one.
        private IEnumerator PlayChestReveal(int kind, string lines)
        {
            chestPanel.SetActive(true);
            PlaySound(chestSound);
            chestPanel.transform.SetAsLastSibling();
            chestBody.sprite = ChestArt.Body(kind);
            chestLidImage.sprite = ChestArt.Lid(kind);
            chestLidImage.color = Color.white;
            chestTitle.text = "";
            labels["chestCollect"].text = ST("collect");
            chestCollect.gameObject.SetActive(false);
            for (int i = chestChipsRoot.childCount - 1; i >= 0; i--) Destroy(chestChipsRoot.GetChild(i).gameObject);
            chestLid.anchoredPosition = new Vector2(0f, ChestLidRest);
            chestLid.localRotation = Quaternion.identity;
            chestGlow.localScale = Vector3.zero;
            chestRays.localScale = Vector3.zero;
            chestFlash.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            chestTitle.rectTransform.localScale = Vector3.zero;
            chestRoot.localScale = Vector3.zero;

            // Drop in with a bounce while the screen dims.
            float t = 0f;
            while (t < 0.4f && chestPanel.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                float k = t / 0.4f;
                chestDim.color = new Color(ChestDimColor.r, ChestDimColor.g, ChestDimColor.b, ChestDimColor.a * Mathf.Clamp01(k * 1.6f));
                chestRoot.anchoredPosition = new Vector2(0f, 120f + 160f * (1f - EaseOutBack(k)));
                chestRoot.localScale = Vector3.one * Mathf.Clamp01(k * 2f);
                yield return null;
            }
            chestRoot.localScale = Vector3.one;

            // The shake builds up, the glow swells behind the lid.
            t = 0f;
            while (t < 0.8f && chestPanel.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                float k = t / 0.8f;
                chestRoot.anchoredPosition = new Vector2(Mathf.Sin(t * 70f) * 9f * k, 120f);
                chestRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 55f) * 4f * k);
                chestRoot.localScale = Vector3.one * (1f + 0.08f * k);
                chestGlow.localScale = Vector3.one * (0.5f * k);
                yield return null;
            }
            chestRoot.anchoredPosition = new Vector2(0f, 120f);
            chestRoot.localRotation = Quaternion.identity;

            Celebrate();
            PlaySound(purchaseSound);
            SpawnChestBurst(kind, lines);

            // The lid flies up and away, fading out so it never sits over the title.
            t = 0f;
            while (t < 0.55f && chestPanel.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.55f);
                float rise = 1f - (1f - k) * (1f - k);
                chestLid.anchoredPosition = new Vector2(-70f * rise, ChestLidRest + 260f * rise - 140f * k * k);
                chestLid.localRotation = Quaternion.Euler(0f, 0f, 38f * rise);
                chestLidImage.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((k - 0.35f) / 0.65f));
                chestRoot.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, k);
                chestGlow.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.15f, rise);
                chestRays.localScale = Vector3.one * rise;
                chestFlash.localScale = Vector3.one * (0.6f + 1.6f * k);
                chestFlash.GetComponent<Image>().color = new Color(1f, 1f, 0.9f, 0.9f * (1f - k));
                yield return null;
            }
            chestLidImage.color = Color.clear;
            chestFlash.GetComponent<Image>().color = Color.clear;

            // Title, then one prize strip at a time.
            t = 0f;
            while (t < 0.3f && chestPanel.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                chestTitle.text = ST("chestOpened");
                chestTitle.rectTransform.localScale = Vector3.one * EaseOutBack(t / 0.3f);
                yield return null;
            }
            chestTitle.rectTransform.localScale = Vector3.one;

            string[] rows = lines.Split('\n');
            RectTransform[] chips = new RectTransform[rows.Length];
            for (int i = 0; i < rows.Length; i++) chips[i] = BuildRewardChip(rows[i], i, rows.Length);
            for (int i = 0; i < chips.Length && chestPanel.activeSelf; i++)
            {
                t = 0f;
                while (t < 0.28f && chestPanel.activeSelf)
                {
                    t += Time.unscaledDeltaTime;
                    chips[i].localScale = Vector3.one * EaseOutBack(t / 0.28f);
                    yield return null;
                }
                chips[i].localScale = Vector3.one;
                yield return new WaitForSecondsRealtime(0.08f);
            }

            chestCollect.gameObject.SetActive(true);
            RectTransform collectRect = chestCollect.GetComponent<RectTransform>();
            t = 0f;
            while (t < 0.25f && chestPanel.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                collectRect.localScale = Vector3.one * EaseOutBack(t / 0.25f);
                yield return null;
            }
            collectRect.localScale = Vector3.one;

            while (chestPanel.activeSelf)
            {
                chestGlow.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 20f);
                chestRays.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 15f);
                chestGlow.localScale = Vector3.one * (1.15f + 0.05f * Mathf.Sin(Time.unscaledTime * 3f));
                yield return null;
            }
        }

        // One prize row: a dark rounded strip with the matching icon on the left.
        private RectTransform BuildRewardChip(string text, int index, int count)
        {
            float y = (count - 1) * 44f - index * 88f;
            RectTransform chip = UiPart("Reward chip", chestChipsRoot, new Vector2(0f, y), new Vector2(560f, 76f), CandyButtonSprite(), new Color(0.13f, 0.22f, 0.34f, 0.96f));
            chip.GetComponent<Image>().type = Image.Type.Sliced;
            string icon = text.Contains(T("diamonds")) ? "gem" : text.Contains(ST("fasterRepairs")) ? "stopwatch" : "coin";
            UiPart("Icon", chip, new Vector2(-232f, 2f), new Vector2(52f, 52f), UiArtIcon(icon), Color.white);
            Text label = UiText("Text", chip, new Vector2(24f, 2f), new Vector2(440f, 60f), 36, Color.white);
            label.text = text;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = 36;
            chip.localScale = Vector3.zero;
            return chip;
        }

        // Coins (and gems for diamond prizes) thrown out of the open chest; they fall with gravity and fade.
        private void SpawnChestBurst(int kind, string lines)
        {
            bool gems = lines.Contains(T("diamonds"));
            int count = kind == BoxRules.Free ? 10 : 16;
            for (int i = 0; i < count; i++)
            {
                bool gem = gems && i % 3 == 0;
                RectTransform piece = UiPart("Burst piece", chestPanel.transform, new Vector2(0f, 200f), Vector2.one * UnityEngine.Random.Range(44f, 64f),
                    gem ? UiArtIcon("gem") : CoinSprite(), Color.white);
                StartCoroutine(FlyBurstPiece(piece));
            }
        }

        private IEnumerator FlyBurstPiece(RectTransform piece)
        {
            Vector2 velocity = new Vector2(UnityEngine.Random.Range(-420f, 420f), UnityEngine.Random.Range(520f, 980f));
            float spin = UnityEngine.Random.Range(-360f, 360f);
            Image image = piece.GetComponent<Image>();
            float t = 0f;
            while (t < 1.1f && piece != null && chestPanel.activeSelf)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                velocity.y -= 1900f * dt;
                piece.anchoredPosition += velocity * dt;
                piece.localRotation = Quaternion.Euler(0f, 0f, spin * t);
                image.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((t - 0.7f) / 0.4f));
                yield return null;
            }
            if (piece != null) Destroy(piece.gameObject);
        }

        // The coloured ribbon header the other panels use, for panels built after PolishModals.
        private static void StyleRibbonHeader(Transform card, Color color)
        {
            foreach (Transform child in card)
            {
                if (child.name != "Modal header") continue;
                Image header = child.GetComponent<Image>();
                header.sprite = RibbonSprite();
                header.color = color;
            }
        }

        // Gift box: body, lid, ribbon and a bow; used for the Shop tab and the chest rows.
        private static Sprite GiftSprite()
        {
            if (giftSprite != null) return giftSprite;
            giftSprite = SmoothSprite(96, (x, y) =>
            {
                bool body = x >= 18f && x <= 78f && y >= 12f && y <= 54f;
                bool lid = x >= 12f && x <= 84f && y >= 57f && y <= 72f;
                bool ribbonGap = (x >= 44f && x <= 52f) && (y < 72f);
                float lx = x - 38f, ly = y - 80f, rx = x - 58f, ry = y - 80f;
                bool bow = (lx * lx / 110f + ly * ly / 40f <= 1f) || (rx * rx / 110f + ry * ry / 40f <= 1f);
                return ((body || lid) && !ribbonGap) || bow;
            });
            return giftSprite;
        }
    }
}
