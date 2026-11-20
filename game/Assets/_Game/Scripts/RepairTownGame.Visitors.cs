using UnityEngine;

namespace RepairTown
{
    // Special visitors. Every few minutes a black limousine stops in front of a street-side workshop and a VIP
    // with a gold crown steps out, goes to the front of the queue and pays three times the usual (sometimes a
    // diamond too). A parcel van also calls at the delivery bay: the courier carries a box onto the pad and
    // repairs run 20% faster for a minute.
    public sealed partial class RepairTownGame
    {
        private const float DeliveryBayX = -11.0f;
        private static float partsBoostUntil;
        private Vehicle limo;
        private Vehicle van;
        private ShopRuntime vipShop;
        private float nextVipAt;
        private float nextDeliveryAt;

        private static float PartsBoostFactor() { return Time.time < partsBoostUntil ? 1.2f : 1f; }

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
            nextVipAt = Time.time + Random.Range(90f, 150f);
            nextDeliveryAt = Time.time + Random.Range(60f, 120f);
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

        private void TickVisitors(float dt)
        {
            if (limo == null) return;
            if (Time.time >= nextVipAt && limo.parked)
            {
                ShopRuntime target = null;
                foreach (ShopRuntime shop in shops)
                    if (shop.index < 2 && shop.state.unlocked && shop.queue.Count < shop.queuePoints.Count - 1 && (target == null || Random.value < 0.5f)) target = shop;
                if (target != null && customers.Count < MaxCustomers)
                {
                    nextVipAt = Time.time + Random.Range(160f, 260f);
                    vipShop = target;
                    // In front of the workshop, clear of the signal crossing next to the first one.
                    Dispatch(limo, target.index == 0 ? 0.4f : target.center.x, VehicleJob.VipDrop);
                    Notice(T("vipComing"));
                    Debug.Log("[Ziyaretçi] VIP yola çıktı: atölye " + target.index);
                }
                else nextVipAt = Time.time + 10f; // A full queue should postpone, not consume, this visit.
            }
            if (van != null && Time.time >= nextDeliveryAt && van.parked)
            {
                Walker courier = ReserveOffstageWalker();
                if (courier != null)
                {
                    nextDeliveryAt = Time.time + Random.Range(220f, 320f);
                    van.passenger = courier;
                    Dispatch(van, DeliveryBayX, VehicleJob.Delivery);
                    Debug.Log("[Ziyaretçi] Kargo yola çıktı");
                }
                else nextDeliveryAt = Time.time + 10f; // Walkers can temporarily all be in use.
            }
        }

        // Called from ArriveAtStop.
        private void VipArrives(Vehicle car)
        {
            car.dwell = 2.5f;
            ShopRuntime shop = vipShop;
            vipShop = null;
            if (shop == null || shop.queue.Count >= shop.queuePoints.Count || customers.Count >= MaxCustomers) return;
            Vector3 door = car.root.position + new Vector3(0f, 0.12f, 1.2f);
            CustomerBody person = TakeCustomerBody(door);
            ItemKind itemKind = PickItem(shop.index);
            PooledItem item = TakeItem(itemKind, person.root.transform);
            CustomerAgent vip = new CustomerAgent { baseScale = person.baseScale, body = person.root, carriedItem = item.root, itemStatus = item.status, itemKind = itemKind, reward = CityRules.ScaleReward((RewardForShop(shop) + ItemBonus(itemKind)) * 3, save.cityIndex), repairSeconds = shop.baseRepairSeconds * ItemTimeMultiplier(itemKind), leftArm = person.leftArm, rightArm = person.rightArm, leftLeg = person.leftLeg, rightLeg = person.rightLeg, animator = person.animator, shop = shop, phase = CustomerPhase.Arriving, vip = true };
            customerBodies[vip] = person;
            customers.Add(vip);
            SetCrown(person.root, true);
            Debug.Log("[Ziyaretçi] VIP sıraya girdi: atölye " + shop.index);
            // To the front of the queue; everyone else steps back one place.
            CustomerAgent[] waiting = shop.queue.ToArray();
            shop.queue.Clear();
            shop.queue.Enqueue(vip);
            foreach (CustomerAgent other in waiting) shop.queue.Enqueue(other);
            int slot = 0;
            foreach (CustomerAgent queued in shop.queue) RouteToQueue(queued, shop.queuePoints[slot++]);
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
            courier.path.Add(new Vector3(DeliveryBayX, 0.08f, -4.0f));
            courier.after = AfterPath.Deliver;
            courier.car = car;
        }

        private void CourierDelivered(Walker courier)
        {
            if (courier.box != null) courier.box.SetActive(false);
            partsBoostUntil = Mathf.Max(partsBoostUntil, Time.time + 60f); // never cut a longer chest boost
            Debug.Log("[Ziyaretçi] Kargo teslim edildi; 60 saniye hız bonusu");
            Notice(T("partsArrived"));
            if (rewardPopups != null) rewardPopups.Show(courier.position + new Vector3(0f, 2f, 0f), "+20%");
            Vehicle car = courier.car;
            courier.path.Clear();
            courier.step = 0;
            courier.path.Add(new Vector3(DeliveryBayX, 0.08f, NorthWalkZ));
            courier.path.Add(car != null ? car.root.position + new Vector3(0f, 0.08f, 1.15f) : new Vector3(DeliveryBayX, 0.08f, -6.05f));
            courier.after = AfterPath.BackToVan;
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
