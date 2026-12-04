using UnityEngine;

namespace RepairTown
{
    // Special visitors. Every few minutes a black limousine stops in front of a street-side workshop and a VIP
    // with a gold crown steps out, goes to the front of the queue and pays three times the usual (sometimes a
    // diamond too). The parcel van delivers an optional reward outside the first workshop.
    public sealed partial class RepairTownGame
    {
        private const float DeliveryBayX = -11.0f;
        private float repairTurboUntil;
        private GameObject courierPackage, courierOpenPackage;
        private Vector3 courierPackageScale;
        private RectTransform courierPackageRing;
        private float courierPackageReadyUntil, courierPackageOpenUntil;
        private bool eventTestMode;
        private Vehicle limo;
        private Vehicle van;
        private ShopRuntime vipShop;

        private float RepairTurboFactor() { return Time.time < repairTurboUntil ? 1.2f : 1f; }

        private void BuildVisitors()
        {
            if (smokeMode || vehicles.Count == 0) return;
            Transform root = new GameObject("Visitors").transform;
            limo = new Vehicle { id = 300, root = BuildLimo(root), speed = 3.2f, halfLength = 2.2f };
            Park(limo);
            vehicles.Add(limo);
            GameObject vanModel = PlaceSizedModel("KenneyCars/delivery", "Parcel van", Vector3.zero, new Vector3(1.5f, 1.6f, 2.9f), 0f, root, true, 0.05f);
            if (vanModel != null)
            {
                AddHeadlights(vanModel.transform, 0.5f, 0.6f, 1.42f);
                van = new Vehicle { id = 301, root = vanModel.transform, speed = 3.0f, halfLength = 1.45f };
                Park(van);
                vehicles.Add(van);
            }
        }

        // Waits out of sight, not part of the traffic, until it is called.
        private static void Park(Vehicle vehicle)
        {
            vehicle.parked = true;
            vehicle.route = new[] { new Vector3(MapEastX + 30f, 0f, -7.25f), new Vector3(MapEastX + 31f, 0f, -7.25f) };
            vehicle.leg = 0;
            vehicle.root.position = vehicle.route[0];
            vehicle.root.gameObject.SetActive(false);
        }

        private void Dispatch(Vehicle vehicle, float stopX, VehicleJob job)
        {
            vehicle.root.gameObject.SetActive(true);
            Vector3[] route = { new Vector3(MapEastX, 0f, -7.25f), new Vector3(stopX, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) };
            StartRoute(vehicle, route, job, 1, 0, 0f);
        }

        private Transform BuildLimo(Transform parent)
        {
            Transform car = new GameObject("VIP limousine").transform;
            car.SetParent(parent);
            Color body = new Color(0.08f, 0.09f, 0.11f), glass = new Color(0.25f, 0.32f, 0.40f), chrome = new Color(0.82f, 0.84f, 0.86f);
            SoftCube("Limo body", new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 0.6f, 4.4f), body, car);
            SoftCube("Limo cabin", new Vector3(0f, 1.05f, -0.2f), new Vector3(1.36f, 0.5f, 3.2f), body, car);
            SoftCube("Limo windows", new Vector3(0f, 1.07f, -0.2f), new Vector3(1.4f, 0.32f, 3.0f), glass, car);
            SoftCube("Limo chrome stripe", new Vector3(0f, 0.62f, 0f), new Vector3(1.53f, 0.05f, 4.3f), chrome, car);
            SoftCube("Limo grille", new Vector3(0f, 0.5f, 2.21f), new Vector3(0.9f, 0.22f, 0.04f), chrome, car);
            for (int w = 0; w < 4; w++)
            {
                GameObject wheel = Cylinder("Limo wheel", new Vector3(w % 2 == 0 ? -0.72f : 0.72f, 0.3f, w < 2 ? -1.45f : 1.45f), new Vector3(0.6f, 0.1f, 0.6f), new Color(0.12f, 0.12f, 0.13f), car);
                wheel.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            }
            AddHeadlights(car, 0.52f, 0.55f, 2.22f);
            return car;
        }

