using System.Collections;
using System.IO;
using UnityEngine;

namespace RepairTown
{
    // Editor-only self test: when Logs/autotour.txt exists, Play mode walks through the v24 customisation
    // screens on its own and saves screenshots to Logs/autotour/, so a change can be checked without clicking.
    public sealed partial class RepairTownGame
    {
#if UNITY_EDITOR
        private static string TourDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/autotour"));
        private static string TourFlag => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/autotour.txt"));

        private void MaybeStartAutoTour()
        {
            if (!File.Exists(TourFlag)) return;
            string stage = File.ReadAllText(TourFlag).Trim();
            StartCoroutine(stage == "stage2" ? AutoTourAfterLayout() : stage == "usta" ? AutoTourUsta() : stage == "input" ? AutoTourInput() : stage == "signs" ? AutoTourSigns() : stage == "guide" ? AutoTourGuide() : stage == "pads" ? AutoTourPads() : stage == "urgent" ? AutoTourUrgent() : stage == "combo" ? AutoTourCombo() : stage == "crowd" ? AutoTourCrowd() : stage == "active" ? AutoTourActiveRepair() : AutoTour());
        }

        private void TourClosePanels()
        {
            if (string.IsNullOrEmpty(save.companyName)) save.companyName = "Çetintürk";
            foreach (GameObject panel in new[] { companyPanel, loginPanel, offlinePanel, upgradesPanel, cityPanel, designPanel, layoutPanel,
                settingsPanel, goalsPanel, workerPanel, rewardsPanel, investmentPanel, profilePanel, cityCelebrationPanel, ratePanel, splashOverlay,
                storePanel, miniGamePanel, campaignPanel, moveCityPanel, shopPanel, chestPanel, friendsPanel,
                luckyPanel, matchPanel, arcadePanel, screwPanel, wirePanel, resalePanel })
                if (panel != null) panel.SetActive(false);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            Directory.CreateDirectory(TourDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(TourDir, name + ".png"));
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[AutoTour] " + name);
        }

        private IEnumerator AutoTour()
        {
            if (Directory.Exists(TourDir)) foreach (string old in Directory.GetFiles(TourDir)) File.Delete(old);
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            save.coins = System.Math.Max(save.coins, 500000);
            save.diamonds = System.Math.Max(save.diamonds, 500);
            RefreshAll();
            yield return Shot("01-city");
            for (int shop = 0; shop < 2; shop++)
            {
                OpenDesign(shop);
                yield return new WaitForSecondsRealtime(1.2f);
                for (int tab = 0; tab < CustomizeRules.CategoryCount; tab++)
                {
                    designTab = tab;
                    designPreview = CustomizeRules.OptionCounts[tab] - 1 - (shop == 1 && tab > 1 ? 1 : 0);
                    RefreshDesign();
                    DesignAction();
                    if (tab == 0 || tab == 1 || tab == 3 || tab == 5) yield return Shot("0" + (2 + shop) + "-shop" + shop + "-tab" + tab);
                }
                CloseDesign();
            }
            cameraController.ZoomOut();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("04-city-decorated");
            upgradesPanel.SetActive(true);
            selectedShop = 0;
            RefreshAll();
            yield return Shot("05-manage-row");
            upgradesPanel.SetActive(false);
            OpenLayout();
            yield return Shot("06-layout");
            TapPlot(0);
            yield return Shot("07-layout-picked");
            TapPlot(4);
            yield return Shot("08-layout-swapped");
            File.WriteAllText(TourFlag, "stage2");
            ApplyLayout();
        }

