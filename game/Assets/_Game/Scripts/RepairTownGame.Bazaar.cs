using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // V43-C Açık Çarşı: the park strip behind the back lane becomes a food court the player lays out.
    // Rules live in BazaarRules; this file draws the props, runs the edit mode and walks the tea drinkers.
    public sealed partial class RepairTownGame
    {
        private enum BazaarTool { Look, Place, Path, Erase }

        private sealed class BazaarVisitor
        {
            public Transform root;
            public Animator animator;
            public List<Vector3> route = new List<Vector3>();
            public int leg;
            public int phase; // 0 to stall, 1 queued, 2 served, 3 to table, 4 sitting, 5 leaving
            public float timer;
            public float age;
            public int tableId;
            public int seat;
        }

        private static readonly string[] BazaarPrefabs = { "TeaStall", "TableSet", "Bench", "Tree", "Flowers", "Planter", "Lamp" };
        private static readonly float[] BazaarLampX = { -18f, -4f, 10f, 24f };
        private const float BazaarWalkSpeed = 1.7f;

        private BazaarGrid bazaarGrid;
        private Transform bazaarRoot, bazaarGridRoot, bazaarVisitorRoot;
        private readonly Dictionary<int, GameObject> bazaarModels = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> bazaarTiles = new Dictionary<int, GameObject>();
        private readonly GameObject[] bazaarSigns = new GameObject[BazaarGrid.ParcelCount];
        private readonly List<Transform> bazaarDressing = new List<Transform>();
        private readonly List<BazaarVisitor> bazaarVisitors = new List<BazaarVisitor>();
        private readonly List<BazaarVisitor> bazaarQueue = new List<BazaarVisitor>();
        private Material bazaarGhostMaterial;
        private bool bazaarEditing, bazaarTestMode;
        private BazaarTool bazaarTool;
        private BazaarKind bazaarPlaceKind;
        private int bazaarMovingId, bazaarSelectedId, bazaarParcelOffer = -1, bazaarLastPaint = -1;
        private GameObject bazaarGhost;
        private Vector2Int bazaarGhostCell;
        private PlaceResult bazaarGhostResult;
        private Vector2 bazaarPressScreen;
        private bool bazaarStickGhost, bazaarStickPaint, bazaarStickMoved;
        private Func<Vector2, bool> bazaarSavedStickBegin;
        private Action<Vector2> bazaarSavedStickDrag;
        private Action bazaarSavedStickEnd;
        private RectTransform bazaarHud;
        private Text bazaarTitle, bazaarGold, bazaarHint, bazaarCardTitle, bazaarCardText;
        private GameObject bazaarCatalog, bazaarConfirm, bazaarCard, bazaarIdle;
        private CanvasGroup bazaarSafeGroup;
        private float bazaarSpawnClock, bazaarServeClock;
        private int bazaarPendingVisitors;
        private bool[] bazaarReach;
        private string bazaarHintText = "";
        private float bazaarHintUntil;

        private float BazaarArrivalFactor() => bazaarGrid == null ? 1f : (float)BazaarRules.ArrivalFactor(save.bazaar);

        private void BuildBazaar()
        {
            if (save.bazaar == null) save.bazaar = new BazaarSave();
            BazaarRules.Normalize(save.bazaar);
            bazaarGrid = BazaarGrid.Default();
            foreach (float x in BazaarLampX) bazaarGrid.Block(BazaarGrid.ToCellX(x), BazaarGrid.ToCellY(ParkWalkZ + 0.85f));
            if (smokeMode) return;
            bazaarRoot = new GameObject("Open bazaar").transform;
            bazaarVisitorRoot = new GameObject("Bazaar visitors").transform;
            bazaarGhostMaterial = Resources.Load<Material>("BazaarArt/Materials/Ghost");
            GameObject dressing = GameObject.Find("Neighbourhood dressing");
            if (dressing != null)
                foreach (Transform child in dressing.transform)
                {
                    int x = BazaarGrid.ToCellX(child.position.x), y = BazaarGrid.ToCellY(child.position.z);
                    if (BazaarGrid.Inside(x, y)) bazaarDressing.Add(child);
                }
            RebuildBazaarWorld();
            BuildBazaarHud();
        }

        // ================= world =================

        private static Vector3 BazaarCellWorld(int x, int y) => new Vector3(BazaarGrid.CellX(x), 0f, BazaarGrid.CellZ(y));

        private static Vector3 BazaarFootprintCenter(BazaarKind kind, int x, int y)
        {
            BazaarItem item = BazaarRules.Item(kind);
            return BazaarCellWorld(x, y) + new Vector3((item.width - 1) * 0.5f, 0f, (item.depth - 1) * 0.5f);
        }

        private GameObject BazaarModel(BazaarKind kind, Vector3 position, Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>("BazaarArt/" + BazaarPrefabs[(int)kind]);
            if (prefab == null) return new GameObject("Missing bazaar art " + kind);
            GameObject model = Instantiate(prefab, position, Quaternion.identity, parent);
            AdaptImportedMaterials(model);
            return model;
        }

        private void RebuildBazaarWorld()
        {
            if (bazaarRoot == null) return;
            foreach (GameObject model in bazaarModels.Values) if (model != null) Destroy(model);
            foreach (GameObject tile in bazaarTiles.Values) if (tile != null) Destroy(tile);
            bazaarModels.Clear();
            bazaarTiles.Clear();
            GameObject tilePrefab = Resources.Load<GameObject>("BazaarArt/PathTile");
            foreach (int cell in save.bazaar.pathCells)
            {
                int x = cell % BazaarGrid.Width, y = cell / BazaarGrid.Width;
                if (tilePrefab != null) bazaarTiles[cell] = Instantiate(tilePrefab, BazaarCellWorld(x, y), Quaternion.identity, bazaarRoot);
            }
            foreach (PlacedBuilding building in save.bazaar.buildings)
                bazaarModels[building.id] = BazaarModel((BazaarKind)building.type, BazaarFootprintCenter((BazaarKind)building.type, building.x, building.y), bazaarRoot);
            bool bazaarOpen = FeatureEnabled(Feature.Bazaar);
            GameObject signPrefab = Resources.Load<GameObject>("BazaarArt/ForSaleSign");
            for (int parcel = 0; parcel < BazaarGrid.ParcelCount; parcel++)
            {
                bool forSale = bazaarOpen && BazaarRules.ParcelForSale(save.bazaar, parcel);
                if (forSale && bazaarSigns[parcel] == null && signPrefab != null)
                    bazaarSigns[parcel] = Instantiate(signPrefab, BazaarCellWorld(parcel * BazaarGrid.ParcelWidth + 4, 4), Quaternion.Euler(0f, 180f, 0f), bazaarRoot);
                if (bazaarSigns[parcel] != null) bazaarSigns[parcel].SetActive(forSale);
            }
            // Park trees and shrubs make room once a parcel belongs to the bazaar.
            foreach (Transform item in bazaarDressing)
                if (item != null) item.gameObject.SetActive(!BazaarRules.CellOpen(save.bazaar, BazaarGrid.ToCellX(item.position.x)) || !bazaarOpen);
            bazaarReach = BazaarRules.ReachableFromGates(bazaarGrid, save.bazaar);
            if (bazaarEditing) ShowBazaarGrid(true);
        }

        private void ShowBazaarGrid(bool visible)
        {
            if (bazaarGridRoot != null) Destroy(bazaarGridRoot.gameObject);
            bazaarGridRoot = null;
            if (!visible || bazaarRoot == null) return;
            bazaarGridRoot = new GameObject("Bazaar grid").transform;
            bazaarGridRoot.SetParent(bazaarRoot, false);
            GameObject cellPrefab = Resources.Load<GameObject>("BazaarArt/GridCell");
            if (cellPrefab == null) return;
            for (int y = 0; y < BazaarGrid.Height; y++)
            for (int x = 0; x < BazaarGrid.Width; x++)
                if (BazaarRules.CanPaintPath(bazaarGrid, save.bazaar, x, y))
                    Instantiate(cellPrefab, BazaarCellWorld(x, y), Quaternion.identity, bazaarGridRoot);
        }

        private bool BazaarGroundCell(Vector2 screen, out int x, out int y)
        {
            x = y = -1;
            Ray ray = gameCamera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            x = BazaarGrid.ToCellX(point.x);
            y = BazaarGrid.ToCellY(point.z);
            return BazaarGrid.Inside(x, y);
        }

        // ================= HUD =================

        private void BuildBazaarHud()
        {
            Button entry = MakeButton("bazaarHud", "", Vector2.zero, new Vector2(220f, 66f), () => EnterBazaarEdit(), false, new Color(0.86f, 0.55f, 0.13f));
            RectTransform entryRect = entry.GetComponent<RectTransform>();
            entryRect.anchorMin = entryRect.anchorMax = entryRect.pivot = new Vector2(1f, 0f);
            entryRect.anchoredPosition = new Vector2(-20f, 110f);
            labels["bazaarHud"].fontSize = 24;
            labels["bazaarHud"].resizeTextMaxSize = 24;
            entry.gameObject.SetActive(false);

            bazaarSafeGroup = safeRoot.gameObject.GetComponent<CanvasGroup>();
            if (bazaarSafeGroup == null) bazaarSafeGroup = safeRoot.gameObject.AddComponent<CanvasGroup>();
            GameObject hud = new GameObject("Bazaar HUD", typeof(RectTransform));
            bazaarHud = hud.GetComponent<RectTransform>();
            bazaarHud.SetParent(canvas.transform, false);
            bazaarHud.anchorMin = Vector2.zero;
            bazaarHud.anchorMax = Vector2.one;
            bazaarHud.offsetMin = bazaarHud.offsetMax = Vector2.zero;

            RectTransform banner = UiPart("Bazaar banner", bazaarHud, Vector2.zero, new Vector2(0f, 150f), RoundedUiSprite(), new Color(0.10f, 0.18f, 0.25f, 0.92f));
            banner.GetComponent<Image>().type = Image.Type.Sliced;
            banner.GetComponent<Image>().raycastTarget = true;
            banner.anchorMin = new Vector2(0f, 1f);
            banner.anchorMax = new Vector2(1f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            banner.offsetMin = new Vector2(16f, -166f);
            banner.offsetMax = new Vector2(-16f, -16f);
            bazaarTitle = UiText("Bazaar title", banner, new Vector2(-150f, 34f), new Vector2(520f, 56f), 36, Color.white);
            bazaarTitle.alignment = TextAnchor.MiddleLeft;
            bazaarGold = UiText("Bazaar gold", banner, new Vector2(250f, 34f), new Vector2(320f, 56f), 32, Gold);
            bazaarGold.alignment = TextAnchor.MiddleRight;
            bazaarHint = UiText("Bazaar hint", banner, new Vector2(0f, -30f), new Vector2(820f, 64f), 24, Cream);
            bazaarHint.resizeTextForBestFit = true;
            bazaarHint.resizeTextMinSize = 18;
            bazaarHint.resizeTextMaxSize = 24;

            RectTransform bar = UiPart("Bazaar toolbar", bazaarHud, Vector2.zero, new Vector2(0f, 128f), RoundedUiSprite(), new Color(0.10f, 0.18f, 0.25f, 0.92f));
            bar.GetComponent<Image>().type = Image.Type.Sliced;
            bar.GetComponent<Image>().raycastTarget = true;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = new Vector2(16f, 16f);
            bar.offsetMax = new Vector2(-16f, 144f);
            string[] tools = { "bzAdd", "bzPath", "bzErase", "bzDone" };
            Color[] colors = { Teal, new Color(0.78f, 0.62f, 0.38f), Coral, new Color(0.14f, 0.55f, 0.37f) };
            UnityEngine.Events.UnityAction[] actions =
            {
                () => SetBazaarTool(BazaarTool.Place), () => SetBazaarTool(BazaarTool.Path),
                () => SetBazaarTool(BazaarTool.Erase), ExitBazaarEdit
            };
            for (int i = 0; i < tools.Length; i++)
                MakeButton(tools[i], "", new Vector2(-315f + i * 210f, 0f), new Vector2(196f, 96f), actions[i], false, colors[i], false, bar);

            bazaarCatalog = ContextStrip("Bazaar catalog");
            for (int i = 0; i < BazaarRules.Catalog.Length; i++)
            {
                BazaarKind kind = (BazaarKind)i;
                MakeButton("bzItem" + i, "", new Vector2(-366f + i * 122f, 0f), new Vector2(116f, 132f), () => BeginBazaarPlacement(kind, 0), false, Color.white, false, bazaarCatalog.transform);
                Text label = labels["bzItem" + i];
                label.color = Navy;
                label.fontSize = 19;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 19;
            }
            bazaarConfirm = ContextStrip("Bazaar confirm");
            MakeButton("bzPlace", "", new Vector2(-170f, 0f), new Vector2(320f, 100f), ConfirmBazaarPlacement, false, new Color(0.14f, 0.55f, 0.37f), false, bazaarConfirm.transform);
            MakeButton("bzCancel", "", new Vector2(170f, 0f), new Vector2(320f, 100f), CancelBazaarPlacement, false, Coral, false, bazaarConfirm.transform);
            bazaarCard = ContextStrip("Bazaar card");
            bazaarCardTitle = UiText("Bazaar card title", bazaarCard.transform, new Vector2(-190f, 34f), new Vector2(460f, 50f), 28, Navy);
            bazaarCardTitle.alignment = TextAnchor.MiddleLeft;
            bazaarCardText = UiText("Bazaar card text", bazaarCard.transform, new Vector2(-190f, -30f), new Vector2(460f, 70f), 21, Road);
            bazaarCardText.alignment = TextAnchor.UpperLeft;
            bazaarCardText.GetComponent<Shadow>().enabled = false;
            bazaarCardTitle.GetComponent<Shadow>().enabled = false;
            MakeButton("bzCardMain", "", new Vector2(150f, 34f), new Vector2(250f, 62f), BazaarCardMain, false, new Color(0.14f, 0.55f, 0.37f), false, bazaarCard.transform);
            MakeButton("bzCardMove", "", new Vector2(85f, -36f), new Vector2(120f, 58f), () => BeginBazaarPlacement((BazaarKind)BazaarRules.Find(save.bazaar, bazaarSelectedId).type, bazaarSelectedId), false, Teal, false, bazaarCard.transform);
            MakeButton("bzCardRemove", "", new Vector2(215f, -36f), new Vector2(120f, 58f), RemoveSelectedBazaarBuilding, false, Coral, false, bazaarCard.transform);
            MakeButton("bzCardClose", "×", new Vector2(372f, 50f), new Vector2(56f, 56f), CloseBazaarCard, false, new Color(0.45f, 0.52f, 0.60f), false, bazaarCard.transform);
            bazaarIdle = ContextStrip("Bazaar idle");
            bazaarIdle.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            MakeButton("bzShops", "", new Vector2(0f, -20f), new Vector2(460f, 84f), () => { ExitBazaarEdit(); OpenLayout(); }, false, new Color(0.20f, 0.58f, 0.50f), false, bazaarIdle.transform);
            hud.SetActive(false);
        }

        private GameObject ContextStrip(string name)
        {
            RectTransform strip = UiPart(name, bazaarHud, Vector2.zero, new Vector2(868f, 156f), RoundedUiSprite(), new Color(0.98f, 0.95f, 0.88f, 0.97f));
            strip.GetComponent<Image>().type = Image.Type.Sliced;
            strip.GetComponent<Image>().raycastTarget = true;
            strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 0f);
            strip.pivot = new Vector2(0.5f, 0f);
            strip.anchoredPosition = new Vector2(0f, 158f);
            strip.gameObject.SetActive(false);
            return strip.gameObject;
        }

        private void RefreshBazaarButton()
        {
            if (!buttons.TryGetValue("bazaarHud", out Button entry)) return;
            bool show = bazaarGrid != null && bazaarRoot != null && FeatureEnabled(Feature.Bazaar) && !photoMode && !bazaarEditing;
            if (show && buttons.TryGetValue("adBoost", out Button boost))
            {
                RectTransform from = boost.GetComponent<RectTransform>(), to = entry.GetComponent<RectTransform>();
                to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax; to.pivot = from.pivot;
                to.anchoredPosition = from.anchoredPosition;
            }
            labels["bazaarHud"].text = save.language == "tr" ? "ÇARŞI" : "BAZAAR";
            SetVisible(entry.gameObject, show);
            if (show && bazaarSigns[0] == null && bazaarSigns[3] == null) RebuildBazaarWorld();
        }

        private void BazaarHint(string text, float seconds = 3f)
        {
            bazaarHintText = text;
            bazaarHintUntil = Time.unscaledTime + seconds;
        }

        private void RefreshBazaarHud()
        {
            if (!bazaarEditing) return;
            bool tr = save.language == "tr";
            bazaarTitle.text = tr ? "AÇIK ÇARŞI" : "OPEN BAZAAR";
            bazaarGold.text = save.coins.ToString("N0") + " " + T("coins");
            labels["bzAdd"].text = tr ? "Ekle" : "Add";
            labels["bzPath"].text = tr ? "Yol" : "Path";
            labels["bzErase"].text = tr ? "Sil" : "Erase";
            labels["bzDone"].text = tr ? "Bitti" : "Done";
            buttons["bzPath"].GetComponent<Image>().color = bazaarTool == BazaarTool.Path ? Gold : new Color(0.78f, 0.62f, 0.38f);
            buttons["bzErase"].GetComponent<Image>().color = bazaarTool == BazaarTool.Erase ? Gold : Coral;
            buttons["bzAdd"].GetComponent<Image>().color = bazaarTool == BazaarTool.Place ? Gold : Teal;
            labels["bzShops"].text = tr ? "Dükkânların yerini değiştir" : "Rearrange the workshops";
            labels["bzPlace"].text = tr ? "Yerleştir" : "Place";
            labels["bzCancel"].text = tr ? "Vazgeç" : "Cancel";
            for (int i = 0; i < BazaarRules.Catalog.Length; i++)
            {
                BazaarKind kind = (BazaarKind)i;
                BazaarItem item = BazaarRules.Catalog[i];
                bool full = BazaarRules.Count(save.bazaar, kind) >= item.maxCount;
                long price = BazaarRules.Price(kind, save.cityIndex);
                labels["bzItem" + i].text = BazaarItemName(kind) + "\n" + (full ? (tr ? "Kuruldu" : "Built") : price.ToString("N0"))
                    + (item.charm > 0 ? "\n+" + item.charm + (tr ? " cazibe" : " charm") : "");
                buttons["bzItem" + i].interactable = !full && save.coins >= price;
                buttons["bzItem" + i].GetComponent<Image>().color = i == 0 ? new Color(1f, 0.86f, 0.55f) : i == 1 ? new Color(0.98f, 0.90f, 0.72f) : new Color(0.84f, 0.93f, 0.84f);
            }
            bool placing = bazaarGhost != null;
            SetVisible(bazaarConfirm, placing);
            SetVisible(bazaarCatalog, !placing && bazaarTool == BazaarTool.Place);
            SetVisible(bazaarCard, !placing && (bazaarSelectedId > 0 || bazaarParcelOffer >= 0));
            SetVisible(bazaarIdle, !placing && bazaarTool == BazaarTool.Look && bazaarSelectedId == 0 && bazaarParcelOffer < 0);
            if (placing) buttons["bzPlace"].interactable = bazaarGhostResult == PlaceResult.Ok;
            if (bazaarCard.activeSelf) RefreshBazaarCard();
            bazaarHint.text = Time.unscaledTime < bazaarHintUntil ? bazaarHintText : BazaarToolHint();
        }

        private string BazaarToolHint()
        {
            bool tr = save.language == "tr";
            if (bazaarGhost != null)
                return bazaarGhostResult == PlaceResult.Ok ? (tr ? "Sürükle ya da bir kareye dokun, sonra Yerleştir." : "Drag it or tap a square, then Place.")
                    : BazaarProblem(bazaarGhostResult);
            switch (bazaarTool)
            {
                case BazaarTool.Path: return (tr ? "Parmağını sürükleyerek yol çiz · kare başı " : "Drag to lay paving · per tile ") + CityRules.ScaleCost(BazaarRules.PathPrice, save.cityIndex);
                case BazaarTool.Erase: return tr ? "Silmek için yola ya da süse dokun (yarısı iade)." : "Tap paving or a prop to remove it (half refunded).";
                case BazaarTool.Place: return tr ? "Bir şey seç: çay ocağı, masa ya da süs." : "Pick something: tea stall, table or decor.";
            }
            PlacedBuilding stall = FirstBazaar(BazaarKind.TeaStall);
            if (stall != null && !BazaarRules.Connected(bazaarGrid, save.bazaar, stall, bazaarReach))
                return tr ? "Çay ocağına giden yol yok: önüne yol çiz." : "No path reaches the tea stall: lay paving in front.";
            int charm = BazaarRules.Charm(save.bazaar);
            return tr ? "Bir şeye dokun ya da sürükleyip taşı · cazibe +" + Mathf.Min(30, charm) + "% müşteri"
                : "Tap something or drag to move it · charm +" + Mathf.Min(30, charm) + "% customers";
        }

        private string BazaarProblem(PlaceResult result)
        {
            bool tr = save.language == "tr";
            switch (result)
            {
                case PlaceResult.NeedsPath: return bazaarPlaceKind == BazaarKind.TeaStall
                    ? (tr ? "Çay ocağının önü yola bakmalı." : "The stall's front must face a path.")
                    : (tr ? "Masanın yanında yol olmalı." : "A table needs a path beside it.");
                case PlaceResult.Locked: return tr ? "Bu arsa henüz senin değil." : "You don't own this parcel yet.";
                case PlaceResult.Occupied: return tr ? "Burada başka bir şey var." : "Something is already here.";
                case PlaceResult.NoGold: return tr ? "Altın yetmiyor." : "Not enough gold.";
                case PlaceResult.MaxCount: return tr ? "Bundan daha fazla kuramazsın." : "You can't build more of these.";
                default: return tr ? "Buraya kurulamaz." : "Can't build here.";
            }
        }

        private string BazaarItemName(BazaarKind kind)
        {
            bool tr = save.language == "tr";
            switch (kind)
            {
                case BazaarKind.TeaStall: return tr ? "Çay ocağı" : "Tea stall";
                case BazaarKind.Table: return tr ? "Masa" : "Table";
                case BazaarKind.Bench: return tr ? "Bank" : "Bench";
                case BazaarKind.Tree: return tr ? "Ağaç" : "Tree";
                case BazaarKind.Flowers: return tr ? "Çiçek" : "Flowers";
                case BazaarKind.Planter: return tr ? "Saksı" : "Planter";
                default: return tr ? "Fener" : "Lamp";
            }
        }

        private PlacedBuilding FirstBazaar(BazaarKind kind)
        {
            foreach (PlacedBuilding building in save.bazaar.buildings) if (building.type == (int)kind) return building;
            return null;
        }

        // ================= edit mode =================

        private void EnterBazaarEdit()
        {
            if (bazaarEditing || bazaarRoot == null || !FeatureEnabled(Feature.Bazaar)) return;
            bazaarEditing = true;
            bazaarTool = BazaarTool.Look;
            bazaarSelectedId = 0;
            bazaarParcelOffer = -1;
            bazaarSavedStickBegin = cameraController.StickBegin;
            bazaarSavedStickDrag = cameraController.StickDrag;
            bazaarSavedStickEnd = cameraController.StickEnd;
            cameraController.StickBegin = BazaarStickBegin;
            cameraController.StickDrag = BazaarStickDrag;
            cameraController.StickEnd = BazaarStickEnd;
            bazaarSafeGroup.alpha = 0f;
            bazaarSafeGroup.blocksRaycasts = false;
            bazaarHud.gameObject.SetActive(true);
            bazaarHud.SetAsLastSibling();
            PlacedBuilding stall = FirstBazaar(BazaarKind.TeaStall);
            cameraController.ZoomToShop(stall != null ? BazaarFootprintCenter(BazaarKind.TeaStall, stall.x, stall.y) : BazaarCellWorld(15, 5));
            ShowBazaarGrid(true);
            if (!save.bazaar.hintShown)
            {
                save.bazaar.hintShown = true;
                BazaarHint(save.language == "tr" ? "Burası senin çarşın: çay ocağı kur, masa koy, süsle. Süsler bütün dükkânlara müşteri çeker."
                    : "This is your bazaar: set up a tea stall, add tables, decorate. Decor brings customers to every shop.", 6f);
            }
            RefreshFeatureButtons();
            RefreshBazaarHud();
        }

        private void ExitBazaarEdit()
        {
            if (!bazaarEditing) return;
            CancelBazaarPlacement();
            bazaarEditing = false;
            cameraController.StickBegin = bazaarSavedStickBegin;
            cameraController.StickDrag = bazaarSavedStickDrag;
            cameraController.StickEnd = bazaarSavedStickEnd;
            bazaarSafeGroup.alpha = 1f;
            bazaarSafeGroup.blocksRaycasts = true;
            bazaarHud.gameObject.SetActive(false);
            ShowBazaarGrid(false);
            cameraController.ZoomOut();
            Save();
            RefreshFeatureButtons();
            RefreshAll();
        }

        private void SetBazaarTool(BazaarTool tool)
        {
            CancelBazaarPlacement();
            bazaarTool = bazaarTool == tool ? BazaarTool.Look : tool;
            bazaarSelectedId = 0;
            bazaarParcelOffer = -1;
            RefreshBazaarHud();
        }

        private void BeginBazaarPlacement(BazaarKind kind, int movingId)
        {
            CancelBazaarPlacement();
            bazaarPlaceKind = kind;
            bazaarMovingId = movingId;
            bazaarSelectedId = 0;
            bazaarParcelOffer = -1;
            bazaarTool = BazaarTool.Place;
            Vector2Int start;
            PlacedBuilding moving = movingId > 0 ? BazaarRules.Find(save.bazaar, movingId) : null;
            if (moving != null)
            {
                start = new Vector2Int(moving.x, moving.y);
                if (bazaarModels.TryGetValue(movingId, out GameObject real)) real.SetActive(false);
            }
            else start = BazaarSuggestedCell(kind, out _);
            bazaarGhost = BazaarModel(kind, BazaarFootprintCenter(kind, start.x, start.y), bazaarRoot);
            if (bazaarGhostMaterial != null)
                foreach (Renderer renderer in bazaarGhost.GetComponentsInChildren<Renderer>())
                {
                    Material[] materials = new Material[renderer.sharedMaterials.Length];
                    for (int i = 0; i < materials.Length; i++) materials[i] = bazaarGhostMaterial;
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            MoveBazaarGhost(start.x, start.y);
            RefreshBazaarHud();
        }

        private void MoveBazaarGhost(int x, int y)
        {
            if (bazaarGhost == null) return;
            BazaarItem item = BazaarRules.Item(bazaarPlaceKind);
            x = Mathf.Clamp(x, 0, BazaarGrid.Width - item.width);
            y = Mathf.Clamp(y, 0, BazaarGrid.Height - item.depth);
            bazaarGhostCell = new Vector2Int(x, y);
            bazaarGhost.transform.position = BazaarFootprintCenter(bazaarPlaceKind, x, y) + Vector3.up * 0.04f;
            bazaarGhostResult = BazaarRules.CanPlace(bazaarGrid, save.bazaar, bazaarPlaceKind, x, y, bazaarMovingId);
            if (bazaarGhostResult == PlaceResult.Ok && bazaarMovingId == 0 && save.coins < BazaarRules.Price(bazaarPlaceKind, save.cityIndex)) bazaarGhostResult = PlaceResult.NoGold;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", bazaarGhostResult == PlaceResult.Ok ? new Color(0.45f, 1f, 0.55f, 0.6f) : new Color(1f, 0.38f, 0.32f, 0.6f));
            foreach (Renderer renderer in bazaarGhost.GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(block);
            RefreshBazaarHud();
        }

        private void ConfirmBazaarPlacement()
        {
            if (bazaarGhost == null) return;
            bool tr = save.language == "tr";
            PlaceResult result;
            if (bazaarMovingId > 0) result = BazaarRules.Move(bazaarGrid, save.bazaar, bazaarMovingId, bazaarGhostCell.x, bazaarGhostCell.y);
            else result = BazaarRules.Place(bazaarGrid, save, bazaarPlaceKind, bazaarGhostCell.x, bazaarGhostCell.y, out _);
            if (result != PlaceResult.Ok) { BazaarHint(BazaarProblem(result)); return; }
            Vector3 at = bazaarGhost.transform.position;
            BazaarKind kind = bazaarPlaceKind;
            bool moved = bazaarMovingId > 0;
            CancelBazaarPlacement();
            AfterBazaarChange();
            PlaySound(purchaseSound);
            Haptics.Tap();
            Celebrate();
            if (!moved && kind == BazaarKind.TeaStall) BazaarHint(tr ? "Çay ocağı açıldı! Ziyaretçiler çaya gelecek." : "Tea stall open! Visitors will come for tea.", 4f);
            else if (!moved && kind == BazaarKind.Table) BazaarHint(tr ? "Masa hazır: çaycılar oturup keyif yapar." : "Table ready: tea drinkers sit down here.", 4f);
            bazaarTool = moved ? BazaarTool.Look : BazaarTool.Place;
            RefreshBazaarHud();
        }

        private void CancelBazaarPlacement()
        {
            if (bazaarGhost != null) Destroy(bazaarGhost);
            bazaarGhost = null;
            if (bazaarMovingId > 0 && bazaarModels.TryGetValue(bazaarMovingId, out GameObject real) && real != null) real.SetActive(true);
            bazaarMovingId = 0;
        }

        private void AfterBazaarChange()
        {
            RebuildBazaarWorld();
            SendBazaarVisitorsHome();
            MarkSaveDirty();
            RequestRefresh();
        }

        private void RemoveSelectedBazaarBuilding()
        {
            PlacedBuilding building = BazaarRules.Find(save.bazaar, bazaarSelectedId);
            if (building == null) return;
            long refund = BazaarRules.Refund(building, save.cityIndex);
            if (!BazaarRules.Remove(save, building.id)) return;
            bazaarSelectedId = 0;
            AfterBazaarChange();
            PlaySound(buttonSound);
            BazaarHint((save.language == "tr" ? "Kaldırıldı · +" : "Removed · +") + refund.ToString("N0") + " " + T("coins"));
            RefreshBazaarHud();
        }

        private void CloseBazaarCard()
        {
            bazaarSelectedId = 0;
            bazaarParcelOffer = -1;
            RefreshBazaarHud();
        }

        private void RefreshBazaarCard()
        {
            bool tr = save.language == "tr";
            Button main = buttons["bzCardMain"];
            if (bazaarParcelOffer >= 0)
            {
                long price = BazaarRules.ParcelPrice(save.bazaar, save.cityIndex);
                bazaarCardTitle.text = tr ? "Satılık arsa" : "Parcel for sale";
                bazaarCardText.text = tr ? "Çarşıyı büyüt: yeni masalar, süsler ve yollar için yer." : "Grow the bazaar: room for more tables, decor and paths.";
                labels["bzCardMain"].text = (tr ? "Satın al · " : "Buy · ") + price.ToString("N0");
                main.interactable = save.coins >= price;
                SetVisible(buttons["bzCardMove"].gameObject, false);
                SetVisible(buttons["bzCardRemove"].gameObject, false);
                return;
            }
            PlacedBuilding building = BazaarRules.Find(save.bazaar, bazaarSelectedId);
            if (building == null) return;
            BazaarKind kind = (BazaarKind)building.type;
            SetVisible(buttons["bzCardMove"].gameObject, true);
            SetVisible(buttons["bzCardRemove"].gameObject, true);
            labels["bzCardMove"].text = tr ? "Taşı" : "Move";
            labels["bzCardRemove"].text = tr ? "Kaldır" : "Remove";
            if (kind == BazaarKind.TeaStall)
            {
                bool max = building.level >= BazaarRules.MaxLevel;
                long cost = BazaarRules.UpgradeCost(building.level, save.cityIndex);
                bazaarCardTitle.text = BazaarItemName(kind) + " · " + (tr ? "Sv " : "Lv ") + building.level;
                bazaarCardText.text = (tr ? "Çay " : "Tea ") + BazaarRules.TeaPrice(building.level, save.cityIndex) + " " + T("coins") + " · "
                    + BazaarRules.TeaSeconds(building.level).ToString("0.#") + (tr ? " sn" : " s") + "\n"
                    + (tr ? "Toplam: " : "Total: ") + save.bazaar.foodEarned.ToString("N0") + " · " + save.bazaar.foodSales + (tr ? " çay" : " teas");
                labels["bzCardMain"].text = max ? (tr ? "En üst seviye" : "Max level") : (tr ? "Geliştir · " : "Upgrade · ") + cost.ToString("N0");
                main.interactable = !max && save.coins >= cost;
                SetVisible(main.gameObject, true);
            }
            else
            {
                BazaarItem item = BazaarRules.Item(kind);
                bazaarCardTitle.text = BazaarItemName(kind);
                bazaarCardText.text = item.charm > 0 ? (tr ? "Cazibe +" : "Charm +") + item.charm + (tr ? " · tüm dükkânlara müşteri" : " · customers for every shop") : "";
                SetVisible(main.gameObject, false);
            }
        }

        private void BazaarCardMain()
        {
            bool tr = save.language == "tr";
            if (bazaarParcelOffer >= 0)
            {
                if (!BazaarRules.BuyParcel(save, bazaarParcelOffer)) return;
                bazaarParcelOffer = -1;
                AfterBazaarChange();
                PlaySound(purchaseSound);
                Celebrate();
                BazaarHint(tr ? "Arsa senin! Çarşı büyüdü." : "The parcel is yours! The bazaar grew.", 3f);
                RefreshBazaarHud();
                return;
            }
            if (!BazaarRules.Upgrade(save, bazaarSelectedId)) return;
            PlaySound(purchaseSound);
            Haptics.Tap();
            MarkSaveDirty();
            RequestRefresh();
            if (bazaarModels.TryGetValue(bazaarSelectedId, out GameObject model)) StartCoroutine(BazaarBounce(model.transform));
            RefreshBazaarHud();
        }

        private IEnumerator BazaarBounce(Transform target)
        {
            for (float t = 0f; t < 0.35f && target != null; t += Time.unscaledDeltaTime)
            {
                target.localScale = Vector3.one * (1f + Mathf.Sin(t / 0.35f * Mathf.PI) * 0.12f);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }

        // ================= input =================

        private bool TryBazaarTap(Vector2 screen)
        {
            if (bazaarGrid == null || bazaarRoot == null) return false;
            if (!bazaarEditing)
            {
                if (!FeatureEnabled(Feature.Bazaar) || TutorialActive || AnyPanelOpen() || CustomizePanelOpen()) return false;
                if (!BazaarGroundCell(screen, out int tx, out int ty)) return false;
                PlacedBuilding tapped = BazaarRules.At(save.bazaar, tx, ty);
                int parcel = BazaarGrid.ParcelOf(tx);
                bool sign = BazaarRules.ParcelForSale(save.bazaar, parcel) && Mathf.Abs(tx - (parcel * BazaarGrid.ParcelWidth + 4)) <= 1 && ty >= 3 && ty <= 5;
                if (tapped == null && !sign) return false;
                EnterBazaarEdit();
                if (tapped != null) bazaarSelectedId = tapped.id; else bazaarParcelOffer = parcel;
                RefreshBazaarHud();
                return true;
            }
            if (!BazaarGroundCell(screen, out int x, out int y)) return true;
            if (bazaarGhost != null)
            {
                BazaarItem item = BazaarRules.Item(bazaarPlaceKind);
                MoveBazaarGhost(x - item.width / 2, y - (item.depth - 1) / 2);
                return true;
            }
            if (bazaarTool == BazaarTool.Path || bazaarTool == BazaarTool.Erase) return true;
            PlacedBuilding building = BazaarRules.At(save.bazaar, x, y);
            bazaarSelectedId = building != null ? building.id : 0;
            int tappedParcel = BazaarGrid.ParcelOf(x);
            bazaarParcelOffer = building == null && BazaarRules.ParcelForSale(save.bazaar, tappedParcel) ? tappedParcel : -1;
            if (building != null || bazaarParcelOffer >= 0) Haptics.Tap();
            RefreshBazaarHud();
            return true;
        }

        private bool BazaarStickBegin(Vector2 screen)
        {
            bazaarPressScreen = screen;
            bazaarStickMoved = false;
            bazaarStickGhost = bazaarStickPaint = false;
            bazaarLastPaint = -1;
            if (!BazaarGroundCell(screen, out int x, out int y)) return false;
            if (bazaarTool == BazaarTool.Path || bazaarTool == BazaarTool.Erase)
            {
                if (bazaarGhost != null) return false;
                bazaarStickPaint = true;
                BazaarPaint(x, y);
                return true;
            }
            if (bazaarGhost != null)
            {
                BazaarItem item = BazaarRules.Item(bazaarPlaceKind);
                bool onGhost = x >= bazaarGhostCell.x - 1 && x <= bazaarGhostCell.x + item.width && y >= bazaarGhostCell.y - 1 && y <= bazaarGhostCell.y + item.depth;
                bazaarStickGhost = onGhost;
                return onGhost;
            }
            // Look tool: dragging a prop picks it up; a plain tap still selects it.
            PlacedBuilding building = BazaarRules.At(save.bazaar, x, y);
            if (building == null) return false;
            bazaarSelectedId = building.id;
            bazaarStickGhost = true;
            return true;
        }

        private void BazaarStickDrag(Vector2 delta)
        {
            Vector2 screen = bazaarPressScreen + delta;
            if (delta.magnitude > 14f) bazaarStickMoved = true;
            if (!BazaarGroundCell(screen, out int x, out int y)) return;
            if (bazaarStickPaint) { BazaarPaint(x, y); return; }
            if (!bazaarStickGhost || !bazaarStickMoved) return;
            if (bazaarGhost == null && bazaarSelectedId > 0)
            {
                PlacedBuilding building = BazaarRules.Find(save.bazaar, bazaarSelectedId);
                if (building == null) return;
                BeginBazaarPlacement((BazaarKind)building.type, building.id);
            }
            BazaarItem item = BazaarRules.Item(bazaarPlaceKind);
            MoveBazaarGhost(x - item.width / 2, y - (item.depth - 1) / 2);
        }

        private void BazaarStickEnd()
        {
            if (bazaarStickPaint)
            {
                bazaarStickPaint = false;
                if (bazaarLastPaint >= 0) AfterBazaarChange();
                RefreshBazaarHud();
                return;
            }
            // A drag of a placed prop drops it where it is let go; moving is free.
            if (bazaarStickGhost && bazaarStickMoved && bazaarMovingId > 0 && bazaarTool == BazaarTool.Place)
            {
                if (bazaarGhostResult == PlaceResult.Ok) ConfirmBazaarPlacement();
                else { BazaarHint(BazaarProblem(bazaarGhostResult)); CancelBazaarPlacement(); bazaarTool = BazaarTool.Look; RefreshBazaarHud(); }
            }
            bazaarStickGhost = false;
        }

        private void BazaarPaint(int x, int y)
        {
            int cell = BazaarGrid.Index(x, y);
            if (cell == bazaarLastPaint) return;
            bool tr = save.language == "tr";
            if (bazaarTool == BazaarTool.Path)
            {
                if (!BazaarRules.CanPaintPath(bazaarGrid, save.bazaar, x, y))
                {
                    if (!BazaarRules.CellOpen(save.bazaar, x)) BazaarHint(tr ? "Bu arsa henüz senin değil." : "You don't own this parcel yet.");
                    return;
                }
                if (!BazaarRules.PaintPath(bazaarGrid, save, x, y)) { BazaarHint(tr ? "Altın yetmiyor." : "Not enough gold."); return; }
                GameObject tilePrefab = Resources.Load<GameObject>("BazaarArt/PathTile");
                if (tilePrefab != null) bazaarTiles[cell] = Instantiate(tilePrefab, BazaarCellWorld(x, y), Quaternion.identity, bazaarRoot);
                bazaarLastPaint = cell;
            }
            else
            {
                if (BazaarRules.ErasePath(save, x, y))
                {
                    if (bazaarTiles.TryGetValue(cell, out GameObject tile)) { Destroy(tile); bazaarTiles.Remove(cell); }
                    bazaarLastPaint = cell;
                }
                else if (bazaarLastPaint < 0)
                {
                    PlacedBuilding building = BazaarRules.At(save.bazaar, x, y);
                    if (building == null) return;
                    bazaarSelectedId = building.id;
                    RemoveSelectedBazaarBuilding();
                    bazaarLastPaint = cell;
                    return;
                }
            }
            Haptics.Tap();
            bazaarGold.text = save.coins.ToString("N0") + " " + T("coins");
        }

        // ================= next-step shortcuts =================

        // Where the step card would put a new stall or table: the stall on the lawn by the park path,
        // the table as close to the stall as it fits.
        private Vector2Int BazaarSuggestedCell(BazaarKind kind, out bool valid)
        {
            Vector3 anchor = BazaarCellWorld(10, 3);
            PlacedBuilding stall = FirstBazaar(BazaarKind.TeaStall);
            // Tables go by the stall; decor a little further back so it never hides the counter.
            if (stall != null && kind != BazaarKind.TeaStall)
                anchor = BazaarFootprintCenter(BazaarKind.TeaStall, stall.x, stall.y) + (kind == BazaarKind.Table ? Vector3.zero : new Vector3(0f, 0f, 3f));
            else if (gameCamera != null && bazaarEditing && kind != BazaarKind.TeaStall
                && BazaarGroundCell(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out int cx, out int cy)) anchor = BazaarCellWorld(cx, cy);
            Vector2Int best = new Vector2Int(10, 3);
            float bestDistance = float.MaxValue;
            valid = false;
            bool[] reach = BazaarRules.ReachableFromGates(bazaarGrid, save.bazaar);
            for (int y = 0; y < BazaarGrid.Height; y++)
            for (int x = 0; x < BazaarGrid.Width; x++)
            {
                if (BazaarRules.CanPlace(bazaarGrid, save.bazaar, kind, x, y) != PlaceResult.Ok) continue;
                if (BazaarRules.NeedsAccess(kind) && !BazaarRules.Connected(bazaarGrid, save.bazaar, new PlacedBuilding { type = (int)kind, x = x, y = y }, reach)) continue;
                float distance = (BazaarFootprintCenter(kind, x, y) - anchor).sqrMagnitude + (kind == BazaarKind.Table && y > 6 ? 40f : 0f);
                if (distance < bestDistance) { bestDistance = distance; best = new Vector2Int(x, y); valid = true; }
            }
            return best;
        }

        private Vector3 BazaarSuggestedSpot(StepKind step)
        {
            if (bazaarGrid == null) return BazaarCellWorld(10, 3);
            BazaarKind kind = step == StepKind.BuildFoodStall ? BazaarKind.TeaStall : BazaarKind.Table;
            Vector2Int cell = BazaarSuggestedCell(kind, out _);
            return BazaarFootprintCenter(kind, cell.x, cell.y);
        }

        // One tap on the step card: build at the suggested spot and show it.
        private bool QuickBuildBazaar(BazaarKind kind)
        {
            if (bazaarGrid == null) return false;
            bool tr = save.language == "tr";
            Vector2Int cell = BazaarSuggestedCell(kind, out bool valid);
            if (!valid) { Notice(tr ? "Çarşıda yer kalmadı: yeni arsa al." : "The bazaar is full: buy another parcel."); return false; }
            PlaceResult result = BazaarRules.Place(bazaarGrid, save, kind, cell.x, cell.y, out PlacedBuilding placed);
            if (result != PlaceResult.Ok) { Notice(BazaarProblem(result)); return false; }
            AfterBazaarChange();
            PlaySound(purchaseSound);
            Celebrate();
            Vector3 at = BazaarFootprintCenter(kind, placed.x, placed.y);
            cameraController.ZoomToShop(at);
            if (bazaarModels.TryGetValue(placed.id, out GameObject model)) StartCoroutine(BazaarBounce(model.transform));
            Notice(kind == BazaarKind.TeaStall
                ? (tr ? "Çay ocağı açıldı! Çarşı düğmesinden yerini değiştirebilirsin." : "Tea stall open! Use the Bazaar button to move it.")
                : (tr ? "Masa kuruldu: çaycılar burada oturur." : "Table set: tea drinkers sit here."));
            if (kind == BazaarKind.TeaStall) bazaarPendingVisitors = Math.Max(bazaarPendingVisitors, 2);
            Save();
            return true;
        }

        // ================= visitors =================

        private void BazaarAfterRepair()
        {
            if (bazaarRoot == null || FirstBazaar(BazaarKind.TeaStall) == null) return;
            if (UnityEngine.Random.value < 0.35f) bazaarPendingVisitors = Math.Min(3, bazaarPendingVisitors + 1);
        }

        private void SendBazaarVisitorsHome()
        {
            foreach (BazaarVisitor visitor in bazaarVisitors) if (visitor.root != null) Destroy(visitor.root.gameObject);
            bazaarVisitors.Clear();
            bazaarQueue.Clear();
            bazaarServeClock = 0f;
        }

        private void TickBazaar(float dt)
        {
            if (bazaarRoot == null) return;
            if (bazaarEditing)
            {
                bazaarHud.anchorMin = safeRoot.anchorMin;
                bazaarHud.anchorMax = safeRoot.anchorMax;
                if (Time.frameCount % 15 == 0) RefreshBazaarHud();
            }
            PlacedBuilding stall = FirstBazaar(BazaarKind.TeaStall);
            if (stall == null || !FeatureEnabled(Feature.Bazaar)) return;
            bool connected = BazaarRules.Connected(bazaarGrid, save.bazaar, stall, bazaarReach);
            bazaarSpawnClock += dt;
            float interval = 9f / BazaarArrivalFactor();
            if (connected && bazaarVisitors.Count < BazaarRules.MaxVisitors && (bazaarSpawnClock >= interval || bazaarPendingVisitors > 0) && bazaarQueue.Count < 3)
            {
                if (bazaarSpawnClock < interval) bazaarPendingVisitors--;
                bazaarSpawnClock = 0f;
                SpawnBazaarVisitor(stall);
            }
            TickBazaarQueue(stall, dt);
            for (int i = bazaarVisitors.Count - 1; i >= 0; i--)
            {
                BazaarVisitor visitor = bazaarVisitors[i];
                visitor.age += dt;
                if (visitor.root == null || visitor.age > 150f || (visitor.phase == 5 && visitor.leg >= visitor.route.Count))
                {
                    if (visitor.root != null) Destroy(visitor.root.gameObject);
                    bazaarQueue.Remove(visitor);
                    bazaarVisitors.RemoveAt(i);
                    continue;
                }
                TickBazaarVisitor(visitor, stall, dt);
            }
        }

        private Vector3 BazaarQueueSpot(PlacedBuilding stall, int index)
        {
            var access = BazaarRules.AccessCells(bazaarGrid, save.bazaar, stall);
            Vector3 front = access.Count > 0 ? BazaarCellWorld(access[0].x, access[0].y) : BazaarFootprintCenter(BazaarKind.TeaStall, stall.x, stall.y);
            return front + new Vector3(index * 0.75f, 0f, -0.15f);
        }

        private void SpawnBazaarVisitor(PlacedBuilding stall)
        {
            var access = BazaarRules.AccessCells(bazaarGrid, save.bazaar, stall);
            if (access.Count == 0) return;
            var gate = BazaarGrid.Gates[UnityEngine.Random.Range(0, BazaarGrid.Gates.Length)];
            List<(int x, int y)> cells = BazaarPathfinder.Find(bazaarGrid, save.bazaar, gate, access[0]);
            if (cells == null)
                foreach (var other in BazaarGrid.Gates)
                    if ((cells = BazaarPathfinder.Find(bazaarGrid, save.bazaar, other, access[0])) != null) { gate = other; break; }
            if (cells == null) return;
            Color[] shirts = { Coral, Teal, Gold, new Color(0.55f, 0.45f, 0.80f), new Color(0.40f, 0.70f, 0.35f) };
            GameObject person = CreatePerson("Tea visitor", BazaarCellWorld(gate.x, gate.y), shirts[UnityEngine.Random.Range(0, shirts.Length)], bazaarVisitorRoot, out _, out _, out _, out _);
            var visitor = new BazaarVisitor { root = person.transform, animator = person.GetComponentInChildren<Animator>() };
            foreach (var cell in cells) visitor.route.Add(BazaarCellWorld(cell.x, cell.y));
            visitor.leg = 1;
            bazaarVisitors.Add(visitor);
            SetAnimation(visitor.animator, "Walk");
        }

        private void TickBazaarQueue(PlacedBuilding stall, float dt)
        {
            if (bazaarQueue.Count == 0) { bazaarServeClock = 0f; return; }
            BazaarVisitor first = bazaarQueue[0];
            if (Vector3.Distance(first.root.position, BazaarQueueSpot(stall, 0)) > 0.25f) return;
            bazaarServeClock += dt;
            if (bazaarServeClock < BazaarRules.TeaSeconds(stall.level)) return;
            bazaarServeClock = 0f;
            bazaarQueue.RemoveAt(0);
            long price = BazaarRules.TeaPrice(stall.level, save.cityIndex);
            BazaarRules.RecordSale(save, price);
            MarkSaveDirty();
            RequestRefresh();
            Vector3 stallCenter = BazaarFootprintCenter(BazaarKind.TeaStall, stall.x, stall.y);
            FlyCoins(stallCenter + Vector3.up * 1.6f);
            if (bazaarModels.TryGetValue(stall.id, out GameObject model) && bazaarEditing == false) StartCoroutine(BazaarBounce(model.transform));
            first.phase = 2;
            RouteBazaarVisitorAfterTea(first, stall);
        }

        private void RouteBazaarVisitorAfterTea(BazaarVisitor visitor, PlacedBuilding stall)
        {
            var from = (BazaarGrid.ToCellX(visitor.root.position.x), BazaarGrid.ToCellY(visitor.root.position.z));
            foreach (PlacedBuilding table in save.bazaar.buildings)
            {
                if (table.type != (int)BazaarKind.Table) continue;
                for (int seat = 0; seat < 2; seat++)
                {
                    bool taken = false;
                    foreach (BazaarVisitor other in bazaarVisitors)
                        if (other != visitor && other.tableId == table.id && other.seat == seat && (other.phase == 3 || other.phase == 4)) taken = true;
                    if (taken) continue;
                    foreach (var access in BazaarRules.AccessCells(bazaarGrid, save.bazaar, table))
                    {
                        List<(int x, int y)> cells = BazaarPathfinder.Find(bazaarGrid, save.bazaar, from, access);
                        if (cells == null) continue;
                        visitor.route.Clear();
                        foreach (var cell in cells) visitor.route.Add(BazaarCellWorld(cell.x, cell.y));
                        visitor.route.Add(BazaarFootprintCenter(BazaarKind.Table, table.x, table.y) + new Vector3(seat == 0 ? -0.62f : 0.62f, 0f, 0f));
                        visitor.leg = 1;
                        visitor.tableId = table.id;
                        visitor.seat = seat;
                        visitor.phase = 3;
                        SetAnimation(visitor.animator, "Walk");
                        return;
                    }
                }
            }
            LeaveBazaar(visitor);
        }

        private void LeaveBazaar(BazaarVisitor visitor)
        {
            var from = (BazaarGrid.ToCellX(visitor.root.position.x), BazaarGrid.ToCellY(visitor.root.position.z));
            List<(int x, int y)> best = null;
            foreach (var gate in BazaarGrid.Gates)
            {
                List<(int x, int y)> cells = BazaarRules.Walkable(bazaarGrid, save.bazaar, from.Item1, from.Item2)
                    ? BazaarPathfinder.Find(bazaarGrid, save.bazaar, from, gate) : null;
                if (cells != null && (best == null || cells.Count < best.Count)) best = cells;
            }
            visitor.route.Clear();
            visitor.route.Add(visitor.root.position);
            if (best != null) foreach (var cell in best) visitor.route.Add(BazaarCellWorld(cell.x, cell.y));
            else visitor.route.Add(BazaarCellWorld(BazaarGrid.Gates[0].x, BazaarGrid.Gates[0].y));
            visitor.leg = 1;
            visitor.phase = 5;
            visitor.tableId = 0;
            SetAnimation(visitor.animator, "Walk");
        }

        private void TickBazaarVisitor(BazaarVisitor visitor, PlacedBuilding stall, float dt)
        {
            switch (visitor.phase)
            {
                case 0:
                    if (StepBazaarRoute(visitor, dt))
                    {
                        visitor.phase = 1;
                        bazaarQueue.Add(visitor);
                    }
                    break;
                case 1:
                    Vector3 spot = BazaarQueueSpot(stall, Mathf.Max(0, bazaarQueue.IndexOf(visitor)));
                    if (WalkBazaarTowards(visitor, spot, dt)) { SetAnimation(visitor.animator, "Idle"); visitor.root.rotation = Quaternion.Euler(0f, 0f, 0f); }
                    break;
                case 3:
                    if (StepBazaarRoute(visitor, dt))
                    {
                        visitor.phase = 4;
                        visitor.timer = UnityEngine.Random.Range(8f, 12f);
                        PlacedBuilding table = BazaarRules.Find(save.bazaar, visitor.tableId);
                        if (table != null)
                        {
                            Vector3 look = BazaarFootprintCenter(BazaarKind.Table, table.x, table.y) - visitor.root.position;
                            look.y = 0f;
                            if (look.sqrMagnitude > 0.01f) visitor.root.rotation = Quaternion.LookRotation(look);
                        }
                        SetAnimation(visitor.animator, "Idle");
                    }
                    break;
                case 4:
                    if ((visitor.timer -= dt) <= 0f) LeaveBazaar(visitor);
                    break;
                case 5:
                    StepBazaarRoute(visitor, dt);
                    break;
            }
        }

        // Follows the route; true once the last point is reached.
        private bool StepBazaarRoute(BazaarVisitor visitor, float dt)
        {
            if (visitor.leg >= visitor.route.Count) return true;
            if (WalkBazaarTowards(visitor, visitor.route[visitor.leg], dt)) visitor.leg++;
            if (visitor.leg >= visitor.route.Count) { SetAnimation(visitor.animator, "Idle"); return true; }
            return false;
        }

        private bool WalkBazaarTowards(BazaarVisitor visitor, Vector3 target, float dt)
        {
            Vector3 position = visitor.root.position;
            Vector3 offset = target - position;
            offset.y = 0f;
            float step = BazaarWalkSpeed * dt;
            if (offset.magnitude <= step) { visitor.root.position = new Vector3(target.x, position.y, target.z); return true; }
            visitor.root.position = position + offset.normalized * step;
            visitor.root.rotation = Quaternion.Slerp(visitor.root.rotation, Quaternion.LookRotation(offset), Mathf.Min(1f, dt * 10f));
            SetAnimation(visitor.animator, "Walk");
            return false;
        }

        // ================= test =================

        private IEnumerator RunBazaarTest()
        {
            yield return null;
            Time.timeScale = 1f;
            bool tr = save.language == "tr";
            save.coins = 50000;
            save.phones.unlocked = true;
            save.legacyFeatureAccess = true;
            RefreshFeatureButtons();
            RefreshBazaarButton();
            bool button = buttons["bazaarHud"].gameObject.activeSelf;
            bool stall = QuickBuildBazaar(BazaarKind.TeaStall);
            bool table = QuickBuildBazaar(BazaarKind.Table);
            PlacedBuilding tea = FirstBazaar(BazaarKind.TeaStall), seat = FirstBazaar(BazaarKind.Table);
            bool connected = tea != null && BazaarRules.Connected(bazaarGrid, save.bazaar, tea);
            bool tableNear = tea != null && seat != null && Vector3.Distance(BazaarFootprintCenter(BazaarKind.TeaStall, tea.x, tea.y), BazaarFootprintCenter(BazaarKind.Table, seat.x, seat.y)) < 7f;
            long before = save.bazaar.foodEarned;
            bazaarPendingVisitors = 3;
            float started = Time.realtimeSinceStartup;
            Time.timeScale = 4f;
            while (save.bazaar.foodSales < 2 && Time.realtimeSinceStartup - started < 40f) yield return null;
            int sat = 0;
            for (float wait = 0f; wait < 20f && sat == 0; wait += Time.unscaledDeltaTime)
            {
                foreach (BazaarVisitor visitor in bazaarVisitors) if (visitor.phase == 4) sat++;
                yield return null;
            }
            Time.timeScale = 1f;
            bool sold = save.bazaar.foodEarned > before && save.bazaar.foodSales >= 2;
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            cameraController.ZoomToShop(BazaarFootprintCenter(BazaarKind.TeaStall, tea.x, tea.y) + new Vector3(1f, 0f, 1f));
            cameraController.Snap();
            yield return new WaitForEndOfFrame();
            CaptureFrame(System.IO.Path.Combine(folder, "food-town-" + save.language + ".png"));

            // Edit mode: decor, a moved table, a painted path, a parcel.
            buttons["bazaarHud"].onClick.Invoke();
            bool editing = bazaarEditing && bazaarHud.gameObject.activeSelf && bazaarSafeGroup.alpha == 0f;
            int charmBefore = BazaarRules.Charm(save.bazaar);
            BeginBazaarPlacement(BazaarKind.Bench, 0);
            Vector2Int benchCell = BazaarSuggestedCell(BazaarKind.Bench, out _);
            MoveBazaarGhost(benchCell.x, benchCell.y);
            ConfirmBazaarPlacement();
            BeginBazaarPlacement(BazaarKind.Planter, 0);
            ConfirmBazaarPlacement();
            BeginBazaarPlacement(BazaarKind.Lamp, 0);
            ConfirmBazaarPlacement();
            bool decor = BazaarRules.Charm(save.bazaar) == charmBefore + 7 && BazaarRules.ArrivalFactor(save.bazaar) > 1.0;
            long coins = save.coins;
            BeginBazaarPlacement(BazaarKind.Table, seat.id);
            Vector2Int moveTo = BazaarSuggestedCell(BazaarKind.Table, out bool canMove);
            MoveBazaarGhost(moveTo.x, moveTo.y);
            ConfirmBazaarPlacement();
            bool movedFree = save.coins == coins && (!canMove || BazaarRules.Find(save.bazaar, seat.id).x == moveTo.x);
            SetBazaarTool(BazaarTool.Path);
            bazaarTool = BazaarTool.Path;
            int painted = 0;
            for (int x = 9; x <= 13 && painted < 3; x++)
                if (BazaarRules.CanPaintPath(bazaarGrid, save.bazaar, x, 8)) { BazaarPaint(x, 8); painted++; }
            AfterBazaarChange();
            bool path = painted > 0 && save.bazaar.pathCells.Count >= painted;
            SetBazaarTool(BazaarTool.Path);
            bazaarParcelOffer = 3;
            RefreshBazaarHud();
            bool parcelCard = bazaarCard.activeSelf;
            buttons["bzCardMain"].onClick.Invoke();
            bool parcel = BazaarRules.ParcelOpen(save.bazaar, 3);
            SetBazaarTool(BazaarTool.Place);
            RefreshBazaarHud();
            cameraController.ZoomToShop(BazaarFootprintCenter(BazaarKind.TeaStall, tea.x, tea.y) + new Vector3(2f, 0f, 1.5f));
            cameraController.Snap();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            CaptureFrame(System.IO.Path.Combine(folder, "food-edit-" + save.language + ".png"));
            BeginBazaarPlacement(BazaarKind.Flowers, 0);
            MoveBazaarGhost(0, 0);
            yield return new WaitForEndOfFrame();
            bool blocked = bazaarGhostResult == PlaceResult.Locked && !buttons["bzPlace"].interactable;
            CaptureFrame(System.IO.Path.Combine(folder, "food-ghost-" + save.language + ".png"));
            CancelBazaarPlacement();
            bazaarSelectedId = tea.id;
            bazaarTool = BazaarTool.Look;
            RefreshBazaarHud();
            int level = tea.level;
            buttons["bzCardMain"].onClick.Invoke();
            bool upgraded = tea.level == level + 1;
            yield return new WaitForEndOfFrame();
            CaptureFrame(System.IO.Path.Combine(folder, "food-stall-card-" + save.language + ".png"));
            buttons["bzDone"].onClick.Invoke();
            bool exited = !bazaarEditing && bazaarSafeGroup.alpha == 1f && cameraController.StickBegin != BazaarStickBegin;
            GameSave round = JsonUtility.FromJson<GameSave>(JsonUtility.ToJson(save));
            bool saved = round.bazaar != null && round.bazaar.buildings.Count == save.bazaar.buildings.Count && round.bazaar.pathCells.Count == save.bazaar.pathCells.Count;
            bool passed = button && stall && table && connected && tableNear && sold && sat > 0 && editing && decor && movedFree && path && parcelCard && parcel && blocked && upgraded && exited && saved;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity bazaar: button=" + button + " stall=" + stall + " table=" + table + " connected=" + connected
                + " tableNear=" + tableNear + " sold=" + sold + " sales=" + save.bazaar.foodSales + " sat=" + sat + " editing=" + editing + " decor=" + decor
                + " movedFree=" + movedFree + " path=" + path + " parcelCard=" + parcelCard + " parcel=" + parcel + " blocked=" + blocked
                + " upgraded=" + upgraded + " exited=" + exited + " saved=" + saved + " lang=" + (tr ? "tr" : "en"));
            Application.Quit(passed ? 0 : 1);
        }
    }
}
