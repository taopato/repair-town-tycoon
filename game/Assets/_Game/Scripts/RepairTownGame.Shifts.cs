using System.Collections;
using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private const float ShiftDuration = 225f;
        private const int ShiftRepairGoal = 12;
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
        private bool ShiftRushActive => ShiftRunning && save.shiftSeconds <= 120f && save.shiftSeconds > 95f;

        private void BuildShiftUi()
        {
            shiftPanel = ModalCard("Shift report", new Vector2(730f, 620f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 244f), new Vector2(690f, 96f));
            ModalLabel("shiftReportTitle", new Vector2(0f, 244f), new Vector2(630f, 70f), 38, Color.white, card);
            for (int i = 0; i < shiftStars.Length; i++)
                shiftStars[i] = UiPart("Shift star", card, new Vector2(-106f + i * 106f, 126f),
                    new Vector2(90f, 90f), StarSprite(), Gold).GetComponent<UnityEngine.UI.Image>();
            ModalLabel("shiftReportStats", new Vector2(0f, 8f), new Vector2(620f, 145f), 28, Navy, card);
            MakeButton("shiftNext", "", new Vector2(0f, -134f), new Vector2(560f, 76f), StartShift, false, Teal, false, card);
            MakeButton("shiftClose", "", new Vector2(0f, -227f), new Vector2(440f, 66f), () => shiftPanel.SetActive(false), false, Navy, false, card);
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
            if (shiftPanel == null || ShiftRunning) return;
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
            nextVipAt = Mathf.Min(nextVipAt, Time.time + 60f);
            lastShiftHudSecond = -1;
            Notice(save.language == "tr" ? "Vardiya başladı. 12 tamir, en fazla 2 kayıp ve 1 VIP." : "Shift started. Aim for 12 repairs, up to 2 lost customers and 1 VIP.");
            Save();
            RefreshAll();
        }

        private void CountShiftLoss()
        {
            if (ShiftRunning) save.shiftLosses++;
        }

        private void CountShiftRepair(bool vip)
        {
            if (!ShiftRunning) return;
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
            if (!ShiftRunning || TutorialActive || (smokeMode || renderMode) && !shiftTestMode) return;
            bool wasRush = ShiftRushActive;
            save.shiftSeconds = Mathf.Max(0f, save.shiftSeconds - dt);
            if (!save.shiftBenchEventStarted && save.shiftSeconds <= 165f && save.shiftSeconds > 145f)
                BeginBenchStall();
            TickBenchStall();
            if (!wasRush && ShiftRushActive && !shiftTestMode)
            {
                Notice(save.language == "tr" ? "Yoğun saat! Ev aletlerine daha çok müşteri ve %30 bahşiş geliyor."
                    : "Rush hour! More appliance customers and 30% tips.");
                PlaySound(arrivalSound);
                Haptics.Tap();
            }
            if (save.shiftSeconds == 0f)
            {
                stalledStation = null;
                int stars = 1;
                if (save.shiftRepairs >= ShiftRepairGoal) stars++;
                if (save.shiftRepairs >= ShiftRepairGoal && save.shiftLosses <= 2 && save.shiftVipRepairs > 0) stars++;
                save.shiftResultStars = stars;
                save.shiftReputation += stars;
                save.shiftResultGold = CityRules.ScaleReward(30L * stars, save.cityIndex);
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
            labels["shiftReportStats"].text = (tr ? "Tamir " : "Repairs ") + save.shiftRepairs + "/" + ShiftRepairGoal
                + (tr ? "    Kayıp " : "    Lost ") + save.shiftLosses + "    VIP " + save.shiftVipRepairs
                + "\n+" + save.shiftResultGold.ToString("N0") + " " + T("coins")
                + (tr ? "    İtibar " : "    Reputation ") + save.shiftReputation;
            labels["shiftNext"].text = tr ? "Sonraki vardiya" : "Next shift";
            labels["shiftClose"].text = tr ? "Kasabaya dön" : "Back to town";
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
            buttons["shiftNext"].onClick.Invoke();
            bool next = ShiftRunning && save.shiftNumber == 2 && save.shiftRepairs == 0 && save.shiftReputation == 3;
            bool pass = first && finished && once && next && restarted;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity shift test: start=" + first + " finish=" + finished + " once=" + once + " next=" + next + " restarted=" + restarted);
            Application.Quit(pass ? 0 : 1);
        }
    }
}