        private IEnumerator AutoTourAfterLayout()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            yield return Shot("09-after-layout");
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("10-appliances-new-plot");
            // Put the town back as it was for the next run.
            save.plotOf = (int[])CustomizeRules.DefaultLayout.Clone();
            save.shopStyles = null;
            CustomizeRules.Normalize(save);
            Save();
            File.Delete(TourFlag);
            Debug.Log("[AutoTour] done");
        }
        private IEnumerator AutoTourSigns()
        {
            if (Directory.Exists(TourDir)) foreach (string old in Directory.GetFiles(TourDir)) File.Delete(old);
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            cameraController.ZoomOut();
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("s01-town");
            SelectShop(1);
            cameraController.ZoomToShop(shops[1].center + new Vector3(0f, 0f, 3f));
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("s02-phone-sign");
            SelectShop(0);
            cameraController.ZoomToShop(shops[0].center + new Vector3(0f, 0f, 3f));
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("s03-appliance-sign");
            File.Delete(TourFlag);
            Debug.Log("[AutoTour] done");
        }

        // Drives the player's technician like a finger on the joystick would.
        private Vector2 StickToward(Vector3 target)
        {
            Vector3 d = target - ustaPosition; d.y = 0f;
            if (d.magnitude < 0.2f) return Vector2.zero;
            d.Normalize();
            float yaw = CameraController.Yaw * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            return new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, forward)) * 90f * scale;
        }

        private IEnumerator WalkUstaTo(Vector3 target, float seconds, System.Func<bool> done)
        {
            for (float t = 0f; t < seconds && !done(); t += Time.deltaTime)
            {
                stickVector = StickToward(target);
                yield return null;
            }
            stickVector = Vector2.zero;
        }

        private IEnumerator AutoTourUsta()
        {
            if (Directory.Exists(TourDir)) foreach (string old in Directory.GetFiles(TourDir)) File.Delete(old);
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            save.coins = System.Math.Max(save.coins, 500000);
            SelectShop(0);
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(2f);
            bool entered = ustaShop == 0 && usta.activeSelf;
            for (int b = 0; b < UstaRules.MaxBenches; b++) save.benchParts[UstaRules.Slot(0, b)] = 0;
            pipClock = 0f;
            yield return Shot("u01-entered-empty-benches");
            ShopRuntime shop = shops[0];
            int capacity = UstaRules.CarryCapacity(OpenWorkshops());
            yield return WalkUstaTo(RackPoint(shop) + new Vector3(-0.6f, 0f, -0.9f), 8f, () => ustaBoxes.Count >= capacity);
            yield return new WaitForSecondsRealtime(1.2f);
            bool picked = ustaBoxes.Count == capacity;
            yield return Shot("u02-carrying-parts");
            yield return WalkUstaTo(BenchFront(shop, 0), 8f, () => save.benchParts[UstaRules.Slot(0, 0)] >= UstaRules.MaxParts || ustaBoxes.Count == 0);
            yield return new WaitForSecondsRealtime(1.0f);
            int delivered = save.benchParts[UstaRules.Slot(0, 0)];
            yield return Shot("u03-bench-refilled");
            float factor = BenchFactor(shop, 0);
            save.tills[0] = System.Math.Max(save.tills[0], 500);
            long coinsBefore = save.coins;
            yield return WalkUstaTo(CashPoint(shop), 8f, () => save.tills[0] == 0);
            yield return new WaitForSecondsRealtime(0.8f);
            bool cashed = save.tills[0] == 0 && save.coins > coinsBefore;
            yield return Shot("u04-cash-collected");
            selectedShop = 0;
            save.apprentices[0] = false;
            HireApprentice();
            for (int b = 0; b < UstaRules.MaxBenches; b++) save.benchParts[UstaRules.Slot(0, b)] = 0;
            float waited = 0f;
            while (waited < 25f && save.benchParts[UstaRules.Slot(0, 1)] == 0) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            bool apprentice = save.benchParts[UstaRules.Slot(0, 1)] > 0 || save.benchParts[UstaRules.Slot(0, 0)] > 0;
            yield return Shot("u05-apprentice");
            cameraController.ZoomOut();
            yield return new WaitForSecondsRealtime(1.5f);
            bool hidden = !usta.activeSelf;
            yield return Shot("u06-town");
            bool pass = entered && picked && delivered > 0 && cashed && apprentice && hidden;
            Debug.Log((pass ? "PASS" : "FAIL") + " Usta tour: entered=" + entered + " picked=" + picked + "/" + capacity + " delivered=" + delivered + " helpFactor=" + factor + " cashed=" + cashed + " apprentice=" + apprentice + " hiddenWhenOut=" + hidden);
            save.apprentices[0] = false;
            UstaRules.Normalize(save);
            for (int i = 0; i < save.benchParts.Length; i++) save.benchParts[i] = UstaRules.MaxParts;
            Save();
            File.Delete(TourFlag);
            Debug.Log("[AutoTour] done");
        }

        private IEnumerator AutoTourInput()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            cameraController.ZoomOut();
            cameraController.Snap();
            Vector3 shopTap = gameCamera.WorldToScreenPoint(shops[0].center);
            OnWorldTap(new Vector2(shopTap.x, shopTap.y));
            bool firstTapOpensWorld = cameraController.ZoomedIn && !upgradesPanel.activeSelf;
            SelectShop(0);
            yield return new WaitForSecondsRealtime(1f);
            TourClosePanels();
            bool entered = ustaShop == 0 && usta.activeSelf;
            Vector3 avatar = gameCamera.WorldToScreenPoint(usta.transform.position + Vector3.up);
            bool emptyAreaPans = !cameraController.StickBegin(new Vector2(-100f, -100f));
            bool avatarMoves = cameraController.StickBegin(new Vector2(avatar.x, avatar.y));
            cameraController.StickEnd();
            ShopRuntime shop = shops[0];
            for (int i = 0; i < shop.state.stations; i++) save.benchParts[UstaRules.Slot(0, i)] = 0;
            bool rackTapped = TryTapPartsRack(shop, RackPoint(shop));
            bool supplied = save.benchParts[UstaRules.Slot(0, 0)] == UstaRules.MaxParts;
            TryTapPartsRack(shop, RackPoint(shop));
            bool noDoubleTap = save.benchParts[UstaRules.Slot(0, 0)] == UstaRules.MaxParts;
            bool pass = firstTapOpensWorld && entered && emptyAreaPans && avatarMoves && rackTapped && supplied && noDoubleTap;
            Debug.Log((pass ? "PASS" : "FAIL") + " input tour: firstTapWorld=" + firstTapOpensWorld + " entered=" + entered + " emptyAreaPans=" + emptyAreaPans
                + " avatarMoves=" + avatarMoves + " avatarDepth=" + avatar.z + " panels=" + AnyPanelOpen() + "/" + CustomizePanelOpen()
                + " rackTapped=" + rackTapped + " supplied=" + supplied + " noDoubleTap=" + noDoubleTap);
            File.Delete(TourFlag);
        }

        private IEnumerator AutoTourGuide()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            SelectShop(0);
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(2f);
            TourClosePanels();
            ClearCarried(ustaBoxes);
            save.tills[0] = 0;
            for (int i = 0; i < UstaRules.MaxBenches; i++) save.benchParts[UstaRules.Slot(0, i)] = 0;
            TickUstaGuide();
            Debug.Log("[Guide] shop=" + ustaShop + " pointer=" + (guidePointer != null) + " panels=" + AnyPanelOpen() + " target=" + currentGuide.kind
                + " base=" + settingsPanel.activeSelf + "/" + goalsPanel.activeSelf + "/" + upgradesPanel.activeSelf + "/" + workerPanel.activeSelf
                + "/" + rewardsPanel.activeSelf + "/" + cityPanel.activeSelf + "/" + investmentPanel.activeSelf + " money=" + MonetizationPanelOpen()
                + " photo=" + photoMode + " resale=" + ResalePanelOpen() + " profile=" + (profilePanel != null && profilePanel.activeSelf)
                + " celebration=" + (cityCelebrationPanel != null && cityCelebrationPanel.activeSelf) + " rate=" + (ratePanel != null && ratePanel.activeSelf)
                + " splash=" + (splashOverlay != null && splashOverlay.activeSelf));
            bool rack = currentGuide.kind == UstaGuideKind.Rack && guidePointer.activeSelf;
            yield return Shot("g01-rack");
            ustaBoxes.Add(PartBox(usta.transform.position, usta.transform));
            TickUstaGuide();
            bool bench = currentGuide.kind == UstaGuideKind.Bench && currentGuide.bench == 0;
            yield return Shot("g02-bench");
            save.tills[0] = 100;
            TickUstaGuide();
            bool cash = currentGuide.kind == UstaGuideKind.Cash;
            yield return Shot("g03-cash");
            ClearCarried(ustaBoxes);
            save.tills[0] = 0;
            for (int i = 0; i < UstaRules.MaxBenches; i++) save.benchParts[UstaRules.Slot(0, i)] = UstaRules.MaxParts;
            Save();
            bool pass = rack && bench && cash;
            Debug.Log((pass ? "PASS" : "FAIL") + " guide tour: rack=" + rack + " bench=" + bench + " cash=" + cash);
            File.Delete(TourFlag);
            Debug.Log("[AutoTour] done");
        }

        private IEnumerator AutoTourPads()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            ShopRuntime shop = shops[1];
            shop.state.unlocked = true;
            shop.state.stations = 1;
            shop.state.workers = 1;
            shop.state.padPaid[0] = 0;
            save.coins = System.Math.Max(save.coins, shop.stationCosts[0] + 100);
            SelectShop(1);
            cameraController.ZoomToShop(shop.center);
            yield return new WaitForSecondsRealtime(2f);
            TourClosePanels();
            long before = save.coins;
            long price = shop.stationCosts[0];
            Vector3 target = stationPurchasePoints[1, 0];
            float yaw = CameraController.Yaw * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            for (int i = 0; i < 60 && Flat(ustaPosition, target) >= 0.75f; i++)
            {
                Vector3 direction = Flatten(target - ustaPosition).normalized;
                stickVector = new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)) * 100f;
                MoveUsta(0.1f);
            }
            stickVector = Vector2.zero;
            bool walked = Flat(ustaPosition, target) < 0.85f;
            for (int i = 0; i < 5 && shop.state.stations == 1; i++) TickPurchasePads(1f);
            bool paid = walked && shop.state.stations == 2 && before - save.coins == price && shop.state.padPaid[0] == 0;
            long beforeRack = save.coins;
            long rackPrice = PurchasePadRules.RackPrice(shop.stationCosts[0], shop.state.rackLevel);
            target = stationPurchasePoints[1, 2];
            for (int i = 0; i < 60 && Flat(ustaPosition, target) >= 0.75f; i++)
            {
                Vector3 direction = Flatten(target - ustaPosition).normalized;
                stickVector = new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)) * 100f;
                MoveUsta(0.1f);
            }
            stickVector = Vector2.zero;
            bool walkedRack = Flat(ustaPosition, target) < 0.85f;
            for (int i = 0; i < 5 && shop.state.rackLevel == 0; i++) TickPurchasePads(1f);
            bool rackPaid = walkedRack && shop.state.rackLevel == 1 && beforeRack - save.coins == rackPrice && shop.state.padPaid[2] == 0;
            paid &= rackPaid;
            Debug.Log((paid ? "PASS" : "FAIL") + " pads tour: stationOpened=" + (shop.state.stations == 2)
                + " walked=" + walked + " charged=" + (before - beforeRack) + "/" + price
                + " rack=" + rackPaid + " rackCharged=" + (beforeRack - save.coins) + "/" + rackPrice);
            File.Delete(TourFlag);
        }

        private IEnumerator AutoTourUrgent()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            SelectShop(0);
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(2f);
            TourClosePanels();
            ShopRuntime shop = shops[0];
            CustomerAgent targetCustomer = null;
            foreach (CustomerAgent waiting in shop.queue) if (waiting.phase == CustomerPhase.Queued) targetCustomer = waiting;
            if (targetCustomer == null)
            {
                Spawn(shop);
                foreach (CustomerAgent waiting in shop.queue) targetCustomer = waiting;
                if (targetCustomer != null) { targetCustomer.PlaceAt(shop.queuePoints[shop.queue.Count - 1]); targetCustomer.phase = CustomerPhase.Queued; }
            }
            if (targetCustomer == null) { Debug.Log("FAIL urgent tour: no queued customer"); File.Delete(TourFlag); yield break; }
            long originalReward = targetCustomer.reward;
            BeginUrgent(targetCustomer);
            float yaw = CameraController.Yaw * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            for (int i = 0; i < 60 && Flat(ustaPosition, targetCustomer.body.transform.position) > UrgentRules.ReachDistance - 0.1f; i++)
            {
                Vector3 direction = Flatten(targetCustomer.body.transform.position - ustaPosition).normalized;
                stickVector = new Vector2(Vector3.Dot(direction, right), Vector3.Dot(direction, forward)) * 100f;
                MoveUsta(0.1f);
            }
            stickVector = Vector2.zero;
            TickUrgent();
            bool rescued = targetCustomer.urgentSaved && targetCustomer.reward == UrgentRules.RescueReward(originalReward)
                && shop.queue.Count > 0 && shop.queue.Peek() == targetCustomer;
            CustomerAgent missed = null;
            foreach (CustomerAgent waiting in shop.queue) if (waiting != targetCustomer && waiting.phase == CustomerPhase.Queued) missed = waiting;
            if (missed == null)
            {
                Spawn(shop);
                foreach (CustomerAgent waiting in shop.queue) if (waiting != targetCustomer) missed = waiting;
                if (missed != null) { missed.PlaceAt(shop.queuePoints[shop.queue.Count - 1]); missed.phase = CustomerPhase.Queued; }
            }
            if (missed != null)
            {
                BeginUrgent(missed);
                urgentUntil = Time.time - 0.1f;
                TickUrgent();
            }
            bool expired = missed != null && missed.phase == CustomerPhase.Leaving && !shop.queue.Contains(missed);
            Debug.Log((rescued && expired ? "PASS" : "FAIL") + " urgent tour: rescued=" + rescued + " expired=" + expired);
            File.Delete(TourFlag);
        }

        private IEnumerator AutoTourCombo()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            SelectShop(0);
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(2f);
            TourClosePanels();
            comboValue = 0f;
            fireUntil = 0f;
            RecordCombo(ComboAction.Box);
            RecordCombo(ComboAction.Repair);
            RecordCombo(ComboAction.Till);
            bool accumulated = Mathf.Abs(comboValue - 0.73f) < 0.001f;
            RecordCombo(ComboAction.Repair);
            TickCombo(0.1f);
            bool previousManager = save.managers[0];
            save.managers[0] = true;
            long paidDuringFire = PayIntoShop(shops[0], 100, shops[0].center);
            save.managers[0] = previousManager;
            bool started = FireActive && comboHud.activeSelf && comboFill.fillAmount >= 0.99f
                && comboText.text.Contains("2") && paidDuringFire == 200;
            fireUntil = Time.time - 0.01f;
            TickCombo(0.1f);
            bool ended = !FireActive && ApplyFireIncome(100) == 100;
            Debug.Log((accumulated && started && ended ? "PASS" : "FAIL") + " combo tour: meter=" + accumulated + " fire=" + started + " ended=" + ended);
            File.Delete(TourFlag);
        }

        private IEnumerator AutoTourActiveRepair()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            ShopRuntime shop = shops[0];
            if (save.managers != null && save.managers.Length > 0) save.managers[0] = false;
            cameraController.ZoomToShop(shop.center);
            yield return new WaitForSecondsRealtime(1f);
            StationController station = null;
            float deadline = Time.time + 60f;
            while (Time.time < deadline)
            {
                foreach (StationController candidate in shop.stations)
                    if (candidate.customer != null && candidate.customer.phase == CustomerPhase.Repairing &&
                        !candidate.activeBoosted && Time.time <= candidate.activePromptUntil && candidate.remaining > 2f)
                    { station = candidate; break; }
                if (station != null) break;
                yield return null;
            }
            if (station == null)
            {
                Debug.Log("FAIL active repair tour: no repair prompt within 60 seconds");
                File.Delete(TourFlag);
                yield break;
            }
            Directory.CreateDirectory(TourDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(TourDir, "v33-active-before.png"));
            int jobsBefore = completedJobs;
            float remainingBefore = station.remaining;
            float expectedRate = BenchFactor(shop, shop.stations.IndexOf(station)) * 2f;
            bool tapped = TryTapActiveRepair(shop, station.position);
            bool boosted = station.activeBoosted && station.activeTip;
            ScreenCapture.CaptureScreenshot(Path.Combine(TourDir, "v33-active-after.png"));
            yield return new WaitForSecondsRealtime(0.35f);
            float measuredDelta = remainingBefore - station.remaining;
            bool faster = measuredDelta > 0.25f * expectedRate;
            deadline = Time.time + 35f;
            while (Time.time < deadline && completedJobs == jobsBefore) yield return null;
            bool completed = completedJobs > jobsBefore;
            bool secondTier = false;
            if (completed)
            {
                save.benchParts[UstaRules.Slot(0, 0)] = UstaRules.MaxParts;
                StationController second = null;
                deadline = Time.time + 45f;
                while (Time.time < deadline)
                {
                    foreach (StationController candidate in shop.stations)
                        if (candidate.customer != null && candidate.customer.phase == CustomerPhase.Repairing &&
                            !candidate.activeBoosted && Time.time <= candidate.activePromptUntil)
                        { second = candidate; break; }
                    if (second != null) break;
                    yield return null;
                }
                if (second != null && TryTapActiveRepair(shop, second.position))
                    secondTier = second.activeTipTier == 2;
            }
            bool passed = tapped && boosted && faster && completed && secondTier;
            Debug.Log((passed ? "PASS" : "FAIL") + " active repair tour: tapped=" + tapped +
                " boosted=" + boosted + " faster=" + faster + " completed=" + completed + " secondTier=" + secondTier +
                " delta=" + measuredDelta.ToString("F2") + " rate=" + expectedRate.ToString("F2"));
            File.Delete(TourFlag);
        }

        private IEnumerator AutoTourCrowd()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            ShopRuntime shop = shops[0];
            int oldWorkers = shop.state.workers, oldLimit = shop.queueLimit;
            shop.state.workers = 0;
            shop.queueLimit = Mathf.Min(9, shop.queuePoints.Count);
            float minQueue = float.MaxValue, minMoving = float.MaxValue, minMixed = float.MaxValue;
            string worstMixedPair = "none";
            string worstMovingPair = "none";
            int overlappingFrames = 0, sampleFrames = 0;
            float start = Time.time;
            float nextSpawn = start;
            int completedBefore = save.applianceJobs;
            while (Time.time - start < 62f)
            {
                if (Time.time - start >= 35f && shop.state.workers == 0) shop.state.workers = oldWorkers;
                if (Time.time >= nextSpawn && shop.queue.Count < shop.queueLimit)
                {
                    Spawn(shop);
                    nextSpawn = Time.time + 0.7f;
                }
                if (Time.time - start > 12f)
                {
                    float frameQueue = float.MaxValue, frameMoving = float.MaxValue, frameMixed = float.MaxValue;
                    for (int i = 0; i < customers.Count; i++)
                    for (int j = i + 1; j < customers.Count; j++)
                    {
                        CustomerAgent a = customers[i], b = customers[j];
                        if (!a.body.activeSelf || !b.body.activeSelf || a.shop != shop || b.shop != shop ||
                            a.phase == CustomerPhase.Repairing || b.phase == CustomerPhase.Repairing) continue;
                        float gap = Flat(a.body.transform.position, b.body.transform.position);
                        if (a.phase == CustomerPhase.Queued && b.phase == CustomerPhase.Queued)
                            frameQueue = Mathf.Min(frameQueue, gap);
                        else
                        {
                            frameMoving = Mathf.Min(frameMoving, gap);
                            if (gap < minMoving)
                                worstMovingPair = "a=" + a.phase + " at " + a.body.transform.position.ToString("F1")
                                    + " to " + a.target.ToString("F1") + " b=" + b.phase + " at " + b.body.transform.position.ToString("F1")
                                    + " to " + b.target.ToString("F1") + " t=" + (Time.time - start).ToString("F1");
                        }
                    }
                    foreach (Walker walker in walkers)
                    {
                        if (walker.state != WalkerState.Walking && walker.state != WalkerState.WaitingBus) continue;
                        if (!walker.root.gameObject.activeSelf) continue;
                        foreach (CustomerAgent customer in customers)
                        {
                            if (customer.phase == CustomerPhase.Repairing || !customer.body.activeSelf) continue;
                            float mixedGap = Flat(walker.root.position, customer.body.transform.position);
                            frameMixed = Mathf.Min(frameMixed, mixedGap);
                            if (mixedGap < minMixed)
                                worstMixedPair = "walker=" + walker.id + ":" + walker.state + " at " + walker.root.position.ToString("F1")
                                    + " customer=" + customer.phase + " at " + customer.body.transform.position.ToString("F1")
                                    + " t=" + (Time.time - start).ToString("F1");
                        }
                    }
                    minQueue = Mathf.Min(minQueue, frameQueue);
                    minMoving = Mathf.Min(minMoving, frameMoving);
                    minMixed = Mathf.Min(minMixed, frameMixed);
                    if (frameQueue < 1.60f || frameMoving < 1.35f || frameMixed < 1.10f) overlappingFrames++;
                    sampleFrames++;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            shop.state.workers = oldWorkers;
            shop.queueLimit = oldLimit;
            bool busSeparated = false;
            CustomerAgent probe = null;
            foreach (CustomerAgent candidate in shop.queue) if (candidate.phase == CustomerPhase.Queued) { probe = candidate; break; }
            if (probe != null && walkers.Count > 0)
            {
                Walker passenger = walkers[0];
                WalkerState oldState = passenger.state;
                Vector3 oldPosition = passenger.position, oldRootPosition = passenger.root.position, oldSide = passenger.side;
                bool wasActive = passenger.root.gameObject.activeSelf;
                passenger.state = WalkerState.WaitingBus;
                passenger.position = probe.body.transform.position;
                passenger.root.position = probe.body.transform.position;
                passenger.root.gameObject.SetActive(true);
                ResolveCrowdSpacing();
                busSeparated = Flat(passenger.root.position, probe.body.transform.position) >= 1.10f;
                passenger.state = oldState;
                passenger.position = oldPosition;
                passenger.root.position = oldRootPosition;
                passenger.side = oldSide;
                passenger.root.gameObject.SetActive(wasActive);
            }
            bool passed = overlappingFrames == 0 && sampleFrames > 100 && save.applianceJobs > completedBefore && busSeparated;
            Debug.Log((passed ? "PASS" : "FAIL") + " crowd tour: queueMin=" + minQueue.ToString("F2")
                + " movingMin=" + minMoving.ToString("F2") + " mixedMin=" + minMixed.ToString("F2")
                + " overlapping=" + overlappingFrames + "/" + sampleFrames
                + " waiting=" + shop.queue.Count + " jobs=" + (save.applianceJobs - completedBefore) + " bus=" + busSeparated
                + " worstMixed=" + worstMixedPair + " worstMoving=" + worstMovingPair);
            File.Delete(TourFlag);
        }
#else
        private void MaybeStartAutoTour() { }
#endif
    }
}
