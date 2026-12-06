using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Tills and managers. Every repair pays into the shop's till; a ring beside the shop sign fills up, and when it is
    // full a gold till pops out and the shop earns nothing more until the player taps it. A manager empties the till
    // on his own, also while the game is closed. Plus the hourglass: skip 5, 15, 30 or 60 minutes at any time.
    public sealed partial class RepairTownGame
    {
        private readonly Button[] tillBubbles = new Button[4];
        private readonly Image[] tillRings = new Image[4];
        private readonly Image[] tillIcons = new Image[4];
        private readonly Text[] tillAmounts = new Text[4];
        private readonly long[] tillCapacity = new long[4];
        private readonly long[] largestPayment = new long[4];
        private readonly float[] tillFullNoticeAt = new float[4];
        private readonly Transform[] roofSignRoot = new Transform[4];
        private float nextTillCapacity;
        private Action<float> tickTills;
        private static Sprite tillSprite, hourglassSprite;
        private long offlineInTills;

        private string VT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "tillFull": return tr ? "Kasa dolu!" : "Till full!";
                case "tillFirstFull": return tr ? "Kasa doldu! Dokun ve altınları al. Yönetici alırsan kasayı kendisi boşaltır." : "The till is full! Tap it to take the gold. A manager empties it for you.";
                case "tillCollected": return tr ? "Kasa boşaltıldı" : "Till emptied";
                case "tillsWaiting": return tr ? "Kasalarında altın birikti; dükkânların yanındaki kasalara dokun:" : "Gold is waiting in your tills; tap the tills beside your shops:";
                case "manager": return tr ? "Yönetici al" : "Hire a manager";
                case "managerHint": return tr ? "Kasayı kendisi boşaltır, uygulama kapalıyken de kazanır" : "Empties the till for you, earns while the game is closed";
                case "managerOn": return tr ? "Yönetici çalışıyor" : "Manager at work";
                case "managerOnHint": return tr ? "Kasa otomatik toplanıyor" : "The till empties itself";
                case "managerHired": return tr ? "Yönetici işe başladı! Bu dükkânın kasası artık kendiliğinden boşalıyor." : "Manager hired! This shop's till now empties itself.";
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

        private void EnsureTillArrays()
        {
            if (save.tills == null || save.tills.Length < 4) save.tills = new long[4];
            if (save.managers == null || save.managers.Length < 4) save.managers = new bool[4];
        }

        private bool ManagerHired(int index) { EnsureTillArrays(); return save.managers[index]; }

        // Floating world buttons (tills, hourglass) hide behind every window.
        private bool AnyPanelOpen()
        {
            return (shiftPanel != null && shiftPanel.activeSelf) || settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf
                || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || MonetizationPanelOpen() || photoMode
                || ResalePanelOpen() || ArcadePanelOpen() || (companyPanel != null && companyPanel.activeSelf) || (profilePanel != null && profilePanel.activeSelf) || (cityCelebrationPanel != null && cityCelebrationPanel.activeSelf)
                || (ratePanel != null && ratePanel.activeSelf) || (splashOverlay != null && splashOverlay.activeSelf)
                || (accountPrivacyPanel != null && accountPrivacyPanel.activeSelf);
        }

        // Every repair payment goes through here. Test runs and shops with a manager are paid straight away.
        private long PayIntoShop(ShopRuntime shop, long reward, Vector3 at)
        {
            reward = ApplyFireIncome(reward);
            if (reward <= 0) return 0;
            int index = shop.index;
            largestPayment[index] = Math.Max(largestPayment[index], reward);
            if (smokeMode || economyMode || index == 0 && save.applianceJobs == 0 || tillBubbles[index] == null || stoppedSystems.Contains("Kasa") || ManagerHired(index))
            {
                PlayerProfileStats.CreditCoins(save, reward);
                return reward;
            }
            if (tillCapacity[index] <= 0) RefreshTillCapacity(index);
            long taken = RegisterRules.Deposit(ref save.tills[index], tillCapacity[index], reward);
            if (taken < reward && TutorialActive)
            {
                // The tutorial teaches the till later; until then nothing is lost to a full till.
                PlayerProfileStats.CreditCoins(save, reward - taken);
                return reward;
            }
            if (taken < reward && Time.unscaledTime >= tillFullNoticeAt[index])
            {
                tillFullNoticeAt[index] = Time.unscaledTime + 4f;
                if (rewardPopups != null && !AnyPanelOpen()) rewardPopups.Show(at + new Vector3(0f, 2.6f, 0f), VT("tillFull"));
                if (!save.tillHintShown) { save.tillHintShown = true; Notice(VT("tillFirstFull")); }
            }
            return taken;
        }

        private void RefreshTillCapacity(int index)
        {
            EnsureOfflineTuning();
            ShopSave state = shops[index].state;
            double perSecond = RegisterRules.IncomePerSecond(index, state, offlineTuning[index]);
            tillCapacity[index] = RegisterRules.Capacity(index, perSecond, save.cityIndex, largestPayment[index]);
        }

        // Offline: shops with a manager pay out; the others only fill their till.
        private long SplitOfflineIncome(DateTime nowUtc)
        {
            offlineInTills = 0;
            if (save.lastSavedUtcTicks <= 0 || save.lastSavedUtcTicks > nowUtc.Ticks) return 0;
            EnsureOfflineTuning();
            EnsureTillArrays();
            double seconds = (nowUtc.Ticks - save.lastSavedUtcTicks) / (double)TimeSpan.TicksPerSecond;
            ShopSave[] states = { save.appliances, save.phones, save.computers, save.bicycles };
            long credited = 0;
            for (int i = 0; i < states.Length; i++)
            {
                long income = RegisterRules.OfflineIncome(i, states[i], offlineTuning[i], seconds, save.cityIndex);
                if (income <= 0) continue;
                if (save.managers[i]) { credited += income; continue; }
                double perSecond = RegisterRules.IncomePerSecond(i, states[i], offlineTuning[i]);
                long capacity = RegisterRules.Capacity(i, perSecond, save.cityIndex, 0);
                offlineInTills += RegisterRules.Deposit(ref save.tills[i], capacity, income);
            }
            return credited;
        }

        private void BuildTills()
        {
            EnsureTillArrays();
            for (int i = 0; i < shops.Length && i < tillBubbles.Length; i++)
            {
                int index = i;
                Button bubble = MakeButton("till" + i, "", Vector2.zero, new Vector2(72f, 72f), () => CollectTill(index), false, new Color(0.10f, 0.18f, 0.25f, 0.88f));
                RectTransform rect = bubble.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                Image face = bubble.GetComponent<Image>();
                face.sprite = DiscSprite();
                face.type = Image.Type.Simple;
                labels["till" + i].text = "";
                Image track = UiPart("Till track", bubble.transform, Vector2.zero, new Vector2(68f, 68f), RingSprite(), new Color(1f, 1f, 1f, 0.22f)).GetComponent<Image>();
                track.raycastTarget = false;
                Image ring = UiPart("Till ring", bubble.transform, Vector2.zero, new Vector2(68f, 68f), RingSprite(), new Color(1f, 0.80f, 0.25f)).GetComponent<Image>();
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = true;
                tillRings[i] = ring;
                tillIcons[i] = UiPart("Till icon", bubble.transform, new Vector2(0f, 2f), new Vector2(40f, 40f), TillSprite(), new Color(1f, 0.86f, 0.40f)).GetComponent<Image>();
                RectTransform pill = UiPart("Till amount pill", bubble.transform, new Vector2(0f, -43f), new Vector2(92f, 28f), RoundedUiSprite(), new Color(0.99f, 0.97f, 0.90f));
                pill.GetComponent<Image>().type = Image.Type.Sliced;
                tillAmounts[i] = UiText("Till amount", pill, Vector2.zero, new Vector2(88f, 26f), 19, Navy);
                tillAmounts[i].font = buttonFont;
                tillAmounts[i].verticalOverflow = VerticalWrapMode.Overflow;
                Shadow textShadow = tillAmounts[i].GetComponent<Shadow>();
                if (textShadow != null) textShadow.enabled = false;
                bubble.gameObject.SetActive(false);
                tillBubbles[i] = bubble;
            }
            for (int i = 0; i < shops.Length; i++) RefreshTillCapacity(i);
            tickTills = TickTills;
            if (offlineInTills > 0 && !smokeMode && !renderMode)
                Notice(VT("tillsWaiting") + " +" + offlineInTills.ToString("N0") + " " + T("coins"));
        }

        private void CollectTill(int index)
        {
            EnsureTillArrays();
            long amount = save.tills[index];
            if (amount <= 0) return;
            save.tills[index] = 0;
            PlayerProfileStats.CreditCoins(save, amount);
            Vector3 from = TillWorldPoint(index);
            FlyCoins(from);
            if (rewardPopups != null) rewardPopups.Show(from + new Vector3(0f, 0.6f, 0f), "+" + amount.ToString("N0"));
            PlaySound(rewardSound);
            Haptics.Tap();
            CheckMissions();
            MarkSaveDirty();
            RequestRefresh();
        }

        private void HireManager()
        {
            if (selectedResaleStore >= 0 || selectedShop < 0 || selectedShop >= shops.Length) return;
            int index = selectedShop;
            EnsureTillArrays();
            if (save.managers[index] || !shops[index].state.unlocked) return;
            if (!Spend(RegisterRules.ManagerPrice(index, save.cityIndex))) return;
            save.managers[index] = true;
            CollectTill(index);
            Celebrate();
            PlaySound(purchaseSound);
            Notice(VT("managerHired"));
            Debug.Log("[Kasa] Dükkân " + index + " yönetici aldı");
            Save();
            RefreshAll();
        }

        // Above the right end of the shop sign.
        private Vector3 TillWorldPoint(int index)
        {
            Transform root = roofSignRoot[index];
            return root != null ? root.TransformPoint(new Vector3(3.9f, 0.35f, -0.2f)) : shops[index].center + new Vector3(3.4f, 5.6f, 3.2f);
        }

        private void TickTills(float dt)
        {
            if (tillBubbles[0] == null) return;
            EnsureTillArrays();
            if (Time.unscaledTime >= nextTillCapacity)
            {
                nextTillCapacity = Time.unscaledTime + 1f;
                for (int i = 0; i < shops.Length; i++) RefreshTillCapacity(i);
            }
            bool panelOpen = AnyPanelOpen();
            for (int i = 0; i < shops.Length && i < tillBubbles.Length; i++)
            {
                Button bubble = tillBubbles[i];
                ShopRuntime shop = shops[i];
                bool show = !panelOpen && shop.state.unlocked && !save.managers[i] && !ShopUnderConstruction(i);
                Vector3 screen = show ? gameCamera.WorldToScreenPoint(TillWorldPoint(i)) : Vector3.zero;
                show &= screen.z > 0f && screen.x > 0f && screen.x < Screen.width && screen.y > Screen.height * 0.16f && screen.y < Screen.height * 0.92f;
                if (bubble.gameObject.activeSelf != show) bubble.gameObject.SetActive(show);
                if (!show) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screen, null, out Vector2 local);
                RectTransform rect = bubble.GetComponent<RectTransform>();
                if ((rect.anchoredPosition - local).sqrMagnitude > 0.25f) rect.anchoredPosition = local;
                long till = save.tills[i], capacity = Math.Max(1, tillCapacity[i]);
                float fill = RegisterRules.Fill(till, capacity);
                bool full = RegisterRules.Full(till, capacity);
                tillRings[i].fillAmount = fill;
                tillRings[i].color = full ? new Color(1f, 0.55f, 0.20f) : new Color(1f, 0.80f, 0.25f);
                tillIcons[i].color = till > 0 ? new Color(1f, 0.86f, 0.40f) : new Color(1f, 1f, 1f, 0.45f);
                string amount = till >= 10000 ? (till / 1000).ToString("N0") + "K" : till.ToString("N0");
                if (tillAmounts[i].text != amount) tillAmounts[i].text = amount;
                // A full till hops so it is noticed from the town view.
                float hop = full ? 1f + 0.10f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
                bubble.transform.localScale = Vector3.one * hop;
            }
        }

        // A small cash register: a box with a display on top and a drawer.
        private static Sprite TillSprite()
        {
            if (tillSprite != null) return tillSprite;
            tillSprite = SmoothSprite(96, (x, y) =>
            {
                bool body = x >= 14f && x <= 82f && y >= 14f && y <= 52f;
                bool drawerSlot = x >= 26f && x <= 70f && y >= 26f && y <= 31f;
                bool keys = y >= 38f && y <= 46f && x >= 22f && x <= 74f && ((int)((x - 22f) / 9f) % 2 == 0);
                bool display = x >= 34f && x <= 76f && y >= 58f && y <= 80f;
                bool stand = x >= 50f && x <= 60f && y >= 50f && y <= 60f;
                return (body && !drawerSlot && !keys) || display || stand;
            });
            return tillSprite;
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
            bool panelOpen = AnyPanelOpen();
            if (hourglass.gameObject.activeSelf == panelOpen) hourglass.gameObject.SetActive(!panelOpen);
            if (panelOpen && skipTray.activeSelf) skipTray.SetActive(false);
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
