using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // v26 Usta modu (arcade idle): inside a workshop the player walks their own technician with a joystick.
    //  • Parts rack (front right): walk past it to pick up boxes of spare parts.
    //  • Benches: walk past a bench to drop boxes; every repair uses one, an empty bench repairs at 45 %.
    //  • Standing next to a bench doubles its repair speed (usta yardımı).
    //  • Cash pad: earnings stack up as coins; walk over it to collect them.
    //  • Apprentice (Çırak): hired in Yönet, carries parts from the rack to the benches by himself.
    public sealed partial class RepairTownGame
    {
        private static readonly Color Cardboard = new Color(0.80f, 0.60f, 0.38f);
        private static readonly Color CardboardTape = new Color(0.93f, 0.82f, 0.55f);

        private sealed class Apprentice
        {
            public int shop;
            public GameObject body;
            public Animator animator;
            public Vector3 position;
            public readonly List<GameObject> boxes = new List<GameObject>();
            public readonly List<Vector3> route = new List<Vector3>();
            public int targetBench = -1;
            public float wait;
        }

        private GameObject usta;
        private Animator ustaAnimator;
        private Vector3 ustaPosition;
        private int ustaShop = -1;
        private int ustaHelpBench = -1;
        private Vector2 stickVector;
        private RectTransform stickBase, stickKnob;
        private readonly List<GameObject> ustaBoxes = new List<GameObject>();
        private float ustaActionClock;
        private float pipClock;
        private float lastNoPartsNotice = -100f;
        private GameObject[] racks, rackRings, cashPads;
        private Transform[] coinPiles;
        private GameObject[,][] benchPips;
        private GameObject[,] benchWarnings;
        private readonly List<Apprentice> apprentices = new List<Apprentice>();
        private bool ustaBuilt;

        private string UT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "rack": return tr ? "PARÇA" : "PARTS";
                case "hint": return tr ? "Şehri sürükleyerek gez. Parça rafına dokunup tezgâhları doldur; ustayı sürüklersen ona da yardım edebilirsin."
                                       : "Drag to explore. Tap the parts rack to stock benches; drag your technician to help directly.";
                case "noParts": return tr ? "Parça azaldı! Rafa dokunup tezgâhları doldur ya da çırak al." : "Parts are low! Tap the rack to restock or hire an apprentice.";
                case "full": return tr ? "Kucağın dolu" : "Hands full";
                case "help": return tr ? "Usta yardımı ×2" : "Master's touch ×2";
                case "apprenticeRow": return tr ? "Çırak al" : "Hire an apprentice";
                case "apprenticeHint": return tr ? "Parçaları tezgâha taşır" : "Stocks the workbenches";
                case "apprenticeOn": return tr ? "Çırak çalışıyor" : "Apprentice at work";
                case "apprenticeOnHint": return tr ? "Tezgâhlar parçasız kalmaz" : "Benches never run out of parts";
                case "apprenticeHired": return tr ? "Çırak işe başladı!" : "Your apprentice started work!";
                default: return T(key);
            }
        }

        private static Vector3 RackPoint(ShopRuntime shop) { return shop.center + new Vector3(3.45f, 0.06f, -3.3f); }
        private static Vector3 CashPoint(ShopRuntime shop) { return shop.center + new Vector3(3.45f, 0.06f, -5.0f); }
        private static Vector3 BenchFront(ShopRuntime shop, int bench) { return shop.stations[bench].position + new Vector3(0f, 0f, -1.15f); }

        // ================= build =================

        private void BuildUsta()
        {
            UstaRules.Normalize(save);
            racks = new GameObject[shops.Length];
            rackRings = new GameObject[shops.Length];
            cashPads = new GameObject[shops.Length];
            coinPiles = new Transform[shops.Length];
            benchPips = new GameObject[shops.Length, UstaRules.MaxBenches][];
            benchWarnings = new GameObject[shops.Length, UstaRules.MaxBenches];
            foreach (ShopRuntime shop in shops)
            {
                BuildRack(shop);
                BuildCashPad(shop);
                for (int bench = 0; bench < shop.stations.Count && bench < UstaRules.MaxBenches; bench++) BuildBenchPips(shop, bench);
            }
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
            GameObject signObject = new GameObject("Rack sign", typeof(TextMesh));
            signObject.transform.SetParent(root.transform, false);
            signObject.transform.position = p + new Vector3(0f, 1.62f, 0.3f);
            signObject.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            TextMesh sign = signObject.GetComponent<TextMesh>();
            sign.text = UT("rack"); sign.anchor = TextAnchor.MiddleCenter; sign.alignment = TextAlignment.Center;
            sign.font = headlineFont; sign.fontSize = 60; sign.characterSize = 0.05f; sign.color = new Color(1f, 0.85f, 0.35f);
            if (headlineFont != null) signObject.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
            GameObject ring = Cylinder("Rack pickup ring", p + new Vector3(0f, 0.02f, -0.75f), new Vector3(1.3f, 0.01f, 1.0f), new Color(0.35f, 0.85f, 0.60f), root.transform);
            rackRings[shop.index] = ring;
            racks[shop.index] = root;
        }

        private void BuildCashPad(ShopRuntime shop)
        {
            Vector3 p = CashPoint(shop);
            GameObject root = new GameObject("Usta cash pad");
            root.transform.SetParent(shop.building.transform, false);
            root.transform.position = p;
            Cylinder("Cash pad rim", p + new Vector3(0f, 0.02f, 0f), new Vector3(1.3f, 0.02f, 1.3f), new Color(0.98f, 0.70f, 0.20f), root.transform);
            Cylinder("Cash pad", p + new Vector3(0f, 0.03f, 0f), new Vector3(1.1f, 0.02f, 1.1f), new Color(0.99f, 0.93f, 0.70f), root.transform);
            Transform pile = new GameObject("Coin pile").transform;
            pile.SetParent(root.transform, false);
            pile.position = p;
            for (int i = 0; i < 10; i++)
            {
                float a = i * 2.4f;
                Vector3 c = p + new Vector3(Mathf.Cos(a) * (i < 4 ? 0.12f : 0.26f), 0.08f + (i % 4) * 0.07f, Mathf.Sin(a) * (i < 4 ? 0.12f : 0.26f));
                Cylinder("Coin", c, new Vector3(0.3f, 0.035f, 0.3f), new Color(1f, 0.78f, 0.22f), pile).SetActive(false);
            }
            coinPiles[shop.index] = pile;
            cashPads[shop.index] = root;
        }

        private void BuildBenchPips(ShopRuntime shop, int bench)
        {
            Vector3 p = shop.stations[bench].position;
            GameObject[] pips = new GameObject[UstaRules.MaxParts];
            Transform root = new GameObject("Usta bench parts").transform;
            root.SetParent(shop.stations[bench].progressTrack != null ? shop.stations[bench].progressTrack.transform.parent : shop.building.transform, false);
            for (int k = 0; k < pips.Length; k++)
                pips[k] = SoftCube("Bench part pip", p + new Vector3(-0.39f + k * 0.26f, 2.02f, 0f), new Vector3(0.2f, 0.15f, 0.17f), Cardboard, root);
            GameObject warn = new GameObject("Bench no parts");
            warn.transform.SetParent(root, false);
            warn.transform.position = p + new Vector3(0f, 2.55f, 0f);
            SoftCube("No parts badge", warn.transform.position, new Vector3(0.5f, 0.5f, 0.1f), new Color(0.92f, 0.25f, 0.25f), warn.transform);
            GameObject mark = new GameObject("No parts mark", typeof(TextMesh));
            mark.transform.SetParent(warn.transform, false);
            mark.transform.position = warn.transform.position + new Vector3(0f, 0f, -0.07f);
            mark.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            TextMesh text = mark.GetComponent<TextMesh>();
            text.text = "!"; text.anchor = TextAnchor.MiddleCenter; text.font = headlineFont; text.fontSize = 80; text.characterSize = 0.06f; text.color = Color.white;
            if (headlineFont != null) mark.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
            warn.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            warn.SetActive(false);
            benchPips[shop.index, bench] = pips;
            benchWarnings[shop.index, bench] = warn;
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
            if (ustaShop < 0 || usta == null || !usta.activeSelf || AnyPanelOpen() || CustomizePanelOpen()) return false;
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

        private readonly float[] lastRackTap = { -100f, -100f, -100f, -100f };

        private bool TryTapPartsRack(ShopRuntime shop, Vector3 point)
        {
            if (!cameraController.ZoomedIn || !shop.state.unlocked || ShopUnderConstruction(shop.index)) return false;
            if (Flat(point, RackPoint(shop) + new Vector3(0f, 0f, -0.45f)) > 1.65f) return false;
            if (Time.unscaledTime - lastRackTap[shop.index] < 1.5f) return true;
            lastRackTap[shop.index] = Time.unscaledTime;
            int delivered = 0;
            for (int bench = 0; bench < shop.state.stations && bench < UstaRules.MaxBenches; bench++)
            {
                bool filled = false;
                while (UstaRules.AddPart(save, shop.index, bench))
                {
                    delivered++;
                    filled = true;
                }
                if (!filled) continue;
                GameObject box = PartBox(RackPoint(shop) + Vector3.up * 1.2f, shop.building.transform);
                StartCoroutine(FlyBox(box, shop.stations[bench].position + Vector3.up * 1.95f));
            }
            if (delivered > 0)
            {
                MarkSaveDirty();
                pipClock = 0f;
                PlaySound(purchaseSound);
                Haptics.Tap();
                Notice(save.language == "tr" ? "Parçalar tezgâhlara gönderildi" : "Parts sent to workbenches");
            }
            else Notice(save.language == "tr" ? "Tezgâhların parçası dolu" : "Workbenches are stocked");
            return true;
        }

        // ================= tick =================

        private int UstaTargetShop()
        {
            if (cameraController == null || !cameraController.ZoomedIn || selectedResaleStore >= 0) return -1;
            if (selectedShop < 0 || selectedShop >= shops.Length || !shops[selectedShop].state.unlocked || ShopUnderConstruction(selectedShop)) return -1;
            if (photoMode || renderMode) return -1;
            return selectedShop;
        }

        private void TickUsta(float dt)
        {
            if (!ustaBuilt || shops == null) return;
            int target = UstaTargetShop();
            if (target != ustaShop) EnterUstaShop(target);
            if (ustaShop >= 0) MoveUsta(dt);
            for (int i = apprentices.Count - 1; i >= 0; i--) TickApprentice(apprentices[i], dt);
            pipClock -= dt;
            if (pipClock <= 0f) { pipClock = 0.25f; RefreshBenchPips(); RefreshCoinPiles(); }
            if (rackRings != null && ustaShop >= 0 && rackRings[ustaShop] != null)
                rackRings[ustaShop].transform.localScale = new Vector3(1.3f, 0.01f, 1.0f) * (1f + (!save.ustaHintShown ? 0.12f * Mathf.Sin(Time.time * 6f) : 0f));
            TickUstaGuide();
            TickPurchasePads(dt);
            TickCombo(dt);
        }

        private void EnterUstaShop(int shop)
        {
            ustaShop = shop;
            ustaHelpBench = -1;
            stickVector = Vector2.zero;
            ClearCarried(ustaBoxes);
            if (shop < 0) { usta.SetActive(false); return; }
            ustaPosition = shops[shop].center + new Vector3(1.6f, 0.15f, -2.8f);
            usta.transform.position = ustaPosition;
            usta.transform.rotation = Quaternion.LookRotation(Vector3.back);
            usta.SetActive(true);
            if (!save.ustaHintShown) Notice(UT("hint"));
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
            for (int i = 0; i < ustaBoxes.Count; i++)
                if (ustaBoxes[i] != null) ustaBoxes[i].transform.localRotation = Quaternion.Euler(0f, (i % 2) * 8f - 4f + Mathf.Sin(Time.time * 6f - i * 0.4f) * 6f, 0f);

            ustaActionClock -= dt;
            if (ustaActionClock > 0f) return;
            int capacity = UstaRules.CarryCapacity(OpenWorkshops()) + 2 * shop.state.rackLevel;
            if (Flat(ustaPosition, RackPoint(shop)) < 1.45f && ustaBoxes.Count < capacity)
            {
                ustaBoxes.Add(PartBox(usta.transform.position, usta.transform));
                StackBoxes(usta.transform, ustaBoxes);
                ustaActionClock = 0.14f;
                if (soundSource != null) soundSource.pitch = 1f + 0.045f * ustaBoxes.Count;
                PlaySound(rewardSound);
                if (soundSource != null) soundSource.pitch = 1f;
                Haptics.Tap();
                if (!save.ustaHintShown) { save.ustaHintShown = true; MarkSaveDirty(); }
                return;
            }
            if (ustaHelpBench >= 0 && ustaBoxes.Count > 0 && save.benchParts[UstaRules.Slot(shop.index, ustaHelpBench)] < UstaRules.MaxParts)
            {
                GameObject box = ustaBoxes[ustaBoxes.Count - 1];
                ustaBoxes.RemoveAt(ustaBoxes.Count - 1);
                StartCoroutine(FlyBox(box, shop.stations[ustaHelpBench].position + new Vector3(0f, 1.95f, 0f)));
                UstaRules.AddPart(save, shop.index, ustaHelpBench);
                RecordCombo(ComboAction.Box);
                MarkSaveDirty();
                pipClock = 0f;
                ustaActionClock = 0.14f;
                PlaySound(purchaseSound);
                return;
            }
            EnsureTillArrays();
            if (Flat(ustaPosition, CashPoint(shop)) < 1.2f && save.tills[shop.index] > 0)
            {
                CollectTill(shop.index);
                RecordCombo(ComboAction.Till);
                ustaActionClock = 0.5f;
            }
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

        private int OpenWorkshops()
        {
            int open = 0;
            foreach (ShopRuntime shop in shops) if (shop.state.unlocked) open++;
            return open;
        }

        private static void StackBoxes(Transform carrier, List<GameObject> boxes)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                boxes[i].transform.SetParent(carrier, false);
                boxes[i].transform.localPosition = new Vector3(0f, 1.0f + i * 0.27f, 0.42f);
                boxes[i].transform.localRotation = Quaternion.Euler(0f, (i % 2) * 8f - 4f, 0f);
            }
        }

        private static void ClearCarried(List<GameObject> boxes)
        {
            foreach (GameObject box in boxes) if (box != null) Destroy(box);
            boxes.Clear();
        }

        private IEnumerator FlyBox(GameObject box, Vector3 to)
        {
            if (box == null) yield break;
            box.transform.SetParent(null, true);
            Vector3 from = box.transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.28f)
            {
                if (box == null) yield break;
                box.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.6f;
                box.transform.localScale = Vector3.one * (1f - 0.5f * t);
                yield return null;
            }
            if (box != null) Destroy(box);
        }

        private void RefreshBenchPips()
        {
            if (benchPips == null) return;
            for (int s = 0; s < shops.Length; s++)
            {
                ShopRuntime shop = shops[s];
                for (int b = 0; b < UstaRules.MaxBenches; b++)
                {
                    GameObject[] pips = benchPips[s, b];
                    if (pips == null) continue;
                    bool active = shop.state.unlocked && b < shop.state.stations && !ShopUnderConstruction(s);
                    int parts = save.benchParts[UstaRules.Slot(s, b)];
                    for (int k = 0; k < pips.Length; k++)
                    {
                        bool show = active && k < parts;
                        if (pips[k].activeSelf != show) pips[k].SetActive(show);
                    }
                    GameObject warn = benchWarnings[s, b];
                    bool empty = active && parts == 0;
                    if (warn.activeSelf != empty) warn.SetActive(empty);
                    if (empty) warn.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 7f));
                }
            }
        }

        private void RefreshCoinPiles()
        {
            if (coinPiles == null) return;
            EnsureTillArrays();
            for (int s = 0; s < shops.Length; s++)
            {
                bool visible = shops[s].state.unlocked && !save.managers[s] && !ShopUnderConstruction(s);
                if (cashPads[s].activeSelf != visible) cashPads[s].SetActive(visible);
                if (!visible) continue;
                long capacity = System.Math.Max(1, tillCapacity[s]);
                int coins = save.tills[s] <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(10f * save.tills[s] / capacity), 1, 10);
                Transform pile = coinPiles[s];
                for (int i = 0; i < pile.childCount; i++)
                {
                    bool show = i < coins;
                    GameObject coin = pile.GetChild(i).gameObject;
                    if (coin.activeSelf != show) coin.SetActive(show);
                }
            }
        }

        // ================= benches =================

        private float BenchFactor(ShopRuntime shop, int bench)
        {
            if (save.benchParts == null || bench >= UstaRules.MaxBenches) return 1f;
            bool helping = shop.index == ustaShop && bench == ustaHelpBench && stickVector.sqrMagnitude < 100f;
            return UstaRules.RepairFactor(save.benchParts[UstaRules.Slot(shop.index, bench)], helping);
        }

        private void OnBenchRepairDone(ShopRuntime shop, int bench)
        {
            if (shop.index == ustaShop && bench == ustaHelpBench && stickVector.sqrMagnitude < 100f) RecordCombo(ComboAction.Repair);
            if (save.benchParts == null || bench >= UstaRules.MaxBenches) return;
            UstaRules.UsePart(save, shop.index, bench);
            pipClock = 0f;
            if (save.benchParts[UstaRules.Slot(shop.index, bench)] == 0 && !save.apprentices[shop.index] && Time.time - lastNoPartsNotice > 45f && shop.index == ustaShop)
            {
                lastNoPartsNotice = Time.time;
                Notice(UT("noParts"));
            }
        }

        // ================= apprentices =================

        private void SpawnApprentice(int shop)
        {
            foreach (Apprentice existing in apprentices) if (existing.shop == shop) return;
            Apprentice a = new Apprentice { shop = shop };
            a.position = RackPoint(shops[shop]) + new Vector3(-0.2f, 0.09f, -1.0f);
            a.body = CreatePerson("Repair worker", a.position, new Color(0.35f, 0.65f, 0.95f), shops[shop].building.transform, out _, out _, out _, out _, 1);
            a.body.name = "Apprentice";
            a.animator = a.body.GetComponentInChildren<Animator>();
            Sphere("Apprentice cap", a.body.transform.position + new Vector3(0f, 1.86f, 0f), new Vector3(0.42f, 0.16f, 0.42f), new Color(0.35f, 0.65f, 0.95f), a.body.transform);
            apprentices.Add(a);
        }

        private int NeediestBench(ShopRuntime shop)
        {
            int best = -1, fewest = UstaRules.MaxParts - 1;
            for (int b = 0; b < shop.state.stations && b < UstaRules.MaxBenches; b++)
            {
                int parts = save.benchParts[UstaRules.Slot(shop.index, b)];
                if (parts <= fewest) { fewest = parts; best = b; }
            }
            return best;
        }

        private void TickApprentice(Apprentice a, float dt)
        {
            if (a.body == null) return;
            ShopRuntime shop = shops[a.shop];
            if (a.wait > 0f) { a.wait -= dt; SetAnimation(a.animator, "Idle"); return; }
            if (a.route.Count > 0)
            {
                Vector3 next = a.route[0];
                Vector3 step = next - a.position; step.y = 0f;
                float move = UstaRules.ApprenticeSpeed * dt;
                if (step.magnitude <= move) { a.position = new Vector3(next.x, a.position.y, next.z); a.route.RemoveAt(0); }
                else
                {
                    a.position += step.normalized * move;
                    a.body.transform.rotation = Quaternion.Slerp(a.body.transform.rotation, Quaternion.LookRotation(step), Mathf.Min(1f, dt * 10f));
                }
                a.body.transform.position = a.position;
                SetAnimation(a.animator, "Walk");
                return;
            }
            Vector3 aisle = shop.center + new Vector3(0f, 0f, -2.0f);
            if (a.targetBench < 0)
            {
                // At the rack: load up, then head for the bench with the fewest parts.
                int bench = NeediestBench(shop);
                if (bench < 0) { a.wait = 1.2f; return; }
                while (a.boxes.Count < UstaRules.ApprenticeCapacity) a.boxes.Add(PartBox(a.body.transform.position, a.body.transform));
                StackBoxes(a.body.transform, a.boxes);
                a.targetBench = bench;
                Vector3 front = BenchFront(shop, bench);
                a.route.Add(new Vector3(a.position.x, a.position.y, aisle.z));
                a.route.Add(new Vector3(front.x, a.position.y, aisle.z));
                a.route.Add(new Vector3(front.x, a.position.y, front.z));
                a.wait = 0.4f;
                return;
            }
            // At a bench: drop boxes until it is full, then go back to the rack.
            while (a.boxes.Count > 0 && UstaRules.AddPart(save, shop.index, a.targetBench))
            {
                GameObject box = a.boxes[a.boxes.Count - 1];
                a.boxes.RemoveAt(a.boxes.Count - 1);
                StartCoroutine(FlyBox(box, shop.stations[a.targetBench].position + new Vector3(0f, 1.95f, 0f)));
            }
            ClearCarried(a.boxes);
            MarkSaveDirty();
            pipClock = 0f;
            a.targetBench = -1;
            Vector3 rack = RackPoint(shop) + new Vector3(-0.2f, 0.09f, -1.0f);
            a.route.Add(new Vector3(a.position.x, a.position.y, aisle.z));
            a.route.Add(new Vector3(rack.x, a.position.y, aisle.z));
            a.route.Add(new Vector3(rack.x, a.position.y, rack.z));
            a.wait = 0.5f;
        }

        // ================= Yönet row =================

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
            labels["apprenticeRow"].text = hired ? UT("apprenticeOn") + "  ✓\n" + UT("apprenticeOnHint")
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
