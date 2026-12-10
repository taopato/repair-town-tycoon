using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Rewarded ads, the shop, the welcome-back reward and the unlock bubbles over locked lots.
    public sealed partial class RepairTownGame
    {
        private static readonly Color Gold = new Color(0.96f, 0.71f, 0.22f);
        private GameObject storePanel;
        private GameObject offlinePanel;
        private readonly Button[] lotBubbles = new Button[4];
        private int upgradePurchasesWhileOpen;
        private float nextMonetizationRefresh;
        private bool offlineDoubled;

        private void StartMonetization(bool instantForTests)
        {
            AdService.Create(instantForTests);
            PurchaseService.Create(instantForTests, OnProductGranted, OnProductRestored, key => { Notice(T(key)); if (supportPanel != null && supportPanel.activeSelf) { supportStatus = T(key); RefreshSupportPanel(); } });
        }

        private void OnProductGranted(string productId, string orderId)
        {
            if (!MonetizationRules.GrantPurchase(save, productId, orderId)) return;
            PlaySound(purchaseSound);
            Notice(T("purchaseThanks"));
            ClaimPendingPacks();
            Save();
            RefreshAll();
        }

        private void OnProductRestored(string productId)
        {
            if (!MonetizationRules.RestoreEntitlement(save, productId)) return;
            Save();
            RefreshAll();
        }

        private void WatchDiamondAd()
        {
            if (MonetizationRules.DiamondAdsLeft(save, DateTime.UtcNow) <= 0) { Notice(T("adDiamondsDone")); return; }
            ShowTrackedRewardedAd(earned =>
            {
                if (!earned) { Notice(T("adNoReward")); return; }
                if (!MonetizationRules.GrantAdDiamonds(save, DateTime.UtcNow)) return;
                PlaySound(rewardSound);
                Notice("+" + MonetizationRules.DiamondsPerAd + " " + T("diamonds"));
                Save();
                RefreshAll();
            });
        }

        private void DoubleOfflineReward()
        {
            if (offlineDoubled) return;
            ShowTrackedRewardedAd(earned =>
            {
                if (!earned) { Notice(T("adNoReward")); return; }
                offlineDoubled = true;
                GrantReturnAdBoost();
                PlayerProfileStats.CreditCoins(save, offlineEarned);
                PlaySound(rewardSound);
                offlinePanel.SetActive(false);
                Notice(T("offlineEarned") + " +" + offlineEarned * 2 + " " + T("coins"));
                Save();
                RefreshAll();
            });
        }

        // Diamond counter, "not enough diamonds" and the old store links open the new shop at the diamond packs.
        private void OpenStore()
        {
            if (shopPanel != null) { OpenShopAtDiamonds(); return; }
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            storePanel.SetActive(true);
            RefreshAll();
        }

        private void ShowWelcomeBack()
        {
            if (!MonetizationRules.OfflineDoubleOffered(offlineEarned)) return;
            offlinePanel.SetActive(true);
            RefreshAll();
        }

        private void OpenPrivacy()
        {
            if (accountPrivacyPanel == null) BuildAccountPrivacy();
            accountDeletionConfirmed = false;
            accountPrivacyStatus = "";
            accountPrivacyPanel.SetActive(true);
            accountPrivacyPanel.transform.SetAsLastSibling();
            RefreshAccountPrivacy();
        }

        private void BuildLotBubbles()
        {
            for (int i = 1; i < lotBubbles.Length; i++)
            {
                int index = i;
                Button bubble = MakeButton("lotBubble" + i, "", Vector2.zero, new Vector2(230f, 62f), () => TapLotBubble(index), false, Cream);
                RectTransform rect = bubble.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                Image face = bubble.GetComponent<Image>();
                face.sprite = RoundedUiSprite();
                face.type = Image.Type.Sliced;
                bubble.GetComponent<Outline>().enabled = false;
                bubble.GetComponent<Shadow>().effectColor = new Color(0.05f, 0.10f, 0.14f, 0.22f);
                bubble.GetComponent<Shadow>().effectDistance = new Vector2(0f, -3f);
                labels["lotBubble" + i].fontSize = 25;
                labels["lotBubble" + i].resizeTextMinSize = 25;
                labels["lotBubble" + i].resizeTextMaxSize = 25;
                labels["lotBubble" + i].color = Navy;
                bubble.gameObject.SetActive(false);
                lotBubbles[i] = bubble;
            }
        }

        private void TapLotBubble(int index)
        {
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : !save.bicycles.unlocked ? 3 : 4;
            if (index != next) { Notice(T("unlockEarlier")); return; }
            if (shops[index - 1].state.stations < 2)
            {
                SelectShop(index - 1);
                upgradesPanel.SetActive(true);
                RefreshAll();
                return;
            }
            UnlockNextShop();
        }

        private void BuildBoostButton()
        {
            Button boost = MakeButton("adBoost", "", Vector2.zero, new Vector2(220f, 66f), OpenCampaignPanel, false, Gold);
            labels["adBoost"].fontSize = 24;
            labels["adBoost"].resizeTextMaxSize = 24;
            RectTransform rect = boost.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-20f, 110f);
            boost.gameObject.SetActive(false);
        }

        // Runs after ApplyPortraitLayout so the button sits just above the bottom status bar.
        private void LayoutBoostButtonForPortrait()
        {
            buttons["adBoost"].GetComponent<RectTransform>().anchoredPosition = new Vector2(-12f, bottomCardTop + 14f);
            buttons["moveCityHud"].GetComponent<RectTransform>().anchoredPosition = new Vector2(-12f, bottomCardTop + 90f);
        }

        // The diamond counter opens the shop; a small plus badge shows that it can be tapped.
        private void AddStoreEntryToDiamonds(GameObject diamondPill)
        {
            GameObject hit = new GameObject("storeEntry", typeof(RectTransform), typeof(Image), typeof(Button));
            hit.transform.SetParent(diamondPill.transform, false);
            RectTransform hitRect = hit.GetComponent<RectTransform>();
            hitRect.anchorMin = Vector2.zero;
            hitRect.anchorMax = Vector2.one;
            hitRect.offsetMin = hitRect.offsetMax = Vector2.zero;
            hit.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            Button button = hit.GetComponent<Button>();
            button.onClick.AddListener(OpenStore);
            buttons["storeEntry"] = button;
            GameObject badge = new GameObject("Store plus badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(diamondPill.transform, false);
            RectTransform badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, 0f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(10f, 8f);
            badgeRect.sizeDelta = new Vector2(30f, 30f);
            Image badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = MobileIconFactory.Circle();
            badgeImage.color = Teal;
            badgeImage.raycastTarget = false;
            GameObject plus = new GameObject("Plus", typeof(RectTransform), typeof(Text));
            plus.transform.SetParent(badge.transform, false);
            RectTransform plusRect = plus.GetComponent<RectTransform>();
            plusRect.anchorMin = Vector2.zero;
            plusRect.anchorMax = Vector2.one;
            plusRect.offsetMin = plusRect.offsetMax = Vector2.zero;
            Text plusText = plus.GetComponent<Text>();
            plusText.font = buttonFont;
            plusText.text = "+";
            plusText.raycastTarget = false;
            plusText.fontSize = 26;
            plusText.alignment = TextAnchor.MiddleCenter;
            // A single glyph in a small disc: let the line box overflow so the font's tall line height never hides it.
            plusText.horizontalOverflow = HorizontalWrapMode.Overflow;
            plusText.verticalOverflow = VerticalWrapMode.Overflow;
            plusText.color = Color.white;
            plusText.raycastTarget = false;
        }

        private GameObject ModalCard(string name, Vector2 size, out Transform card)
        {
            GameObject backdrop = Panel(name + " backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.72f));
            GameObject cardObject = new GameObject(name + " card", typeof(RectTransform), typeof(Image));
            cardObject.transform.SetParent(backdrop.transform, false);
            RectTransform rect = cardObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            Image image = cardObject.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = Cream;
            card = cardObject.transform;
            backdrop.SetActive(false);
            return backdrop;
        }

        private void BuildStorePanel()
        {
            storePanel = ModalCard("Store", new Vector2(760f, 900f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 380f), new Vector2(720f, 100f));
            ModalLabel("storeTitle", new Vector2(0f, 380f), new Vector2(640f, 65f), 37, Color.white, card);
            ModalLabel("storeHint", new Vector2(0f, 300f), new Vector2(680f, 50f), 22, Road, card);
            string[] keys = { "buyStarter", "buyRemoveAds", "buyGems50", "buyGems300" };
            string[] products = { MonetizationRules.StarterPack, MonetizationRules.RemoveAds, MonetizationRules.Gems50, MonetizationRules.Gems300 };
            int[] icons = { 3, 3, 9, 9 };
            Color[] colors = { Gold, Coral, Teal, Teal };
            for (int i = 0; i < keys.Length; i++)
            {
                string product = products[i];
                MakeButton(keys[i], "", new Vector2(0f, 200f - i * 105f), new Vector2(680f, 96f), () => PurchaseService.Buy(product), false, colors[i], false, card);
                StyleUpgradeRow(keys[i], icons[i], colors[i]);
            }
            buttons["buyRemoveAds"].gameObject.SetActive(false);
            ((RectTransform)buttons["buyGems50"].transform).anchoredPosition = new Vector2(0f, 95f);
            ((RectTransform)buttons["buyGems300"].transform).anchoredPosition = new Vector2(0f, -10f);
            MakeButton("restorePurchases", "", new Vector2(0f, -225f), new Vector2(420f, 64f), PurchaseService.Restore, false, Navy, false, card);
            ModalLabel("storeLegal", new Vector2(0f, -300f), new Vector2(680f, 60f), 19, Road, card);
            MakeButton("storeClose", "", new Vector2(0f, -385f), new Vector2(570f, 64f), () => storePanel.SetActive(false), false, Coral, false, card);
        }

        private bool MonetizationPanelOpen()
        {
            return (storePanel != null && storePanel.activeSelf) || (offlinePanel != null && offlinePanel.activeSelf)
                || (companyPanel != null && companyPanel.activeSelf) || (miniGamePanel != null && miniGamePanel.activeSelf)
                || (campaignPanel != null && campaignPanel.activeSelf) || (moveCityPanel != null && moveCityPanel.activeSelf) || ShopPanelOpen() || FriendsPanelOpen() || ResalePanelOpen() || ArcadePanelOpen() || CustomizePanelOpen();
        }

        private void RefreshMonetizationUi()
        {
            if (storePanel == null) return;
            DateTime now = DateTime.UtcNow;
            RefreshCampaignUi();

            int adsLeft = MonetizationRules.DiamondAdsLeft(save, now);
            labels["adDiamonds"].text = adsLeft > 0 ? T("adDiamonds") + "  (" + adsLeft + "/" + MonetizationRules.DiamondAdsPerDay + ")" : T("adDiamondsDone");
            buttons["adDiamonds"].interactable = adsLeft > 0 && RewardReady;

            labels["storeTitle"].text = T("storeTitle");
            labels["storeHint"].text = PurchaseService.Ready ? T("storeHint") : T("storeUnavailable");
            labels["buyStarter"].text = save.starterPackClaimed ? T("storeStarterOwned") : T("storeStarter") + "\n" + PurchaseService.PriceText(MonetizationRules.StarterPack);
            labels["buyRemoveAds"].text = save.removeAds ? T("storeRemoveAdsOwned") : T("storeRemoveAds") + "  " + PurchaseService.PriceText(MonetizationRules.RemoveAds) + "\n" + T("storeRemoveAdsHint");
            labels["buyGems50"].text = "50 " + T("diamonds") + "  " + PurchaseService.PriceText(MonetizationRules.Gems50);
            labels["buyGems300"].text = "300 " + T("diamonds") + "  " + PurchaseService.PriceText(MonetizationRules.Gems300);
            buttons["buyStarter"].interactable = PurchaseService.Ready && !save.starterPackClaimed;
            buttons["buyRemoveAds"].interactable = PurchaseService.Ready && !save.removeAds;
            buttons["buyGems50"].interactable = PurchaseService.Ready;
            buttons["buyGems300"].interactable = PurchaseService.Ready;
            labels["restorePurchases"].text = T("storeRestore");
            buttons["restorePurchases"].interactable = PurchaseService.Ready;
            labels["storeLegal"].text = T("storeLegal");
            labels["storeClose"].text = T("continue");

            labels["welcomeBack"].text = T("welcomeBack");
            bool tr = save.language == "tr";
            int waiting = shops[0].queue.Count;
            labels["offlineBody"].text = (tr ? "Sen yokken kazanılan altın" : "Gold earned while away")
                + (waiting > 0 ? (tr ? "\nMüşteriler sırada: " : "\nCustomers waiting: ") + waiting : "");
            labels["offlineAmount"].text = "+" + offlineEarned.ToString("N0") + " " + T("coins");
            labels["offlineDouble"].text = RewardReady ? (tr ? "Reklam · 2× ödül ve 4 sa kazanç" : "Ad · 2× reward and 4 h boost") : T("adLoading");
            buttons["offlineDouble"].interactable = RewardReady && !offlineDoubled;
            labels["offlineCollect"].text = T("offlineCollect");
            RefreshLotBubbleText();
        }

        private void RefreshLotBubbleText()
        {
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : !save.bicycles.unlocked ? 3 : 4;
            for (int i = 1; i < lotBubbles.Length; i++)
            {
                if (lotBubbles[i] == null) continue;
                ShopRuntime shop = shops[i];
                bool hasPrerequisite = i == next && shops[i - 1].state.stations >= 2;
                bool ready = hasPrerequisite && save.coins >= ShopUnlockPrice(shop);
                labels["lotBubble" + i].text = hasPrerequisite
                    ? (save.language == "tr" ? "AÇ  ·  " : "OPEN  ·  ") + ShopUnlockPrice(shop).ToString("N0")
                    : (save.language == "tr" ? "2. TEZGÂHA GİT" : "GET 2ND BENCH");
                lotBubbles[i].GetComponent<Image>().color = ready ? new Color(1f, 0.86f, 0.49f, 0.98f) : new Color(0.99f, 0.96f, 0.86f, 0.96f);
            }
        }

        // Keeps each unlock bubble over its lot; hidden behind panels and for opened shops.
        private void PositionLotBubbles()
        {
            if (lotBubbles[1] == null || gameCamera == null) return;
            bool panelOpen = settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf
                || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || cityCelebrationPanel.activeSelf || MonetizationPanelOpen();
            for (int i = 1; i < lotBubbles.Length; i++)
            {
                Button bubble = lotBubbles[i];
                int nextLot = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : !save.bicycles.unlocked ? 3 : 4;
                // The lot itself already has a sign. Show the purchase callout only while
                // inspecting the next unlockable lot; distant badges obscure the town.
                Vector2 focusDelta = new Vector2(cameraController.TargetX - shops[i].center.x,
                    cameraController.TargetZ - CameraController.ShopFocusOffset - shops[i].center.z);
                bool inspectingLot = cameraController.ZoomedIn && focusDelta.sqrMagnitude < 36f;
                bool show = !panelOpen && !shops[i].state.unlocked && i == nextLot && inspectingLot;
                bool showSign = !panelOpen && !shops[i].state.unlocked && (inspectingLot || !cameraController.ZoomedIn);
                if (lotSignRoots[i] != null && lotSignRoots[i].gameObject.activeSelf != showSign)
                    lotSignRoots[i].gameObject.SetActive(showSign);
                // Anchor the callout over the empty plot, below its physical sign.
                Vector3 screen = gameCamera.WorldToScreenPoint(shops[i].center + new Vector3(0f, 0.7f, -1.5f));
                show &= screen.z > 0f && screen.x > -150f && screen.x < Screen.width + 150f && screen.y > Screen.height * 0.24f && screen.y < Screen.height * 0.88f;
                if (bubble.gameObject.activeSelf != show) bubble.gameObject.SetActive(show);
                if (!show) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screen, null, out Vector2 local);
                RectTransform rect = bubble.GetComponent<RectTransform>();
                // A lot near the screen edge keeps its whole bubble on screen.
                float halfWidth = rect.sizeDelta.x * 0.5f + 8f;
                local.x = Mathf.Clamp(local.x, safeRoot.rect.xMin + halfWidth, safeRoot.rect.xMax - halfWidth);
                // Moving a UI element rebuilds the canvas; skip sub-pixel changes while the camera rests.
                if ((rect.anchoredPosition - local).sqrMagnitude > 0.25f) rect.anchoredPosition = local;
            }
            // Future resale lots use the same physical permit treatment and stay
            // out of the HUD until the camera visits that particular plot.
            for (int i = 4; i < lotSignRoots.Length; i++)
            {
                if (lotSignRoots[i] == null) continue;
                bool unlocked = i == 4 ? save.city.electronics.unlocked : save.city.furnishings.unlocked;
                bool show = !panelOpen && !unlocked && cameraController.ZoomedIn && selectedResaleStore == i - 4;
                if (lotSignRoots[i].gameObject.activeSelf != show) lotSignRoots[i].gameObject.SetActive(show);
            }
        }

        private void TickMonetizationUi()
        {
            PositionLotBubbles();
            if (Time.unscaledTime < nextMonetizationRefresh) return;
            nextMonetizationRefresh = Time.unscaledTime + 0.5f;
            RefreshMonetizationUi();
        }

        private void RunMonetizationTest()
        {
            try
            {
                StartMonetization(true);
                save.boostUntilUtcTicks = 0;
                RefreshAll();
                RefreshAll();
                bool boostButton = !buttons["adBoost"].gameObject.activeSelf && buttons.ContainsKey("campaignsLink") && buttons["campaign2"].interactable;
                buttons["campaign2"].onClick.Invoke();
                bool boost = MonetizationRules.BoostActive(save, DateTime.UtcNow) && MonetizationRules.BoostedReward(save, DateTime.UtcNow, 15) == 30;
                for (int i = 0; i < 5; i++) buttons["campaign2"].onClick.Invoke();
                boost &= MonetizationRules.BoostRemaining(save, DateTime.UtcNow) <= MonetizationRules.MaxBoost;

                int diamondsBefore = save.diamonds;
                save.adDiamondDayUtcTicks = 0;
                for (int i = 0; i < MonetizationRules.DiamondAdsPerDay + 2; i++) { RefreshAll(); buttons["adDiamonds"].onClick.Invoke(); }
                RefreshAll();
                bool adDiamonds = save.diamonds == diamondsBefore + MonetizationRules.DiamondsPerAd * MonetizationRules.DiamondAdsPerDay && !buttons["adDiamonds"].interactable;

                diamondsBefore = save.diamonds;
                buttons["buyGems50"].onClick.Invoke();
                OnProductGranted(MonetizationRules.Gems300, "order-1");
                OnProductGranted(MonetizationRules.Gems300, "order-1");
                bool gems = save.diamonds == diamondsBefore + 350;

                save.removeAds = false;
                bool interstitialBefore = MonetizationRules.InterstitialAllowed(save, 1000, 1000, 1000);
                buttons["buyRemoveAds"].onClick.Invoke();
                RefreshAll();
                bool removeAds = interstitialBefore && save.removeAds && !MonetizationRules.InterstitialAllowed(save, 1000, 1000, 1000) && !buttons["buyRemoveAds"].interactable;

                long coinsBefore = save.coins;
                offlineEarned = 500;
                offlineDoubled = false;
                ShowWelcomeBack();
                RefreshAll();
                bool welcome = offlinePanel.activeSelf && buttons["offlineDouble"].interactable;
                buttons["offlineDouble"].onClick.Invoke();
                welcome &= save.coins == coinsBefore + 500 && !offlinePanel.activeSelf;
                bool fourHours = MonetizationRules.BoostRemaining(save, DateTime.UtcNow) > TimeSpan.FromMinutes(239);
                bool tracked = save.rewardedAdOffers > 0 && save.rewardedAdCompletions == save.rewardedAdOffers;
                ShopRuntime first = shops[0];
                SeedOpeningQueue();
                while (first.queue.Count < first.queueLimit)
                {
                    int before = first.queue.Count;
                    Spawn(first);
                    if (first.queue.Count == before) break;
                }
                SelectShop(0);
                SpeedQueueWithRewardedAd();
                bool queueBoost = Time.time < queueRushUntil[0] && !QueueReadyForAd(0);

                OpenStore();
                bool store = shopPanel != null ? shopPanel.activeSelf : storePanel.activeSelf;
                buttons[shopPanel != null ? "shopX" : "storeClose"].onClick.Invoke();
                store &= !(shopPanel != null ? shopPanel.activeSelf : storePanel.activeSelf);

                bool bubbles = true;
                if (!save.phones.unlocked)
                {
                    cameraController.ZoomToShop(shops[1].center);
                    cameraController.Snap();
                    RefreshAll();
                    PositionLotBubbles();
                    bubbles = lotBubbles[1].gameObject.activeSelf;
                }

                save.coins = 1000000;
                RefreshAll();
                buttons["campaign0"].onClick.Invoke();
                bool campaigns = CampaignRules.Active(save, CampaignKind.Flyers, DateTime.UtcNow) && save.coins < 1000000;
                RefreshAdSurfaces(true);
                foreach (AdSurface surface in adSurfaces)
                    if (Array.IndexOf(surface.kinds, CampaignKind.Flyers) >= 0) campaigns &= surface.ours;
                SelectShop(0);
                long rewardBefore = RewardForShop(shops[0]);
                RefreshAll();
                buttons["decor"].onClick.Invoke();
                bool decor = shops[0].state.decorLevel == 1 && shops[0].decor[0].activeSelf && !shops[0].decor[1].activeSelf
                    && RewardForShop(shops[0]) >= rewardBefore;
                bool passed = boostButton && boost && adDiamonds && gems && removeAds && welcome && store && bubbles && campaigns && decor && fourHours && tracked && queueBoost;
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity monetization test: boostButton=" + boostButton + ", boost=" + boost + ", adDiamonds=" + adDiamonds + ", gems=" + gems + ", removeAds=" + removeAds + ", welcome=" + welcome + ", store=" + store + ", bubbles=" + bubbles + ", campaigns=" + campaigns + ", decor=" + decor + ", fourHours=" + fourHours + ", tracked=" + tracked + ", queueAd=" + queueBoost);
                Application.Quit(passed ? 0 : 1);
            }
            catch (Exception error) { Debug.LogError("FAIL Unity monetization test: " + error); Application.Quit(1); }
        }
    }
}
