using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private static readonly Color Cardboard = new Color(0.80f, 0.60f, 0.38f);
        private static readonly Color CardboardTape = new Color(0.93f, 0.82f, 0.55f);

        private GameObject usta;
        private bool phoneFeedbackTestMode;
        private Animator ustaAnimator;
        private Vector3 ustaPosition;
        private int ustaShop = -1;
        private int ustaHelpBench = -1;
        private Vector2 stickVector;
        private RectTransform stickBase, stickKnob;
        private readonly Animator[] apprenticeAnimators = new Animator[UstaRules.Workshops];
        private readonly GameObject[] apprenticeBodies = new GameObject[UstaRules.Workshops];
        private bool ustaBuilt;

        private string UT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "hint": return tr ? "Tamire yardım etmek için ustayı tezgâha sürükle." : "Drag your technician to a bench to help repair.";
                case "help": return tr ? "Usta yardımı ×2" : "Master's touch ×2";
                case "apprenticeRow": return tr ? "Çırak al" : "Hire an apprentice";
                case "apprenticeHint": return tr ? "İlk tezgâhta tamir hızı +%25" : "First bench repair speed +25%";
                case "apprenticeOn": return tr ? "Çırak çalışıyor" : "Apprentice at work";
                case "apprenticeOnHint": return tr ? "İlk tezgâhta tamir hızı +%25" : "First bench repair speed +25%";
                case "apprenticeHired": return tr ? "Çırak işe başladı!" : "Your apprentice started work!";
                default: return T(key);
            }
        }

        private static Vector3 RackPoint(ShopRuntime shop) { return shop.center + new Vector3(3.45f, 0.06f, -3.3f); }
        private static Vector3 BenchFront(ShopRuntime shop, int bench) { return shop.stations[bench].position + new Vector3(0f, 0f, -1.15f); }

        // ================= build =================

        private void BuildUsta()
        {
            UstaRules.Normalize(save);
            foreach (ShopRuntime shop in shops) BuildRack(shop);
            usta = CreatePerson("Repair worker", Vector3.zero, new Color(1f, 0.62f, 0.20f), null, out _, out _, out _, out _, 2);
            usta.name = "Player usta";
            ustaAnimator = usta.GetComponentInChildren<Animator>();
            if (ustaAnimator != null) ustaAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // A bright ring under the feet so the player always finds their own technician.
            GameObject ring = Cylinder("Usta ring", Vector3.zero, new Vector3(1.05f, 0.012f, 1.05f), new Color(1f, 0.78f, 0.20f), usta.transform);
            ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            GameObject inner = Cylinder("Usta ring inner", Vector3.zero, new Vector3(0.85f, 0.014f, 0.85f), new Color(0.98f, 0.95f, 0.85f), usta.transform);
            inner.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            usta.SetActive(false);
            BuildStick();
            cameraController.StickBegin = StickBegin;
            cameraController.StickDrag = d => { stickVector = d; MoveStickKnob(d); };
            cameraController.StickEnd = () => { stickVector = Vector2.zero; if (stickBase != null) stickBase.gameObject.SetActive(false); };
            for (int i = 0; i < shops.Length; i++) if (save.apprentices[i] && shops[i].state.unlocked) SpawnApprentice(i);
            AddApprenticeRow();
            BuildUstaGuide();
            BuildPurchasePads();
            BuildComboHud(ring.GetComponent<Renderer>());
            ustaBuilt = true;
        }

        private GameObject PartBox(Vector3 position, Transform parent, float scale = 1f)
        {
            GameObject box = SoftCube("Usta part box", position, new Vector3(0.36f, 0.26f, 0.3f) * scale, Cardboard, parent);
            GameObject tape = SoftCube("Usta part tape", position + new Vector3(0f, 0.131f * scale, 0f), new Vector3(0.38f, 0.02f, 0.08f) * scale, CardboardTape, box.transform);
            tape.transform.localPosition = new Vector3(0f, 0.131f * scale, 0f);
            return box;
        }

        private void BuildRack(ShopRuntime shop)
        {
            Vector3 p = RackPoint(shop);
            GameObject root = new GameObject("Usta parts rack");
            root.transform.SetParent(shop.building.transform, false);
            root.transform.position = p;
            Color wood = new Color(0.55f, 0.36f, 0.22f);
            SoftCube("Rack base", p + new Vector3(0f, 0.04f, 0f), new Vector3(1.25f, 0.08f, 0.75f), wood, root.transform);
            for (int side = 0; side < 2; side++)
                SoftCube("Rack post", p + new Vector3(side == 0 ? -0.58f : 0.58f, 0.7f, 0.3f), new Vector3(0.08f, 1.4f, 0.08f), wood, root.transform);
            for (int shelf = 0; shelf < 2; shelf++)
            {
                SoftCube("Rack shelf", p + new Vector3(0f, 0.55f + shelf * 0.55f, 0.18f), new Vector3(1.2f, 0.06f, 0.42f), wood, root.transform);
                for (int b = 0; b < 3; b++) PartBox(p + new Vector3(-0.38f + b * 0.38f, 0.72f + shelf * 0.55f, 0.18f), root.transform, 0.9f);
            }
            for (int b = 0; b < 2; b++) PartBox(p + new Vector3(-0.3f + b * 0.55f, 0.21f, -0.1f), root.transform);
        }

        private void BuildStick()
        {
            stickBase = UiImage("Usta joystick", safeRoot, Vector2.zero, new Vector2(210f, 210f), MobileIconFactory.Circle(), new Color(0.06f, 0.12f, 0.18f, 0.32f));
            Outline edge = stickBase.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(1f, 1f, 1f, 0.55f);
            edge.effectDistance = new Vector2(3f, -3f);
            stickKnob = UiImage("Usta joystick knob", stickBase, Vector2.zero, new Vector2(96f, 96f), MobileIconFactory.Circle(), new Color(1f, 0.80f, 0.30f, 0.95f));
            stickBase.gameObject.SetActive(false);
        }

        private bool StickBegin(Vector2 screen)
        {
            if (!UstaCanWork || AnyPanelOpen() || CustomizePanelOpen()) return false;
            // Panning is the default gesture. The optional character control only
            // claims a drag that starts on the technician himself.
            Vector3 avatar = gameCamera.WorldToScreenPoint(usta.transform.position + Vector3.up * 1.0f);
            if (avatar.z <= 0f || Vector2.Distance(screen, new Vector2(avatar.x, avatar.y)) > 72f) return false;
            stickBase.position = screen;
            stickKnob.anchoredPosition = Vector2.zero;
            stickBase.gameObject.SetActive(true);
            stickBase.SetAsLastSibling();
            return true;
        }

        private void MoveStickKnob(Vector2 delta)
        {
            if (stickKnob == null) return;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            Vector2 local = delta / Mathf.Max(0.01f, scale);
            stickKnob.anchoredPosition = Vector2.ClampMagnitude(local, 70f);
        }

        private int UstaTargetShop()
        {
            if (cameraController == null || !cameraController.ZoomedIn || selectedResaleStore >= 0) return -1;
            if (selectedShop < 0 || selectedShop >= shops.Length || !shops[selectedShop].state.unlocked) return -1;
            if (ShopUnderConstruction(selectedShop) && (selectedShop != ustaShop || save.buildKind[selectedShop] != BuildRules.LevelUp)) return -1;
            if (photoMode || (renderMode && !phoneFeedbackTestMode)) return -1;
            return selectedShop;
        }

        private bool UstaCanWork => ustaShop >= 0 && usta != null && usta.activeSelf && !ShopUnderConstruction(ustaShop);
        private bool ustaResting;

        private void TickUsta(float dt)
        {
            if (!ustaBuilt || shops == null) return;
            int target = UstaTargetShop();
            if (target != ustaShop) EnterUstaShop(target);
            if (UstaCanWork)
            {
                if (ustaResting) EnterUstaShop(ustaShop);
                MoveUsta(dt);
            }
            else if (ustaShop >= 0)
            {
                RestDuringRefit(shops[ustaShop], usta.transform, ustaAnimator, MaxWorkers + 1);
                ustaResting = true;
                ustaHelpBench = -1;
                stickVector = Vector2.zero;
                if (stickBase != null && stickBase.gameObject.activeSelf) stickBase.gameObject.SetActive(false);
            }
            for (int i = 0; i < shops.Length; i++)
            {
                if (apprenticeAnimators[i] == null) continue;
                CustomerAgent customer = shops[i].stations[0].customer;
                SetAnimation(apprenticeAnimators[i], customer != null && customer.phase == CustomerPhase.Repairing ? "Repair" : "Idle");
            }

            TickUstaGuide();
            TickPurchasePads(dt);
            TickCombo(dt);
        }

        private void EnterUstaShop(int shop)
        {
            ustaShop = shop;
            ustaHelpBench = -1;
            stickVector = Vector2.zero;
            ustaResting = false;
            if (shop < 0) { usta.SetActive(false); return; }
            ustaPosition = shops[shop].center + new Vector3(1.6f, 0.15f, -2.8f);
            usta.transform.position = ustaPosition;
            usta.transform.rotation = Quaternion.LookRotation(Vector3.back);
            usta.SetActive(true);
            if (!save.ustaHintShown) { Notice(UT("hint")); save.ustaHintShown = true; MarkSaveDirty(); }
        }

        private Vector3 StickToWorld(Vector2 stick)
        {
            float yaw = CameraController.Yaw * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 dir = right * stick.x + forward * stick.y;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.zero;
        }

        private void MoveUsta(float dt)
        {
            ShopRuntime shop = shops[ustaShop];
            Vector3 c = shop.center;
            float pixels = stickVector.magnitude / Mathf.Max(0.01f, canvas != null ? canvas.scaleFactor : 1f);
            bool moving = pixels > 10f;
            if (moving)
            {
                Vector3 dir = StickToWorld(stickVector);
                ustaPosition += dir * UstaRules.WalkSpeed * Mathf.Clamp01(pixels / 60f) * dt;
                usta.transform.rotation = Quaternion.Slerp(usta.transform.rotation, Quaternion.LookRotation(dir), Mathf.Min(1f, dt * 12f));
            }
            // Stay in the shop and its forecourt; slide around benches and the rack.
            ustaPosition.x = Mathf.Clamp(ustaPosition.x, c.x - 3.9f, c.x + 3.95f);
            ustaPosition.z = Mathf.Clamp(ustaPosition.z, c.z - 5.6f, c.z + 3.5f);
            for (int i = 0; i < shop.state.stations && i < shop.stations.Count; i++) PushOut(shop.stations[i].position, 0.95f);
            PushOut(RackPoint(shop) + new Vector3(0f, 0f, 0.15f), 0.7f);
            ustaPosition.y = 0.15f;
            usta.transform.position = ustaPosition;
            if (moving) cameraController.FocusOn(Vector3.Lerp(c, ustaPosition, 0.55f));

            // Which bench is the player standing at?
            ustaHelpBench = -1;
            float best = 1.75f;
            for (int i = 0; i < shop.state.stations && i < shop.stations.Count; i++)
            {
                float d = Flat(ustaPosition, shop.stations[i].position);
                if (d < best) { best = d; ustaHelpBench = i; }
            }
            bool helping = !moving && ustaHelpBench >= 0 && shop.stations[ustaHelpBench].customer != null && shop.stations[ustaHelpBench].customer.phase == CustomerPhase.Repairing;
            if (helping) usta.transform.rotation = Quaternion.Slerp(usta.transform.rotation, Quaternion.LookRotation(Flatten(shop.stations[ustaHelpBench].position - ustaPosition)), Mathf.Min(1f, dt * 8f));
            SetAnimation(ustaAnimator, moving ? "Walk" : helping ? "Repair" : "Idle");
            if (!helping && !moving) ustaHelpBench = ustaHelpBench >= 0 && shop.stations[ustaHelpBench].customer != null ? ustaHelpBench : -1;
        }

        private void PushOut(Vector3 center, float radius)
        {
            Vector3 d = new Vector3(ustaPosition.x - center.x, 0f, ustaPosition.z - center.z);
            float m = d.magnitude;
            if (m >= radius) return;
            if (m < 0.001f) d = Vector3.back; else d /= m;
            ustaPosition = new Vector3(center.x, ustaPosition.y, center.z) + d * radius;
        }

        private static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }
        private static Vector3 Flatten(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v : Vector3.forward; }

        private float BenchFactor(ShopRuntime shop, int bench)
        {
            bool helping = shop.index == ustaShop && bench == ustaHelpBench && stickVector.sqrMagnitude < 100f;
            return UstaRules.RepairFactor(helping, bench == 0 && save.apprentices[shop.index]);
        }

        private void OnBenchRepairDone(ShopRuntime shop, int bench)
        {
            if (shop.index == ustaShop && bench == ustaHelpBench && stickVector.sqrMagnitude < 100f)
                RecordCombo(ComboAction.Repair);
        }

        private void SpawnApprentice(int shopIndex)
        {
            ShopRuntime shop = shops[shopIndex];
            Vector3 position = shop.stations[0].position + new Vector3(-1.28f, 0.21f, 0.5f);
            GameObject body = CreatePerson("Repair worker", position, new Color(0.35f, 0.65f, 0.95f),
                shop.building.transform, out _, out _, out _, out _, 1);
            body.name = "Apprentice";
            body.transform.rotation = Quaternion.LookRotation(Flatten(shop.stations[0].position - position));
            apprenticeBodies[shopIndex] = body;
            apprenticeAnimators[shopIndex] = body.GetComponentInChildren<Animator>();
            if (save.buildKind[shopIndex] == BuildRules.LevelUp && ShopUnderConstruction(shopIndex))
                PositionRefitStaff(shop, body, apprenticeAnimators[shopIndex], MaxWorkers, true);
        }

        // ================= Yönet row =================

        private System.Collections.IEnumerator RunPhoneFeedbackTest()
        {
            ShopRuntime shop = shops[0];
            save.tutorialStep = TutorialFinished;
            save.ustaHintShown = true;
            SelectShop(0);
            cameraController.ZoomToShop(shop.center);
            cameraController.Snap();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            yield return null;

            if (ustaShop != 0) EnterUstaShop(0);
            save.coins = 2160;
            long credited = PayIntoShop(5536, shop.stations[0].position);
            bool autoPaid = credited == 5536 && save.coins == 7696;
            TickUstaGuide();
            TickPurchasePads(0f);
            string frame = System.IO.Path.Combine(System.Environment.CurrentDirectory, "Artifacts", "Screenshots", "auto-income.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(frame));
            yield return new WaitForEndOfFrame();
            bool captured = CaptureFrame(frame);
            AuditTextFit("auto-income");

            Vector3 price = gameCamera.WorldToScreenPoint(stationPurchasePrices[0, 0].transform.position);
            OnWorldTap(price);
            bool opensUpgrade = upgradesPanel.activeSelf && shop.state.stations == 1 && save.coins == 7696;

            ResaleShopper shopper = resaleShoppers[1, 1];
            Vector3 initial = shopper.body.position;
            save.city.furnishings.unlocked = true;
            save.city.furnishings.shelves = 3;
            RefreshResaleStoreVisual(1);
            shopper.clock = 2f;
            TickResaleShoppers();
            bool resaleMoves = Flat(initial, shopper.body.position) > 0.30f &&
                Flat(resaleShoppers[1, 0].browsing, shopper.browsing) > 2.8f &&
                Flat(resaleShoppers[1, 2].browsing, shopper.browsing) > 2.8f;
            bool pass = autoPaid && opensUpgrade && resaleMoves && captured;
            Debug.Log((pass ? "PASS" : "FAIL") + " phone-feedback: autoPaid=" + autoPaid + " opensUpgrade=" + opensUpgrade
                + " resaleMoves=" + resaleMoves + " captured=" + captured + " screen=" + Screen.width + "x" + Screen.height);
            Application.Quit(pass ? 0 : 1);
        }

        private void AddApprenticeRow()
        {
            RectTransform card = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            const float extra = 92f;
            card.sizeDelta += new Vector2(0f, extra);
            foreach (RectTransform child in card) child.anchoredPosition += new Vector2(0f, extra * 0.5f);
            string lowestKey = buttons.ContainsKey("designRow") ? "designRow" : buttons.ContainsKey("manager") ? "manager" : "night";
            float lowest = buttons[lowestKey].GetComponent<RectTransform>().anchoredPosition.y;
            Color blue = new Color(0.25f, 0.55f, 0.85f);
            MakeButton("apprenticeRow", "", new Vector2(0f, lowest - 90f), new Vector2(680f, 82f), HireApprentice, false, blue, false, card);
            StyleUpgradeRow("apprenticeRow", 2, blue);
            if (labels.ContainsKey("upgradeHint")) labels["upgradeHint"].rectTransform.anchoredPosition = new Vector2(0f, lowest - 168f);
            RefreshApprenticeRow();
        }

        private void RefreshApprenticeRow()
        {
            if (!labels.ContainsKey("apprenticeRow") || shops == null || save.apprentices == null) return;
            bool workshop = selectedResaleStore < 0 && selectedShop >= 0 && selectedShop < shops.Length;
            if (buttons["apprenticeRow"].gameObject.activeSelf != workshop) buttons["apprenticeRow"].gameObject.SetActive(workshop);
            if (!workshop) return;
            bool hired = save.apprentices[selectedShop];
            long price = UstaRules.ApprenticePrice(selectedShop, save.cityIndex);
            labels["apprenticeRow"].text = hired ? UT("apprenticeOn") + "\n" + UT("apprenticeOnHint")
                : UT("apprenticeRow") + "  " + price.ToString("N0") + " " + T("coins") + "\n" + UT("apprenticeHint");
            buttons["apprenticeRow"].interactable = !hired && shops[selectedShop].state.unlocked && save.coins >= price;
        }

        private void HireApprentice()
        {
            int shop = selectedShop;
            if (shop < 0 || shop >= shops.Length || save.apprentices[shop] || !shops[shop].state.unlocked) return;
            if (!Spend(UstaRules.ApprenticePrice(shop, save.cityIndex))) return;
            save.apprentices[shop] = true;
            SpawnApprentice(shop);
            Celebrate();
            PlaySound(purchaseSound);
            Notice(UT("apprenticeHired"));
            Save();
            RefreshAll();
        }
    }
}