        private enum CityEvent { Bench, Vip, Courier, Urgent, Rush, Lucky }
        private static readonly CityEvent[] CityEvents =
        {
            CityEvent.Bench, CityEvent.Vip, CityEvent.Courier, CityEvent.Urgent,
            CityEvent.Rush, CityEvent.Courier, CityEvent.Lucky, CityEvent.Vip, CityEvent.Courier
        };
        private float nextCityEventAt, eventDelayUntil, rushUntil;
        private int cityEventIndex;

        private void TickVisitors(float dt)
        {
            TickCourierPackage();
            TickBenchStall();
            if (limo == null || smokeMode || (renderMode && !visitorTimelineTestMode) || TutorialActive || AnyPanelOpen()) return;
            if (nextCityEventAt == 0f) nextCityEventAt = Time.time + 60f;
            if (Time.time < nextCityEventAt || Time.time < eventDelayUntil || stalledStation != null
                || urgentCustomer != null || vipShop != null || (van != null && !van.parked)
                || Time.time < courierPackageReadyUntil || Time.time < rushUntil) return;

            CityEvent kind = CityEvents[cityEventIndex % CityEvents.Length];
            if (!TryStartCityEvent(kind))
            {
                if (Time.time - nextCityEventAt < 20f) { eventDelayUntil = Time.time + 2f; return; }
                kind = CityEvent.Rush;
                if (!TryStartCityEvent(kind)) return;
            }

            if (visitorTimelineTestMode) RecordCityEvent(kind);
            cityEventIndex = (cityEventIndex + 1) % CityEvents.Length;
            nextCityEventAt = Time.time + 70f;
        }

        private bool TryStartCityEvent(CityEvent kind)
        {
            ShopRuntime first = shops[0];
            if (!first.state.unlocked || ShopUnderConstruction(0)) return false;
            switch (kind)
            {
                case CityEvent.Bench:
                    BeginBenchStall();
                    return stalledStation != null;
                case CityEvent.Vip:
                    if (!limo.parked || !CustomerQueuePolicy.CanAccept(customers.Count, MaxCustomers,
                        first.queue.Count, first.queueLimit, first.queuePoints.Count)) return false;
                    vipShop = first;
                    Dispatch(limo, 0.4f, VehicleJob.VipDrop);
                    Notice(save.shiftReputation >= 25
                        ? (save.language == "tr" ? "Şirket müşterisi yolda. Ödül 4 kat!" : "A business client is coming. Pays 4×!")
                        : T("vipComing"));
                    PlaySound(arrivalSound);
                    return true;
                case CityEvent.Courier:
                    if (van == null || !van.parked) return false;
                    Walker courier = ReserveOffstageWalker();
                    if (courier == null) return false;
                    van.passenger = courier;
                    Dispatch(van, DeliveryBayX, VehicleJob.Delivery);
                    return true;
                case CityEvent.Urgent:
                    foreach (CustomerAgent guest in first.queue)
                    {
                        if (guest.phase != CustomerPhase.Queued || guest.vip) continue;
                        BeginUrgent(guest);
                        PlaySound(arrivalSound);
                        return true;
                    }
                    return false;
                case CityEvent.Lucky:
                    foreach (CustomerAgent guest in first.queue)
                    {
                        if (guest.vip || guest.lucky) continue;
                        guest.lucky = true;
                        EmoteBubble.Show(guest.body, "emote_heart", 3f);
                        Notice(save.language == "tr" ? "Şans müşterisi sırada. Tamir edersen sandık kazanırsın!" : "A lucky customer is waiting. Finish the repair for a chest!");
                        PlaySound(arrivalSound);
                        return true;
                    }
                    return false;
                case CityEvent.Rush:
                    rushUntil = Time.time + 25f;
                    Notice(save.language == "tr" ? "Yoğun saat! Daha fazla müşteri ve %30 bahşiş." : "Rush hour! More customers and 30% tips.");
                    PlaySound(arrivalSound);
                    return true;
                default: return false;
            }
        }

