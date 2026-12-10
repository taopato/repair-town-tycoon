using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private const float ShiftDuration = 225f;
        private const int ShiftRepairGoal = 20;
        private GameObject shiftPanel;
        private bool shiftTestMode;
        private int lastShiftHudSecond = -1;
        private StationController stalledStation;
        private float stallExpires;
        private float stallAlertAt;
        private readonly UnityEngine.UI.Image[] shiftStars = new UnityEngine.UI.Image[3];

        private bool ShiftRunning => save.shiftSeconds > 0f;
        private bool ShiftReportOpen => shiftPanel != null && shiftPanel.activeSelf;
        private float ShiftRepairProgress => Mathf.Clamp01((float)save.shiftRepairs / ShiftRepairGoal);
        private bool ShiftRushActive => Time.time < rushUntil;

        private Button reputationHud;
        private UnityEngine.UI.Image reputationFill;
        private GameObject reputationDecoration;
        private readonly Button[] shiftChoiceButtons = new Button[3];

        private int ShopUnlockPrice(ShopRuntime shop)
        {
            return NextStepRules.WorkshopOpeningCost(shop.index, shop.unlockCost, save.shiftReputation);
        }

        private long NextReputationMilestone()
        {
            long reputation = save.shiftReputation;
            if (reputation < 5) return 5;
            if (reputation < 12) return 12;
            if (reputation < 25) return 25;
            long nextCity = 50L * (save.cityIndex + 1L);
            return reputation < nextCity ? nextCity : 0;
        }

        private string ReputationReward(long milestone)
        {
            bool tr = save.language == "tr";
            switch (milestone)
            {
                case 5: return tr ? "Sokak süsü" : "Street decoration";
                case 12: return tr ? "Telefon dükkânı %20 indirim" : "20% off phone shop";
                case 25: return tr ? "Şirket müşterisi" : "Business customer";
                default: return tr ? "Yeni bölge" : "New district";
            }
        }

        private string ReputationCityText()
        {
            long required = 50L * (save.cityIndex + 1L);
            bool tr = save.language == "tr";
            return (tr ? "Bölge itibarı " : "District reputation ") + Mathf.Min((float)required, save.shiftReputation).ToString("0")
                + "/" + required + (tr ? " · alternatif açılış yolu" : " · alternate unlock route");
        }

        private void GrantShiftReputation(int stars)
        {
            long milestone = NextReputationMilestone();
            save.shiftReputation += stars;
            save.shiftLastMilestone = milestone > 0 && save.shiftReputation >= milestone ? milestone : 0;
        }

        private void RefreshReputationHud()
        {
            if (reputationHud == null) return;
            bool tr = save.language == "tr";
            long milestone = NextReputationMilestone();
            labels["reputationHud"].text = milestone == 0 ? (tr ? "Yeni bölge hazır" : "New district ready")
                : (tr ? "İtibar " : "Rep ") + save.shiftReputation + "/" + milestone + " · " + ReputationReward(milestone);
            reputationFill.fillAmount = milestone == 0 ? 1f : Mathf.Clamp01((float)save.shiftReputation / milestone);
            RectTransform rect = (RectTransform)reputationHud.transform;
            float top = ShiftRunning ? -117f : -71f;
            if (!Mathf.Approximately(rect.anchoredPosition.y, top))
                rect.anchoredPosition = new Vector2(16f, top);

            if (reputationDecoration == null && save.shiftReputation >= 5)
            {
                Vector3 spot = shops[0].center + new Vector3(4f, 0.55f, -2.42f);
                reputationDecoration = PlaceSizedModel("KenneyFurniture/pottedPlant", "District reputation garden", spot,
                    new Vector3(1.18f, 1.15f, 1.12f), 16f, shops[0].building.transform);
            }
        }

        private void BuildShiftChoices(Transform card)
        {
            MakeButton("reputationHud", "", Vector2.zero, new Vector2(470f, 44f), () =>
            {
                if (CityRules.CanMove(save)) { moveCityPanel.SetActive(true); RefreshAll(); }
                else ToggleCityPanel();
            }, false, Navy);
            reputationHud = buttons["reputationHud"];
            SetUiRect((RectTransform)reputationHud.transform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(16f, -71f), new Vector2(470f, 44f));
            reputationHud.transform.SetAsFirstSibling();
            Text reputation = labels["reputationHud"];
            reputation.fontSize = 21;
            reputation.resizeTextForBestFit = true;
            reputation.resizeTextMinSize = 15;
            reputation.resizeTextMaxSize = 21;
            reputationFill = UiPart("Reputation progress", reputationHud.transform, new Vector2(0f, -18f),
                new Vector2(420f, 4f), RoundedUiSprite(), Gold).GetComponent<UnityEngine.UI.Image>();
            reputationFill.type = UnityEngine.UI.Image.Type.Filled;
            reputationFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;

            ModalLabel("shiftChoiceTitle", new Vector2(0f, 85f), new Vector2(620f, 55f), 24, Navy, card);
            for (int i = 0; i < shiftChoiceButtons.Length; i++)
            {
                int choice = i + 1;
                shiftChoiceButtons[i] = MakeButton("shiftChoice" + choice, "", new Vector2(0f, 25f - i * 78f),
                    new Vector2(558f, 66f), () => ChooseShiftBonus(choice), false, Navy, false, card);
            }
        }

        private void ChooseShiftBonus(int choice)
        {
            if (!ShiftReportOpen || !save.shiftChoicePending) return;
            save.shiftChoice = choice;
            save.shiftChoicePending = false;
            PlaySound(purchaseSound);
            Save();
            RefreshShiftChoices();
        }

        private void RefreshShiftChoices()
        {
            bool tr = save.language == "tr";
            string title = tr ? "Sonraki vardiya için bir avantaj seç" : "Pick an edge for your next shift";
            if (save.shiftLastMilestone > 0)
                title = (tr ? "Açıldı: " : "Unlocked: ") + ReputationReward(save.shiftLastMilestone);
            labels["shiftChoiceTitle"].text = title;
            labels["shiftChoice1"].text = tr ? "Bahşiş · %20 daha çok gelir" : "Tips · 20% more income";
            labels["shiftChoice2"].text = tr ? "Hız · %20 daha hızlı tamir" : "Speed · 20% faster repairs";
            labels["shiftChoice3"].text = tr ? "Talep · %15 daha kısa geliş aralığı" : "Demand · 15% shorter arrival interval";
            for (int i = 0; i < shiftChoiceButtons.Length; i++)
            {
                Button card = shiftChoiceButtons[i];
                bool chosen = !save.shiftChoicePending && save.shiftChoice == i + 1;
                card.interactable = save.shiftChoicePending;
                card.GetComponent<UnityEngine.UI.Image>().color = chosen ? Teal : Navy;
            }
            buttons["shiftNext"].interactable = !save.shiftChoicePending;
        }

        private void BuildShiftUi()
        {
            shiftPanel = ModalCard("Shift report", new Vector2(730f, 880f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 365f), new Vector2(690f, 96f));
            ModalLabel("shiftReportTitle", new Vector2(0f, 365f), new Vector2(630f, 70f), 38, Color.white, card);
            for (int i = 0; i < shiftStars.Length; i++)
                shiftStars[i] = UiPart("Shift star", card, new Vector2(-106f + i * 106f, 252f),
                    new Vector2(90f, 90f), StarSprite(), Gold).GetComponent<UnityEngine.UI.Image>();
            ModalLabel("shiftReportStats", new Vector2(0f, 159f), new Vector2(620f, 106f), 28, Navy, card);
            MakeButton("shiftNext", "", new Vector2(0f, -269f), new Vector2(560f, 76f), StartShift, false, Teal, false, card);
            MakeButton("shiftClose", "", new Vector2(0f, -361f), new Vector2(440f, 66f), () => shiftPanel.SetActive(false), false, Navy, false, card);
            BuildShiftChoices(card);
            BuildReturnOffers(card);
            Transform goals = goalsPanel.transform.GetChild(0);
            RectTransform close = (RectTransform)buttons["goalsClose"].transform;
            close.anchoredPosition = new Vector2(151f, -361f);
            close.sizeDelta = new Vector2(283f, 65f);
            MakeButton("shiftGoals", "", new Vector2(-151f, -361f), new Vector2(283f, 65f), () =>
            {
                goalsPanel.SetActive(false);
                if (!ShiftRunning && save.shiftResultStars > 0) ShowShiftReport();
                else if (!ShiftRunning) StartShift();
            }, false, Teal, false, goals);
        }

        private void RefreshShiftGoal()
        {
            if (!labels.ContainsKey("shiftGoals")) return;
            bool tr = save.language == "tr";
            labels["shiftGoals"].text = ShiftRunning ? (tr ? "Vardiya sürüyor" : "Shift in progress")
                : save.shiftResultStars > 0 ? (tr ? "Vardiya sonucu" : "Shift result")
                : (tr ? "Vardiyaya başla" : "Start shift");
        }

        private void StartShift()
        {
            if (!FeatureEnabled(Feature.Shifts)) return;
            if (shiftPanel == null || ShiftRunning || save.shiftChoicePending) return;
            shiftPanel.SetActive(false);
            save.shiftNumber = Mathf.Clamp(save.shiftNumber, 0, 999999) + 1;
            save.shiftSeconds = ShiftDuration;
            if (save.shiftNumber == 1)
            {
                SelectShop(0);
                cameraController.ZoomToShop(shops[0].center);
            }
            save.shiftRepairs = save.shiftLosses = save.shiftVipRepairs = 0;
            save.shiftBenchEventStarted = false;
            save.shiftResultStars = 0;
            lastShiftHudSecond = -1;
            Notice(save.language == "tr" ? "Vardiya başladı: tezgâhlara dokunarak 20 tamiri hızlandır, en fazla 2 kayıp ve 1 VIP." : "Shift started: tap benches to speed up 20 repairs, lose at most 2 customers and serve 1 VIP.");
            Save();
            RefreshAll();
        }

        private void CountShiftLoss()
        {
            if (ShiftRunning && !miniRunning && !conveyorRunning) save.shiftLosses++;
        }

        // Only repairs the player sped up by hand count: a shift is a short active challenge, not idle income.
        private void CountShiftRepair(bool vip, bool byHand = true)
        {
            if (!ShiftRunning || miniRunning || conveyorRunning || !byHand) return;
            save.shiftRepairs++;
            if (vip) save.shiftVipRepairs++;
        }

        private string ShiftHudText()
        {
            int seconds = Mathf.CeilToInt(save.shiftSeconds);
            string clock = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            string status = ShiftRushActive ? (save.language == "tr" ? "Yoğun saat " : "Rush hour ") : (save.language == "tr" ? "Vardiya " : "Shift ");
            return status + save.shiftNumber + "   " + clock
                + "   " + Mathf.Min(ShiftRepairGoal, save.shiftRepairs) + "/" + ShiftRepairGoal;
        }

        private void TickShift(float dt)
        {
            if (!ShiftRunning || TutorialActive || miniRunning || conveyorRunning || (smokeMode || renderMode) && !shiftTestMode) return;
            save.shiftSeconds = Mathf.Max(0f, save.shiftSeconds - dt);
            if (save.shiftSeconds == 0f)
            {
                stalledStation = null;
                int stars = 1;
                if (save.shiftRepairs >= ShiftRepairGoal) stars++;
                if (save.shiftRepairs >= ShiftRepairGoal && save.shiftLosses <= 2 && save.shiftVipRepairs > 0) stars++;
                save.shiftResultStars = stars;
                save.shiftStarsEarned += stars;
                GrantShiftReputation(stars);
                save.shiftChoicePending = true;
                save.shiftResultGold = System.Math.Max(CityRules.ScaleReward(30L * stars, save.cityIndex), TimeSkipCoins(stars * 90d));
                PlayerProfileStats.CreditCoins(save, save.shiftResultGold);
                Save();
                RefreshAll();
                if (!AnyPanelOpen()) ShowShiftReport();
                return;
            }
            int current = Mathf.CeilToInt(save.shiftSeconds);
            if (current == lastShiftHudSecond) return;
            lastShiftHudSecond = current;
            if (objectiveText != null) objectiveText.text = ShiftHudText();
            if (objectiveProgressFill != null) objectiveProgressFill.sizeDelta = new Vector2(471f * ShiftRepairProgress, 4f);
            if (current % 5 == 0) MarkSaveDirty();
        }

        private void BeginBenchStall()
        {
            ShopRuntime shop = shops[0];
            if (!cameraController.ZoomedIn || selectedShop != 0 || AnyPanelOpen()) return;
            stalledStation = shop.stations.Find(station => station.customer != null
                && station.customer.phase == CustomerPhase.Repairing);
            if (stalledStation == null) return;
            save.shiftBenchEventStarted = true;
            stallExpires = Time.time + 8f;
            stallAlertAt = 0f;
            Notice(save.language == "tr" ? "Tezgâh takıldı. Dokunup yeniden çalıştır!" : "A bench stalled. Tap it to restart!");
            PlaySound(arrivalSound);
        }

        private void TickBenchStall()
        {
            if (stalledStation == null) return;
            if (Time.time >= stallExpires || stalledStation.customer == null)
            {
                stalledStation = null;
                return;
            }
            if (Time.time < stallAlertAt || AnyPanelOpen() || selectedShop != 0 || !cameraController.ZoomedIn) return;
            stallAlertAt = Time.time + 0.8f;
            rewardPopups?.Show(stalledStation.position + Vector3.up * 2f, save.language == "tr" ? "YENİDEN BAŞLAT" : "RESTART");
        }

        private bool TryRestartBench(Vector3 point)
        {
            if (stalledStation == null || Flat(point, stalledStation.position) > 1.5f) return false;
            StationController station = stalledStation;
            stalledStation = null;
            station.activeBoosted = true;
            long tip = CityRules.ScaleReward(12L, save.cityIndex);
            PlayerProfileStats.CreditCoins(save, tip);
            rewardPopups?.Show(station.position + Vector3.up * 2f, "+" + tip);
            FlyCoins(station.position + Vector3.up);
            PlaySound(timingSound);
            Haptics.Success();
            Save();
            RequestRefresh();
            return true;
        }

        private void ShowShiftReport()
        {
            bool tr = save.language == "tr";
            labels["shiftReportTitle"].text = tr ? "Vardiya tamamlandı" : "Shift complete";
            for (int i = 0; i < shiftStars.Length; i++)
                shiftStars[i].color = i < save.shiftResultStars ? Gold : new Color(0.68f, 0.70f, 0.71f);
            labels["shiftReportStats"].text = (tr ? "Hızlandırılan " : "Tapped ") + save.shiftRepairs + "/" + ShiftRepairGoal
                + (tr ? "    Kayıp " : "    Lost ") + save.shiftLosses + "    VIP " + save.shiftVipRepairs
                + "\n+" + save.shiftResultGold.ToString("N0") + " " + T("coins")
                + (tr ? "    İtibar " : "    Reputation ") + save.shiftReputation;
            labels["shiftNext"].text = tr ? "Sonraki vardiya" : "Next shift";
            labels["shiftClose"].text = tr ? "Kasabaya dön" : "Back to town";
            RefreshShiftChoices();
            RefreshReturnOffers();
            rewardPopups?.Clear();
            if (noticeToast != null) noticeToast.SetActive(false);
            noticeUntil = 0f;
            shiftPanel.SetActive(true);
            shiftPanel.transform.SetAsLastSibling();
            PlaySound(milestoneSound);
            Celebrate();
        }

        private IEnumerator RunShiftTest()
        {
            yield return null;
            long gold = save.coins;
            StartShift();
            bool first = ShiftRunning && save.shiftNumber == 1 && objectiveCard.activeSelf && objectiveText.text == ShiftHudText();
            cameraController.ZoomToShop(shops[0].center);
            StationController bench = shops[0].stations[0];
            CustomerAgent previousCustomer = bench.customer;
            bench.customer = new CustomerAgent { phase = CustomerPhase.Repairing };
            BeginBenchStall();
            bool restarted = stalledStation == bench && TryRestartBench(bench.position)
                && bench.activeBoosted && !TryRestartBench(bench.position);
            bench.customer = previousCustomer;
            bench.activeBoosted = false;
            gold = save.coins;
            for (int i = 0; i < ShiftRepairGoal; i++) CountShiftRepair(i == 0);
            CountShiftLoss();
            TickShift(ShiftDuration);
            long paid = save.coins - gold;
            Notice("This notification must stay hidden behind the result");
            bool finished = !ShiftRunning && save.shiftResultStars == 3 && paid == save.shiftResultGold && shiftPanel.activeSelf
                && !noticeToast.activeSelf && !objectiveCard.activeSelf && !objectiveText.gameObject.activeSelf;
            TickShift(ShiftDuration);
            bool once = save.coins == gold + paid;
            yield return new WaitForEndOfFrame();
            string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../Screenshots"));
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            CaptureFrame(System.IO.Path.Combine(folder, "v36-shift.png"));
            canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
            buttons["shiftChoice2"].onClick.Invoke();
            bool picked = save.shiftChoice == 2 && !save.shiftChoicePending && buttons["shiftNext"].interactable;
            buttons["shiftChoice1"].onClick.Invoke();
            picked &= save.shiftChoice == 2;
            buttons["shiftNext"].onClick.Invoke();
            bool next = ShiftRunning && save.shiftNumber == 2 && save.shiftRepairs == 0 && save.shiftReputation == 3;
            bool pass = first && finished && once && next && restarted && picked;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity shift test: start=" + first + " finish=" + finished + " once=" + once + " next=" + next + " restarted=" + restarted + " choice=" + picked);
            Application.Quit(pass ? 0 : 1);
        }
    }
}
