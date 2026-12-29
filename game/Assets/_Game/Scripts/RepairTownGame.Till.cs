using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Repair income, offline managers and the time-skip menu.
    public sealed partial class RepairTownGame
    {
        private float nextPaymentCoinsAt;
        private static Sprite hourglassSprite;

        private string VT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "manager": return tr ? "Yönetici al" : "Hire a manager";
                case "managerOn": return tr ? "Yönetici çalışıyor" : "Manager at work";
                case "managerHired": return tr ? "Yönetici işe başladı! Çevrimdışı kazanç arttı." : "Manager hired! Offline earnings increased.";
                case "skipTitle": return tr ? "Zamanı hızlandır" : "Speed up time";
                case "skip5": return tr ? "5 dk" : "5 min";
                case "skip15": return tr ? "15 dk" : "15 min";
                case "skip30": return tr ? "30 dk" : "30 min";
                case "skip60": return tr ? "1 saat" : "1 hour";
                case "watchAd": return tr ? "Reklam" : "Ad";
                case "adsUsed": return tr ? "Bugünlük bitti" : "Done for today";
                case "buildsShorter": return tr ? "inşaat kısalır" : "builds shorter";
                case "goTo": return tr ? "Mağazaya git" : "Go to the store";
                default: return key;
            }
        }

        private bool AnyPanelOpen()
        {
            return (shiftPanel != null && shiftPanel.activeSelf) || settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf
                || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || MonetizationPanelOpen() || photoMode
                || ResalePanelOpen() || ArcadePanelOpen() || (companyPanel != null && companyPanel.activeSelf) || (profilePanel != null && profilePanel.activeSelf) || (cityCelebrationPanel != null && cityCelebrationPanel.activeSelf)
                || ExitPanelOpen() || (ratePanel != null && ratePanel.activeSelf) || (splashOverlay != null && splashOverlay.activeSelf)
                || (accountPrivacyPanel != null && accountPrivacyPanel.activeSelf);
        }

        private long PayIntoShop(long reward, Vector3 at)
        {
            reward = ApplyFireIncome(reward);
            if (reward <= 0) return 0;
            PlayerProfileStats.CreditCoins(save, reward);
            if (coinText != null && Time.unscaledTime >= nextPaymentCoinsAt && !AnyPanelOpen())
            {
                nextPaymentCoinsAt = Time.unscaledTime + 0.4f;
                FlyCoins(at + Vector3.up * 1.4f);
            }
            return reward;
        }

        private static long SplitOfflineIncome(GameSave data, DateTime nowUtc)
        {
            if (data.lastSavedUtcTicks <= 0 || data.lastSavedUtcTicks > nowUtc.Ticks) return 0;
            EnsureOfflineTuning();
            ShopSave[] states = { data.appliances, data.phones, data.computers, data.bicycles };
            long credited = 0;
            for (int i = 0; i < states.Length; i++)
            {
                long openFrom = data.lastSavedUtcTicks;
                if (data.buildKind != null && i < data.buildKind.Length && data.buildKind[i] == BuildRules.Opening
                    && data.buildUntilUtcTicks != null && i < data.buildUntilUtcTicks.Length)
                    openFrom = Math.Max(openFrom, data.buildUntilUtcTicks[i]);
                double seconds = (nowUtc.Ticks - openFrom) / (double)TimeSpan.TicksPerSecond;
                credited += RegisterRules.OfflineIncome(i, states[i], offlineTuning[i], seconds, data.cityIndex, data.managers[i]);
            }
            return credited;
        }

        private System.Collections.IEnumerator ShowMigratedTillCoins()
        {
            yield return new WaitUntil(() => !AnyPanelOpen() && !TutorialActive);
            string amount = save.migratedTillCoins.ToString("N0");
            Notice(save.language == "tr" ? "Kasadaki " + amount + " altın hesabına eklendi."
                : amount + " gold from your tills has been credited.");
        }

        private void HireManager()
        {
            if (selectedResaleStore >= 0 || selectedShop < 0 || selectedShop >= shops.Length) return;
            int index = selectedShop;
            if (save.managers[index] || !shops[index].state.unlocked) return;
            if (!Spend(RegisterRules.ManagerPrice(index, save.cityIndex))) return;
            save.managers[index] = true;
            Celebrate();
            PlaySound(purchaseSound);
            Notice(VT("managerHired"));
            Debug.Log("[Yönetici] Dükkân " + index + " yönetici aldı");
            Save();
            RefreshAll();
        }

        // ---------- hourglass ----------

        private Button hourglass;
        private RectTransform hourglassIcon;
        private GameObject skipTray;
        private readonly int[] skipMinutes = { 5, 15, 30, 60 };
        private readonly int[] skipDiamonds = { 0, 6, 11, BoxRules.SkipHourDiamonds };

        private void BuildHourglass()
        {
            hourglass = MakeButton("hourglass", "", Vector2.zero, new Vector2(96f, 96f), ToggleSkipTray, false, new Color(0.36f, 0.30f, 0.62f));
            RectTransform rect = hourglass.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-14f, bottomCardTop + 176f);
            Image face = hourglass.GetComponent<Image>();
            face.sprite = DiscSprite();
            face.type = Image.Type.Simple;
            UiPart("Hourglass rim", hourglass.transform, Vector2.zero, new Vector2(96f, 96f), RingSprite(), new Color(1f, 1f, 1f, 0.85f));
            hourglassIcon = UiPart("Hourglass icon", hourglass.transform, Vector2.zero, new Vector2(54f, 54f), HourglassSprite(), new Color(1f, 0.86f, 0.45f));
            labels["hourglass"].text = "";

            skipTray = new GameObject("Skip tray", typeof(RectTransform), typeof(Image));
            skipTray.transform.SetParent(safeRoot, false);
            RectTransform trayRect = skipTray.GetComponent<RectTransform>();
            trayRect.anchorMin = trayRect.anchorMax = new Vector2(1f, 0f);
            trayRect.pivot = new Vector2(1f, 0f);
            trayRect.anchoredPosition = new Vector2(-14f, bottomCardTop + 282f);
            trayRect.sizeDelta = new Vector2(380f, 410f);
            Image trayImage = skipTray.GetComponent<Image>();
            trayImage.sprite = RoundedUiSprite();
            trayImage.type = Image.Type.Sliced;
            trayImage.color = new Color(0.99f, 0.97f, 0.90f, 0.98f);
            skipTray.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.3f);
            ModalLabel("skipTitle", new Vector2(0f, 172f), new Vector2(340f, 44f), 28, Navy, skipTray.transform);
            Color[] colors = { Gold, Teal, new Color(0.30f, 0.62f, 0.85f), new Color(0.50f, 0.42f, 0.78f) };
            for (int i = 0; i < skipMinutes.Length; i++)
            {
                int slot = i;
                MakeButton("skip" + i, "", new Vector2(0f, 104f - i * 84f), new Vector2(350f, 76f), () => UseQuickSkip(slot), false, colors[i], false, skipTray.transform);
                Text text = labels["skip" + i];
                text.alignment = TextAnchor.MiddleLeft;
                text.fontSize = 24;
                text.resizeTextMaxSize = 24;
                text.rectTransform.offsetMin = new Vector2(18f, 4f);
            }
            skipTray.SetActive(false);
        }

        private void ToggleSkipTray()
        {
            if (skipTray == null) return;
            bool open = !skipTray.activeSelf;
            skipTray.SetActive(open);
            if (open) { skipTray.transform.SetAsLastSibling(); RefreshSkipTray(); }
        }

        private void ResetShopDayIfNeeded()
        {
            DateTime now = DateTime.UtcNow;
            if (BoxRules.SameUtcDay(save.shopDayUtcTicks, now)) return;
            save.shopDayUtcTicks = now.Ticks;
            save.freeChestAdsToday = 0;
            save.skipAdsToday = 0;
            save.quickSkipAdsToday = 0;
        }

        private void RefreshSkipTray()
        {
            if (skipTray == null || !skipTray.activeSelf) return;
            ResetShopDayIfNeeded();
            labels["skipTitle"].text = VT("skipTitle");
            bool building = false;
            for (int i = 0; i < shops.Length; i++) building |= ShopUnderConstruction(i);
            string[] names = { VT("skip5"), VT("skip15"), VT("skip30"), VT("skip60") };
            for (int i = 0; i < skipMinutes.Length; i++)
            {
                string price = i == 0
                    ? (save.quickSkipAdsToday < QuickSkipAdsPerDay ? VT("watchAd") + " " + (QuickSkipAdsPerDay - save.quickSkipAdsToday) : VT("adsUsed"))
                    : DiamondCount(skipDiamonds[i]);
                string gain = "+" + Math.Max(50, TimeSkipCoins(skipMinutes[i] * 60d)).ToString("N0") + " " + T("coins") + (building ? " • " + VT("buildsShorter") : "");
                labels["skip" + i].text = names[i] + "   " + price + "\n" + gain;
                buttons["skip" + i].interactable = i == 0 ? save.quickSkipAdsToday < QuickSkipAdsPerDay && RewardReady : true;
            }
        }

        private const int QuickSkipAdsPerDay = 6;

        private void UseQuickSkip(int slot)
        {
            ResetShopDayIfNeeded();
            double seconds = skipMinutes[slot] * 60d;
            if (slot == 0)
            {
                if (save.quickSkipAdsToday >= QuickSkipAdsPerDay || !RewardReady) return;
                ShowTrackedRewardedAd(ok =>
                {
                    if (!ok) { Notice(T("adNoReward")); return; }
                    save.quickSkipAdsToday++;
                    GrantTimeSkip(seconds);
                    RefreshSkipTray();
                });
                return;
            }
            if (save.diamonds < skipDiamonds[slot]) { skipTray.SetActive(false); OpenStore(); return; }
            save.diamonds -= skipDiamonds[slot];
            GrantTimeSkip(seconds);
            RefreshSkipTray();
        }

        // Skipping time also moves every building site forward.
        private void AdvanceBuilds(double seconds)
        {
            EnsureBuildArrays();
            for (int i = 0; i < shops.Length; i++)
            {
                if (!ShopUnderConstruction(i)) continue;
                save.buildUntilUtcTicks[i] -= (long)(seconds * TimeSpan.TicksPerSecond);
            }
            TickConstruction(0f, true);
        }

        private void TickHourglass()
        {
            if (hourglass == null || skipTray == null || hourglassIcon == null) return;
            bool usable = FeatureEnabled(Feature.TimeSkip) && !AnyPanelOpen() && !TutorialActive;
            SetVisible(hourglass.gameObject, usable);
            if (!usable && skipTray.activeSelf) skipTray.SetActive(false);
            // The sand runs for four seconds, then the glass turns over.
            float t = Time.unscaledTime % 4f;
            float turn = t > 3.5f ? Mathf.SmoothStep(0f, 180f, (t - 3.5f) / 0.5f) : 0f;
            hourglassIcon.localRotation = Quaternion.Euler(0f, 0f, turn);
        }

        private static Sprite HourglassSprite()
        {
            if (hourglassSprite != null) return hourglassSprite;
            hourglassSprite = SmoothSprite(96, (x, y) =>
            {
                bool caps = x >= 20f && x <= 76f && ((y >= 10f && y <= 18f) || (y >= 78f && y <= 86f));
                float half = Mathf.Abs(y - 48f);
                float width = 4f + half * 0.78f;
                bool glassOuter = y > 18f && y < 78f && Mathf.Abs(x - 48f) <= width;
                bool glassInner = y > 22f && y < 74f && Mathf.Abs(x - 48f) <= width - 5f;
                bool sandBottom = y > 22f && y < 38f && Mathf.Abs(x - 48f) <= width - 5f;
                bool sandTop = y > 60f && y < 72f && Mathf.Abs(x - 48f) <= width - 9f;
                bool stream = y >= 38f && y <= 60f && Mathf.Abs(x - 48f) <= 1.6f;
                return caps || (glassOuter && !glassInner) || sandBottom || sandTop || stream;
            });
            return hourglassSprite;
        }
    }
}