        // Called from ArriveAtStop.
        private void VipArrives(Vehicle car)
        {
            car.dwell = 2.5f;
            ShopRuntime shop = vipShop;
            vipShop = null;
            if (shop == null || !CustomerQueuePolicy.CanAccept(customers.Count, MaxCustomers, shop.queue.Count,
                shop.queueLimit, shop.queuePoints.Count)) return;
            Vector3 door = car.root.position + new Vector3(0f, 0.12f, 1.2f);
            CustomerBody person = TakeCustomerBody(door);
            ItemKind itemKind = PickItem(shop.index);
            PooledItem item = TakeItem(itemKind, person.root.transform);
            CustomerAgent vip = new CustomerAgent { baseScale = person.baseScale, body = person.root, carriedItem = item.root, itemStatus = item.status, itemKind = itemKind, reward = CityRules.ScaleReward((RewardForShop(shop) + ItemBonus(itemKind)) * (save.shiftReputation >= 25 ? 4 : 3), save.cityIndex), repairSeconds = RepairSecondsForItem(shop, itemKind), leftArm = person.leftArm, rightArm = person.rightArm, leftLeg = person.leftLeg, rightLeg = person.rightLeg, animator = person.animator, shop = shop, phase = CustomerPhase.Arriving, vip = true };
            customerBodies[vip] = person;
            customers.Add(vip);
            SetCrown(person.root, true);
            Debug.Log("[Ziyaretçi] VIP sıraya girdi: atölye " + shop.index);
            // Priority is resolved when a bench opens. The VIP never moves other customers backwards.
            shop.queue.Enqueue(vip);
            RouteToQueue(vip, shop.queuePoints[shop.queue.Count - 1]);
            EmoteBubble.Show(person.root, "emote_heart", 2f);
            RequestRefresh();
        }

        // Gold crown on a customer's head; bodies are reused, so it is switched off for everyone else.
        private static void SetCrown(GameObject body, bool on)
        {
            Transform crown = body.transform.Find("VIP crown");
            if (crown == null)
            {
                if (!on) return;
                Color gold = new Color(1f, 0.78f, 0.22f);
                crown = new GameObject("VIP crown").transform;
                crown.SetParent(body.transform, false);
                crown.localPosition = new Vector3(0f, 1.92f, 0f);
                Cylinder("Crown band", body.transform.position + new Vector3(0f, 1.92f, 0f), new Vector3(0.42f, 0.06f, 0.42f), gold, crown);
                for (int point = 0; point < 5; point++)
                {
                    float angle = point * Mathf.PI * 2f / 5f;
                    Sphere("Crown point", body.transform.position + new Vector3(Mathf.Cos(angle) * 0.18f, 2.04f, Mathf.Sin(angle) * 0.18f), new Vector3(0.08f, 0.14f, 0.08f), gold, crown);
                }
                foreach (Renderer part in crown.GetComponentsInChildren<Renderer>()) part.sharedMaterial = GlowMaterial(gold);
            }
            crown.gameObject.SetActive(on);
        }

        // Courier steps out of the van with a box, puts it on the delivery pad and gets back in.
        private void CourierArrives(Vehicle car)
        {
            car.dwell = 40f; // released when the courier is back; 40 s is only a safety limit
            Walker courier = car.passenger;
            car.passenger = null;
            if (courier == null) { car.dwell = 1f; return; }
            Vector3 door = car.root.position + new Vector3(0f, 0.08f, 1.15f);
            Appear(courier, door);
            if (courier.box == null)
            {
                Quaternion facing = courier.root.rotation;
                courier.root.rotation = Quaternion.identity;
                courier.box = new GameObject("Courier box");
                courier.box.transform.SetParent(courier.root, false);
                SoftCube("Parcel", courier.root.position + new Vector3(0f, 1.0f, 0.32f), new Vector3(0.5f, 0.38f, 0.42f), new Color(0.78f, 0.60f, 0.40f), courier.box.transform);
                SoftCube("Parcel tape", courier.root.position + new Vector3(0f, 1.2f, 0.32f), new Vector3(0.52f, 0.02f, 0.1f), new Color(0.93f, 0.44f, 0.33f), courier.box.transform);
                courier.root.rotation = facing;
            }
            courier.box.SetActive(true);
            if (courier.bag != null) courier.bag.SetActive(false);
            courier.path.Clear();
            courier.step = 0;
            courier.path.Add(new Vector3(DeliveryBayX, 0.08f, NorthWalkZ));
            Vector3 drop = CourierDropPoint(shops[0]);
            courier.path.Add(new Vector3(drop.x, 0.08f, NorthWalkZ));
            courier.path.Add(drop);
            courier.after = AfterPath.Deliver;
            courier.car = car;
        }

        private void CourierDelivered(Walker courier)
        {
            if (courier.box != null) courier.box.SetActive(false);
            ShowCourierPackage();
            Vehicle car = courier.car;
            courier.path.Clear();
            courier.step = 0;
            courier.path.Add(new Vector3(CourierDropPoint(shops[0]).x, 0.08f, NorthWalkZ));
            courier.path.Add(new Vector3(DeliveryBayX, 0.08f, NorthWalkZ));
            courier.path.Add(car != null ? car.root.position + new Vector3(0f, 0.08f, 1.15f) : new Vector3(DeliveryBayX, 0.08f, -6.05f));
            courier.after = AfterPath.BackToVan;
        }

        private static Vector3 CourierDropPoint(ShopRuntime shop)
        {
            return shop.center + new Vector3(-1.6f, 0.08f, -4.1f);
        }

        private void ShowCourierPackage()
        {
            if (van == null) return;
            if (courierPackage == null)
            {
                courierPackage = PlaceSizedModel("KenneyFurniture/cardboardBoxClosed", "Delivery to open",
                    CourierDropPoint(shops[0]), new Vector3(0.85f, 0.65f, 0.7f), -12f, van.root.parent);
                if (courierPackage == null) return;
                courierPackageScale = courierPackage.transform.localScale;
                courierOpenPackage = PlaceSizedModel("KenneyFurniture/cardboardBoxOpen", "Opened delivery",
                    courierPackage.transform.position, new Vector3(0.9f, 0.65f, 0.75f), -12f, van.root.parent);
                courierPackageRing = UiPart("Delivery tap ring", safeRoot, Vector2.zero, new Vector2(112f, 112f), RingSprite(), Gold);
                courierPackageRing.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            }

            courierPackageReadyUntil = Time.time + 32f;
            courierPackage.SetActive(true);
            if (courierOpenPackage != null) courierOpenPackage.SetActive(false);
            PlaySound(arrivalSound);
            Notice(save.language == "tr" ? "Teslimat geldi. Pakete dokun!" : "Delivery arrived. Tap the parcel!");
            TickCourierPackage();
        }

        private Vector3 CourierPackageScreenPoint()
        {
            return gameCamera.WorldToScreenPoint(courierPackage.transform.position + Vector3.up * 0.3f);
        }

        private void TickCourierPackage()
        {
            if (courierPackage == null) return;
            bool ready = Time.time < courierPackageReadyUntil;
            courierPackage.SetActive(ready);
            if (courierOpenPackage != null) courierOpenPackage.SetActive(Time.time < courierPackageOpenUntil);
            Vector3 screen = CourierPackageScreenPoint();
            bool showRing = ready && screen.z > 0f && !TutorialActive && !ShiftReportOpen && !photoMode && !AnyPanelOpen()
                && RectTransformUtility.RectangleContainsScreenPoint(safeRoot, screen);
            courierPackageRing.gameObject.SetActive(showRing);
            if (!showRing) return;
            float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.12f;
            courierPackage.transform.localScale = courierPackageScale * pulse;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screen, null, out Vector2 local))
                courierPackageRing.anchoredPosition = local;
            courierPackageRing.localScale = Vector3.one * pulse;
        }

        private bool TryOpenCourierPackage(Vector2 point)
        {
            if (courierPackage == null || Time.time >= courierPackageReadyUntil) return false;
            Vector3 screen = CourierPackageScreenPoint();
            if (screen.z <= 0f || ((Vector2)screen - point).sqrMagnitude > 52f * 52f) return false;
            courierPackageReadyUntil = 0f;
            courierPackageOpenUntil = Time.time + 1.4f;
            TickCourierPackage();

            float roll = Random.value;
            string result;
            if (roll < 0.55f)
            {
                long coins = System.Math.Max(45L, TimeSkipCoins(120d));
                PlayerProfileStats.CreditCoins(save, coins);
                FlyCoins(courierPackage.transform.position);
                result = "+" + coins.ToString("N0") + " " + T("coins");
            }
            else if (roll < 0.75f)
            {
                save.diamonds += 2;
                result = "+2 " + T("diamonds");
            }
            else if (roll < 0.90f)
            {
                AddChest(BoxRules.Iron, 1, false);
                result = ChestName(BoxRules.Iron);
            }
            else
            {
                repairTurboUntil = Mathf.Max(repairTurboUntil, Time.time + 60f);
                result = save.language == "tr" ? "60 sn tamir turbosu" : "60 s repair turbo";
            }
            rewardPopups?.Show(courierPackage.transform.position + Vector3.up * 1.2f, result);
            PlaySound(rewardSound);
            Haptics.Success();
            Save();
            RefreshAll();
            return true;
        }

        private bool visitorTimelineTestMode;
        private readonly System.Collections.Generic.HashSet<CityEvent> testCityEvents =
            new System.Collections.Generic.HashSet<CityEvent>();
        private float previousCityEvent, minCityEventInterval = float.MaxValue;
        private int numberCityEvents;

        private void RecordCityEvent(CityEvent kind)
        {
            if (numberCityEvents > 0) minCityEventInterval = Mathf.Min(minCityEventInterval, Time.time - previousCityEvent);
            previousCityEvent = Time.time;
            numberCityEvents++;
            testCityEvents.Add(kind);
            Debug.Log("[City event] " + kind + " at " + Time.time.ToString("F1"));
        }

        private System.Collections.IEnumerator RunCityEventTimeline()
        {
            cameraController.ZoomToShop(shops[0].center);
            cameraController.Snap();
            SeedOpeningQueue();
            Time.timeScale = 5f;
            float end = Time.time + 300f;
            float timeout = Time.realtimeSinceStartup + 100f;
            while (Time.time < end && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
                if (save.tills[0] > 0) CollectTill(0);
                if (courierPackage != null && Time.time < courierPackageReadyUntil)
                    TryOpenCourierPackage(CourierPackageScreenPoint());
            }

            long original = save.shiftReputation;
            save.shiftReputation = 11;
            GrantShiftReputation(1);
            bool discount = save.shiftLastMilestone == 12 && ShopUnlockPrice(shops[1]) < shops[1].unlockCost;
            save.shiftReputation = 49;
            bool locked = !CityRules.CanMove(save);
            GrantShiftReputation(1);
            bool district = locked && save.shiftLastMilestone == 50 && CityRules.CanMove(save);
            save.shiftReputation = original;
            bool pass = testCityEvents.Count >= 3 && minCityEventInterval >= 60f && discount && district;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity city event timeline: unique=" + testCityEvents.Count
                + " minInterval=" + minCityEventInterval.ToString("F1") + " discount=" + discount + " district=" + district);
            Application.Quit(pass ? 0 : 1);
        }

        private System.Collections.IEnumerator RunCourierTest()
        {
            cameraController.ZoomToShop(shops[0].center);
            cameraController.Snap();
            ShowCourierPackage();
            yield return null;
            if (van == null || courierPackage == null)
            {
                Debug.LogError("FAIL Unity courier test: missing delivery asset");
                Application.Quit(1);
                yield break;
            }
            Vector3 screen = CourierPackageScreenPoint();
            bool ready = courierPackage.activeSelf && courierPackageRing.gameObject.activeSelf;
            bool missed = !TryOpenCourierPackage(new Vector2(-500f, -500f)) && courierPackage.activeSelf;
            OnWorldTap(screen);
            bool collected = !courierPackage.activeSelf && courierOpenPackage != null && courierOpenPackage.activeSelf;
            bool onlyOnce = !TryOpenCourierPackage(screen);
            ShowCourierPackage();
            courierPackageReadyUntil = Time.time;
            TickCourierPackage();
            bool expired = !courierPackage.activeSelf && !TryOpenCourierPackage(screen) && !AnyPanelOpen();
            bool pass = ready && missed && collected && onlyOnce && expired;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity courier test: ready=" + ready + " missed=" + missed
                + " collected=" + collected + " onlyOnce=" + onlyOnce + " expired=" + expired);
            Application.Quit(pass ? 0 : 1);
        }

        private void CourierBack(Walker courier)
        {
            Vehicle car = courier.car;
            courier.car = null;
            Disappear(courier, WalkerState.Offstage);
            if (car != null) car.dwell = 0.6f;
        }
    }
}
