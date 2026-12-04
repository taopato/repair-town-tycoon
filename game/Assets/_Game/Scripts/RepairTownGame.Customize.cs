using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RepairTown
{
    // v24 player customisation.
    //  • "Dükkânını Tasarla": wall paint, floor, plants, wall art, lights and a roof piece per workshop. A tap previews
    //    the option in the shop at once; the player then buys it with gold (the showiest pieces with diamonds).
    //    Each piece makes the shop more inviting: up to +20 % customers (CustomizeRules.ArrivalFactor).
    //  • "Çarşı Düzeni": a bird's-eye map of the six plots; tap a business, then a plot, and they swap places.
    public sealed partial class RepairTownGame
    {
        private static readonly Color[] WallPaints =
        {
            Color.clear,
            new Color(0.98f, 0.80f, 0.72f), // peach
            new Color(0.72f, 0.88f, 0.80f), // mint
            new Color(0.74f, 0.84f, 0.96f), // sky
            new Color(0.99f, 0.90f, 0.60f), // butter
            new Color(0.86f, 0.78f, 0.95f), // lavender
            new Color(0.97f, 0.66f, 0.74f), // rose
            new Color(0.24f, 0.33f, 0.48f)  // midnight
        };

        private GameObject designPanel;
        private GameObject layoutPanel;
        private int designShop = -1;
        private int designTab = CustomizeRules.Wall;
        private int designPreview;
        private int[] pendingLayout;
        private int pickedPlot = -1;
        private Transform[] styleRoots;
        private readonly List<Transform> balloons = new List<Transform>();
        private readonly List<Transform> spinners = new List<Transform>();

        private bool CustomizePanelOpen()
        {
            return (designPanel != null && designPanel.activeSelf) || (layoutPanel != null && layoutPanel.activeSelf);
        }

        private ShopStyleSave StyleOf(int shop)
        {
            CustomizeRules.Normalize(save);
            return save.shopStyles[Mathf.Clamp(shop, 0, CustomizeRules.WorkshopCount - 1)];
        }

        private float StyleArrivalFactor(ShopRuntime shop)
        {
            if (save.shopStyles == null || shop.index < 0 || shop.index >= save.shopStyles.Length) return 1f;
            return (float)CustomizeRules.ArrivalFactor(save.shopStyles[shop.index]);
        }

        private string DT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "designRow": return tr ? "Dükkânını tasarla" : "Design your shop";
                case "designRowHint": return tr ? "Boya, zemin, süs · daha çok müşteri" : "Paint, floor, decor · more customers";
                case "designTitle": return tr ? "DÜKKÂNINI TASARLA" : "DESIGN YOUR SHOP";
                case "charm": return tr ? "Çekicilik: +%{0} müşteri" : "Charm: +{0}% customers";
                case "tab0": return tr ? "Duvar" : "Walls";
                case "tab1": return tr ? "Zemin" : "Floor";
                case "tab2": return tr ? "Bitki" : "Plants";
                case "tab3": return tr ? "Süs" : "Wall art";
                case "tab4": return tr ? "Işık" : "Lights";
                case "tab5": return tr ? "Çatı" : "Roof";
                case "opt0_0": case "opt1_0": return tr ? "Orijinal" : "Original";
                case "opt2_0": case "opt3_0": case "opt4_0": case "opt5_0": return tr ? "Yok" : "None";
                case "opt0_1": return tr ? "Şeftali" : "Peach";
                case "opt0_2": return tr ? "Nane" : "Mint";
                case "opt0_3": return tr ? "Gökyüzü" : "Sky";
                case "opt0_4": return tr ? "Vanilya" : "Butter";
                case "opt0_5": return tr ? "Lavanta" : "Lavender";
                case "opt0_6": return tr ? "Gül" : "Rose";
                case "opt0_7": return tr ? "Gece mavisi" : "Midnight";
                case "opt1_1": return tr ? "Dama" : "Checker";
                case "opt1_2": return tr ? "Bal ahşap" : "Honey wood";
                case "opt1_3": return tr ? "Mozaik" : "Terrazzo";
                case "opt1_4": return tr ? "Mermer" : "Marble";
                case "opt2_1": return tr ? "Saksılar" : "Potted plants";
                case "opt2_2": return tr ? "Tropikal" : "Tropical";
                case "opt2_3": return tr ? "Sakura" : "Sakura";
                case "opt3_1": return tr ? "Duvar saati" : "Wall clock";
                case "opt3_2": return tr ? "Posterler" : "Posters";
                case "opt3_3": return tr ? "Neon tabela" : "Neon sign";
                case "opt4_1": return tr ? "Ampul zinciri" : "String lights";
                case "opt4_2": return tr ? "Sarkıt lamba" : "Pendants";
                case "opt4_3": return tr ? "Altın avize" : "Gold chandelier";
                case "opt5_1": return tr ? "Çiçek kasası" : "Flower boxes";
                case "opt5_2": return tr ? "Balonlar" : "Balloons";
                case "opt5_3": return tr ? "Altın kupa" : "Gold trophy";
                case "owned": return tr ? "Senin" : "Owned";
                case "inUse": return tr ? "Kullanılıyor" : "In use";
                case "use": return tr ? "Bunu kullan" : "Use this";
                case "buyFor": return tr ? "Satın al · {0}" : "Buy · {0}";
                case "designHint": return tr ? "Dokun ve önizle. Her süs dükkâna yeni müşteri çeker." : "Tap to preview. Every piece draws more customers.";
                case "designBought": return tr ? "Dükkânın yenilendi!" : "Your shop got a new look!";
                case "neonText": return tr ? "AÇIK" : "OPEN";
                case "lockedShop": return tr ? "Önce dükkânı aç" : "Open the shop first";
                case "layoutRow": return tr ? "Çarşıyı düzenle" : "Arrange your bazaar";
                case "layoutTitle": return tr ? "ÇARŞI DÜZENİ" : "BAZAAR LAYOUT";
                case "layoutHint": return tr ? "Bir dükkâna, sonra gideceği yere dokun." : "Tap a business, then the plot it should move to.";
                case "layoutPicked": return tr ? "{0} seçildi · yeni yerine dokun" : "{0} picked · tap its new plot";
                case "backLane": return tr ? "ARKA SOKAK" : "BACK LANE";
                case "mainStreet": return tr ? "ANA CADDE" : "MAIN STREET";
                case "apply": return tr ? "Uygula" : "Apply";
                case "reset": return tr ? "Sıfırla" : "Reset";
                case "cancel": return tr ? "Vazgeç" : "Cancel";
                case "soon": return tr ? "Yakında" : "Soon";
                case "layoutDone": return tr ? "Çarşın yeni düzeniyle hazır!" : "Your bazaar has its new layout!";
                default: return T(key);
            }
        }

        private string BusinessName(int business)
        {
            if (business < CustomizeRules.WorkshopCount) return T(shops[business].titleKey);
            return T(business == 4 ? "electronicsStore" : "furnishingsStore");
        }

        private bool BusinessOpen(int business)
        {
            if (business < CustomizeRules.WorkshopCount) return shops[business].state.unlocked;
            return business == 4 ? save.city.electronics.unlocked : save.city.furnishings.unlocked;
        }

        private Color BusinessColor(int business)
        {
            if (business < CustomizeRules.WorkshopCount) return shops[business].color;
            return business == 4 ? Teal : new Color(0.73f, 0.52f, 0.31f);
        }

        // ================= 3D: the chosen look =================

        private void BuildCustomize()
        {
            CustomizeRules.Normalize(save);
            styleRoots = new Transform[shops.Length];
            for (int i = 0; i < shops.Length; i++) ApplyStyle(shops[i], save.shopStyles[i].choice);
            BuildDesignPanel();
            BuildLayoutPanel();
            AddCustomizeRows();
        }

        private void ApplyStyle(ShopRuntime shop, int[] choice)
        {
            if (shop == null || shop.building == null) return;
            if (styleRoots[shop.index] != null)
            {
                foreach (Transform child in styleRoots[shop.index].GetComponentsInChildren<Transform>(true)) { balloons.Remove(child); spinners.Remove(child); }
                Destroy(styleRoots[shop.index].gameObject);
            }
            Transform root = new GameObject("Player style").transform;
            root.SetParent(shop.building.transform, false);
            styleRoots[shop.index] = root;
            Vector3 c = shop.center;
            BuildWallPaint(shop, choice[CustomizeRules.Wall], c, root);
            BuildFloorStyle(choice[CustomizeRules.Floor], c, root, shop.index == 0 ? 0.234f : 0.198f);
            BuildPlants(choice[CustomizeRules.Plants], c, root);
            BuildWallArt(choice[CustomizeRules.WallArt], c, root, shop.index == 0 ? 4.06f : 4.18f);
            BuildLights(choice[CustomizeRules.Lights], c, root);
            BuildRoofPiece(choice[CustomizeRules.Roof], c, root);
        }

        private static GameObject Flat(string name, Vector3 position, Vector3 size, Color color, Transform parent)
        {
            GameObject obj = SoftCube(name, position, size, color, parent);
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return obj;
        }

        private static void BuildWallPaint(ShopRuntime shop, int option, Vector3 c, Transform root)
        {
            if (option <= 0) return;
            Color paint = WallPaints[Mathf.Clamp(option, 1, WallPaints.Length - 1)];
            if (shop.index == 3)
            {
                // The bicycle workshop is open at the back: a painted fence board instead of a wall.
                Flat("Style fence board", c + new Vector3(0f, 0.62f, 4.32f), new Vector3(8.9f, 0.85f, 0.05f), paint, root);
                return;
            }
            float z = shop.index == 0 ? 4.09f : 4.215f;
            Flat("Style wall paint", c + new Vector3(0f, 1.72f, z), new Vector3(8.6f, 2.95f, 0.025f), paint, root);
            Flat("Style wall skirting", c + new Vector3(0f, 0.3f, z - 0.015f), new Vector3(8.6f, 0.16f, 0.04f), Color.Lerp(paint, Navy, 0.45f), root);
            Flat("Style wall trim", c + new Vector3(0f, 3.1f, z - 0.015f), new Vector3(8.6f, 0.1f, 0.04f), Color.Lerp(paint, Color.white, 0.5f), root);
        }

        // The appliance workshop's restored porcelain floor sits higher (0.23), so its overlay is raised too.
        private static void BuildFloorStyle(int option, Vector3 c, Transform root, float y)
        {
            if (option <= 0) return;
            const float h = 0.006f;
            Vector3 mid = c + new Vector3(0f, y, 0.85f);
            switch (option)
            {
                case 1: // checker
                    Flat("Style floor base", mid, new Vector3(8.6f, h, 6.5f), new Color(0.97f, 0.95f, 0.90f), root);
                    for (int x = 0; x < 8; x++)
                    for (int z = 0; z < 6; z++)
                        if ((x + z) % 2 == 0)
                            Flat("Style floor tile", c + new Vector3(-3.76f + x * 1.075f, y + 0.002f, -2.07f + z * 1.083f), new Vector3(1.05f, h, 1.06f), new Color(0.20f, 0.27f, 0.36f), root);
                    break;
                case 2: // honey wood planks
                    for (int row = 0; row < 12; row++)
                        Flat("Style floor plank", c + new Vector3(0f, y, -2.13f + row * 0.545f), new Vector3(8.6f, h, 0.53f), row % 3 == 0 ? new Color(0.86f, 0.62f, 0.36f) : row % 3 == 1 ? new Color(0.80f, 0.56f, 0.31f) : new Color(0.90f, 0.68f, 0.42f), root);
                    break;
                case 3: // terrazzo with coloured chips
                    Flat("Style floor base", mid, new Vector3(8.6f, h, 6.5f), new Color(0.93f, 0.91f, 0.87f), root);
                    UnityEngine.Random.State saved = UnityEngine.Random.state;
                    UnityEngine.Random.InitState(2417);
                    Color[] chips = { Coral, Teal, new Color(0.98f, 0.78f, 0.35f), new Color(0.55f, 0.62f, 0.70f) };
                    for (int i = 0; i < 46; i++)
                    {
                        Vector3 p = c + new Vector3(UnityEngine.Random.Range(-4.1f, 4.1f), y + 0.002f, UnityEngine.Random.Range(-2.2f, 3.9f));
                        float s = UnityEngine.Random.Range(0.08f, 0.17f);
                        Flat("Style floor chip", p, new Vector3(s, h, s * UnityEngine.Random.Range(0.7f, 1.3f)), chips[i % chips.Length], root);
                    }
                    UnityEngine.Random.state = saved;
                    break;
                default: // marble with a gold inlay
                    Flat("Style floor base", mid, new Vector3(8.6f, h, 6.5f), new Color(0.96f, 0.95f, 0.93f), root);
                    for (int i = 0; i < 4; i++)
                        Flat("Style marble vein", c + new Vector3(-3f + i * 2f, y + 0.002f, 0.85f), new Vector3(0.05f, h, 6.3f), new Color(0.84f, 0.84f, 0.86f), root);
                    Flat("Style gold inlay", c + new Vector3(0f, y + 0.003f, -2.05f), new Vector3(8.5f, h, 0.07f), Brass, root);
                    Flat("Style gold inlay", c + new Vector3(0f, y + 0.003f, 3.75f), new Vector3(8.5f, h, 0.07f), Brass, root);
                    Flat("Style medallion", c + new Vector3(0f, y + 0.004f, -0.9f), new Vector3(1.3f, h, 1.3f), Brass, root).transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                    break;
            }
        }

        private static void BuildPlants(int option, Vector3 c, Transform root)
        {
            if (option <= 0) return;
            for (int side = 0; side < 2; side++)
            {
                Vector3 corner = c + new Vector3(side == 0 ? -3.85f : 3.85f, 0.2f, -1.95f);
                if (option == 1)
                    PlaceSizedModel("KenneyFurniture/pottedPlant", "Style potted plant", corner + new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.7f), side * 60f, root, false, 0.2f);
                else if (option == 2)
                {
                    PlaceSizedModel("KenneyFurniture/plantSmall2", "Style tropical plant", corner + new Vector3(0f, 0.7f, 0f), new Vector3(0.95f, 1.45f, 0.95f), side * 35f, root, false, 0.2f);
                    PlaceSizedModel("KenneyFurniture/plantSmall1", "Style side plant", corner + new Vector3(side == 0 ? 0.7f : -0.7f, 0.3f, 0.15f), new Vector3(0.5f, 0.6f, 0.5f), 0f, root, false, 0.2f);
                }
                else
                {
                    // Sakura in a low wooden planter: trunk and pink blossom clusters.
                    SoftCube("Style sakura planter", corner + new Vector3(0f, 0.18f, 0f), new Vector3(0.9f, 0.34f, 0.9f), new Color(0.48f, 0.32f, 0.22f), root);
                    Cylinder("Style sakura trunk", corner + new Vector3(0f, 0.85f, 0f), new Vector3(0.1f, 0.5f, 0.1f), new Color(0.38f, 0.25f, 0.20f), root);
                    Color[] pinks = { new Color(0.99f, 0.74f, 0.82f), new Color(0.97f, 0.62f, 0.74f), new Color(1f, 0.85f, 0.90f) };
                    for (int b = 0; b < 5; b++)
                    {
                        float a = b * 1.256f;
                        Sphere("Style sakura blossom", corner + new Vector3(Mathf.Cos(a) * 0.32f, 1.45f + (b % 2) * 0.18f, Mathf.Sin(a) * 0.32f), new Vector3(0.55f, 0.42f, 0.55f), pinks[b % pinks.Length], root);
                    }
                }
            }
        }

        // The appliance workshop's window facade has deep frames, so its wall pieces hang further forward.
        private void BuildWallArt(int option, Vector3 c, Transform root, float z)
        {
            if (option <= 0) return;
            if (option == 1)
            {
                GameObject face = Cylinder("Style clock face", c + new Vector3(2.7f, 2.55f, z), new Vector3(0.78f, 0.03f, 0.78f), new Color(0.99f, 0.98f, 0.94f), root);
                face.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject rim = Cylinder("Style clock rim", c + new Vector3(2.7f, 2.55f, z + 0.015f), new Vector3(0.9f, 0.025f, 0.9f), Navy, root);
                rim.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Flat("Style clock hand", c + new Vector3(2.7f, 2.66f, z - 0.03f), new Vector3(0.04f, 0.24f, 0.01f), Navy, root);
                GameObject minute = Flat("Style clock minute hand", c + new Vector3(2.7f, 2.55f, z - 0.035f), new Vector3(0.03f, 0.32f, 0.01f), Coral, root);
                minute.transform.RotateAround(c + new Vector3(2.7f, 2.55f, z), Vector3.forward, -120f);
                spinners.Add(minute.transform);
            }
            else if (option == 2)
            {
                Color[] posters = { Coral, Teal, new Color(0.98f, 0.78f, 0.35f) };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = c + new Vector3(0.9f + i * 1.15f, 2.5f + (i == 1 ? 0.12f : 0f), z);
                    Flat("Style poster frame", p, new Vector3(0.9f, 1.15f, 0.03f), Navy, root);
                    Flat("Style poster", p + new Vector3(0f, 0f, -0.02f), new Vector3(0.76f, 1.0f, 0.02f), posters[i], root);
                    Sphere("Style poster motif", p + new Vector3(0f, 0.12f, -0.035f), new Vector3(0.38f, 0.38f, 0.02f), Cream, root);
                    Flat("Style poster title", p + new Vector3(0f, -0.3f, -0.035f), new Vector3(0.5f, 0.09f, 0.01f), Cream, root);
                }
            }
            else
            {
                Vector3 p = c + new Vector3(2.4f, 2.55f, z);
                Flat("Style neon board", p, new Vector3(2.1f, 0.85f, 0.04f), new Color(0.12f, 0.12f, 0.20f), root);
                GameObject textObject = new GameObject("Style neon text", typeof(TextMesh));
                textObject.transform.SetParent(root, false);
                textObject.transform.position = p + new Vector3(0f, 0f, -0.04f);
                textObject.transform.rotation = Quaternion.identity;
                TextMesh text = textObject.GetComponent<TextMesh>();
                text.text = DT("neonText");
                text.font = headlineFont != null ? headlineFont : text.font;
                if (headlineFont != null) textObject.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.characterSize = 0.09f;
                text.fontSize = 64;
                text.color = new Color(1f, 0.42f, 0.78f);
                Flat("Style neon glow", p + new Vector3(0f, -0.5f, -0.06f), new Vector3(1.9f, 0.05f, 0.02f), new Color(1f, 0.55f, 0.85f), root);
            }
        }

        private static void BuildLights(int option, Vector3 c, Transform root)
        {
            if (option <= 0) return;
            if (option == 1)
            {
                Color[] bulbs = { new Color(1f, 0.86f, 0.45f), new Color(1f, 0.62f, 0.50f), new Color(0.62f, 0.90f, 0.82f) };
                for (int i = 0; i < 13; i++)
                {
                    float x = -4.2f + i * 0.7f;
                    float sag = 0.22f * Mathf.Sin(((i % 4) / 4f) * Mathf.PI);
                    Sphere("Style string bulb", c + new Vector3(x, 2.95f - sag, -2.35f), new Vector3(0.14f, 0.18f, 0.14f), bulbs[i % bulbs.Length], root);
                }
                Flat("Style light cord", c + new Vector3(0f, 3.06f, -2.35f), new Vector3(8.6f, 0.02f, 0.02f), Navy, root);
            }
            else if (option == 2)
            {
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? -2.6f : 2.6f;
                    Cylinder("Style pendant cord", c + new Vector3(x, 2.95f, 0.4f), new Vector3(0.02f, 0.3f, 0.02f), Navy, root);
                    Cylinder("Style pendant shade", c + new Vector3(x, 2.52f, 0.4f), new Vector3(0.62f, 0.14f, 0.62f), new Color(0.20f, 0.55f, 0.52f), root);
                    Sphere("Style pendant bulb", c + new Vector3(x, 2.36f, 0.4f), new Vector3(0.2f, 0.2f, 0.2f), new Color(1f, 0.92f, 0.62f), root);
                }
            }
            else
            {
                Vector3 p = c + new Vector3(0f, 2.62f, 2.1f);
                Cylinder("Style chandelier chain", p + new Vector3(0f, 0.4f, 0f), new Vector3(0.03f, 0.3f, 0.03f), Brass, root);
                Cylinder("Style chandelier ring", p, new Vector3(1.1f, 0.05f, 1.1f), Brass, root);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Vector3 arm = p + new Vector3(Mathf.Cos(a) * 0.55f, 0.05f, Mathf.Sin(a) * 0.55f);
                    Cylinder("Style chandelier candle", arm + new Vector3(0f, 0.09f, 0f), new Vector3(0.07f, 0.09f, 0.07f), Cream, root);
                    Sphere("Style chandelier flame", arm + new Vector3(0f, 0.24f, 0f), new Vector3(0.09f, 0.13f, 0.09f), new Color(1f, 0.85f, 0.42f), root);
                }
                Sphere("Style chandelier crystal", p + new Vector3(0f, -0.2f, 0f), new Vector3(0.24f, 0.32f, 0.24f), new Color(0.85f, 0.95f, 1f), root);
            }
        }

        private void BuildRoofPiece(int option, Vector3 c, Transform root)
        {
            if (option <= 0) return;
            Vector3 top = c + new Vector3(0f, 3.45f, 4.25f);
            if (option == 1)
            {
                Color[] flowers = { Coral, new Color(0.98f, 0.78f, 0.35f), new Color(0.95f, 0.55f, 0.70f), Cream };
                for (int box = 0; box < 3; box++)
                {
                    Vector3 p = top + new Vector3(-3.1f + box * 3.1f, 0.05f, 0f);
                    SoftCube("Style flower box", p, new Vector3(2.3f, 0.32f, 0.55f), new Color(0.48f, 0.32f, 0.22f), root);
                    Sphere("Style flower foliage", p + new Vector3(0f, 0.25f, 0f), new Vector3(2.1f, 0.3f, 0.45f), new Color(0.30f, 0.60f, 0.38f), root);
                    for (int f = 0; f < 6; f++)
                        Sphere("Style roof flower", p + new Vector3(-0.85f + f * 0.34f, 0.4f, (f % 2) * 0.1f - 0.05f), new Vector3(0.2f, 0.16f, 0.2f), flowers[(f + box) % flowers.Length], root);
                }
            }
            else if (option == 2)
            {
                Color[] colors = { Coral, Teal, new Color(0.98f, 0.78f, 0.35f), new Color(0.62f, 0.50f, 0.86f), new Color(0.95f, 0.55f, 0.70f) };
                for (int i = 0; i < 5; i++)
                {
                    Vector3 anchor = top + new Vector3(-3.4f + i * 1.7f, 0f, 0f);
                    float height = 1.1f + (i % 2) * 0.35f;
                    Flat("Style balloon string", anchor + new Vector3(0f, height * 0.5f, 0f), new Vector3(0.015f, height, 0.015f), new Color(0.9f, 0.9f, 0.9f), root);
                    GameObject balloon = Sphere("Style balloon", anchor + new Vector3(0f, height + 0.3f, 0f), new Vector3(0.55f, 0.68f, 0.55f), colors[i], root);
                    balloons.Add(balloon.transform);
                }
            }
            else
            {
                Vector3 p = top + new Vector3(2.6f, 0f, 0f);
                SoftCube("Style trophy plinth", p + new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.3f, 0.9f), Navy, root);
                Cylinder("Style trophy stem", p + new Vector3(0f, 0.5f, 0f), new Vector3(0.18f, 0.2f, 0.18f), Brass, root);
                Cylinder("Style trophy cup", p + new Vector3(0f, 1.0f, 0f), new Vector3(0.75f, 0.32f, 0.75f), Brass, root);
                for (int side = 0; side < 2; side++)
                    Sphere("Style trophy handle", p + new Vector3(side == 0 ? -0.45f : 0.45f, 1.05f, 0f), new Vector3(0.22f, 0.4f, 0.1f), Brass, root);
                GameObject star = new GameObject("Style trophy star");
                star.transform.SetParent(root, false);
                star.transform.position = p + new Vector3(0f, 1.75f, 0f);
                for (int arm = 0; arm < 5; arm++)
                {
                    GameObject ray = SoftCube("Style star ray", star.transform.position, new Vector3(0.14f, 0.5f, 0.08f), new Color(1f, 0.84f, 0.30f), star.transform);
                    ray.transform.localPosition = Quaternion.Euler(0f, 0f, arm * 72f) * new Vector3(0f, 0.2f, 0f);
                    ray.transform.localRotation = Quaternion.Euler(0f, 0f, arm * 72f);
                }
                spinners.Add(star.transform);
            }
        }

        private void TickCustomize(float dt)
        {
            if (balloons.Count == 0 && spinners.Count == 0) return;
            float t = Time.time;
            for (int i = balloons.Count - 1; i >= 0; i--)
            {
                if (balloons[i] == null) { balloons.RemoveAt(i); continue; }
                Vector3 p = balloons[i].localPosition;
                p.y += Mathf.Sin(t * 1.6f + i) * 0.12f * dt;
                balloons[i].localPosition = p;
            }
            for (int i = spinners.Count - 1; i >= 0; i--)
            {
                if (spinners[i] == null) { spinners.RemoveAt(i); continue; }
                if (spinners[i].name.Contains("star")) spinners[i].Rotate(0f, 70f * dt, 0f, Space.World);
            }
        }

        // ================= UI: design drawer =================

        private void BuildDesignPanel()
        {
            designPanel = ModalCard("Design shop", new Vector2(840f, 640f), out Transform card);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.pivot = new Vector2(0.5f, 0f);
            cardRect.anchoredPosition = new Vector2(0f, 30f);
            designPanel.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.13f, 0.18f);
            AddModalHeader(card, new Vector2(0f, 270f), new Vector2(800f, 86f));
            StyleRibbonHeader(card, new Color(0.62f, 0.42f, 0.78f));
            ModalLabel("designTitle", new Vector2(-30f, 270f), new Vector2(640f, 56f), 34, Color.white, card);
            MakeButton("designX", "×", new Vector2(345f, 270f), new Vector2(64f, 56f), CloseDesign, false, Coral, false, card);
            ModalLabel("designCharm", new Vector2(0f, 205f), new Vector2(760f, 40f), 26, Navy, card);
            for (int tab = 0; tab < CustomizeRules.CategoryCount; tab++)
            {
                int t = tab;
                MakeButton("designTab" + tab, "", new Vector2(-325f + tab * 130f, 140f), new Vector2(122f, 70f), () => { designTab = t; designPreview = StyleOf(designShop).choice[t]; RefreshDesign(); }, false, Navy, false, card);
            }
            for (int option = 0; option < 8; option++)
            {
                int o = option;
                MakeButton("designOpt" + option, "", Vector2.zero, new Vector2(90f, 120f), () => { designPreview = o; RefreshDesign(); }, false, Color.white, false, card);
                Outline ring = buttons["designOpt" + option].gameObject.AddComponent<Outline>();
                ring.effectColor = new Color(1f, 0.70f, 0.10f);
                ring.effectDistance = new Vector2(5f, -5f);
                ring.enabled = false;
                labels["designOpt" + option].color = Navy;
                labels["designOpt" + option].resizeTextMaxSize = 22;
                labels["designOpt" + option].resizeTextMinSize = 14;
            }
            MakeButton("designAction", "", new Vector2(0f, -150f), new Vector2(600f, 88f), DesignAction, false, Teal, false, card);
            ModalLabel("designHint", new Vector2(0f, -240f), new Vector2(760f, 50f), 22, Road, card);
            designPanel.SetActive(false);
        }

        private void OpenDesign(int shop)
        {
            if (shop < 0 || shop >= shops.Length) return;
            if (!shops[shop].state.unlocked) { Notice(DT("lockedShop")); return; }
            designShop = shop;
            designTab = CustomizeRules.Wall;
            designPreview = StyleOf(shop).choice[designTab];
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            selectedShop = shop;
            cameraController.ZoomToShop(shops[shop].center);
            designPanel.SetActive(true);
            designPanel.transform.SetAsLastSibling();
            RefreshDesign();
        }

        private void CloseDesign()
        {
            if (designShop >= 0) ApplyStyle(shops[designShop], StyleOf(designShop).choice);
            designShop = -1;
            designPanel.SetActive(false);
            RefreshAll();
        }

        private int[] PreviewChoice()
        {
            int[] choice = (int[])StyleOf(designShop).choice.Clone();
            choice[designTab] = designPreview;
            return choice;
        }

        private void RefreshDesign()
        {
            if (designPanel == null || !designPanel.activeSelf || designShop < 0) return;
            ShopRuntime shop = shops[designShop];
            ShopStyleSave style = StyleOf(designShop);
            ApplyStyle(shop, PreviewChoice());
            labels["designTitle"].text = DT("designTitle") + " · " + T(shop.titleKey);
            int charm = CustomizeRules.CharmPercent(style);
            labels["designCharm"].text = string.Format(DT("charm"), charm) + "  (" + charm + "/" + Mathf.RoundToInt((float)CustomizeRules.MaxBonus * 100f) + ")";
            for (int tab = 0; tab < CustomizeRules.CategoryCount; tab++)
            {
                labels["designTab" + tab].text = DT("tab" + tab);
                buttons["designTab" + tab].GetComponent<Image>().color = tab == designTab ? new Color(0.62f, 0.42f, 0.78f) : new Color(0.32f, 0.42f, 0.54f);
            }
            int count = CustomizeRules.OptionCounts[designTab];
            float gap = 12f;
            float width = Mathf.Min(178f, (780f - gap * (count - 1)) / count);
            float start = -((count - 1) * (width + gap)) * 0.5f;
            for (int option = 0; option < 8; option++)
            {
                Button button = buttons["designOpt" + option];
                bool shown = option < count;
                if (button.gameObject.activeSelf != shown) button.gameObject.SetActive(shown);
                if (!shown) continue;
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(start + option * (width + gap), 20f);
                rect.sizeDelta = new Vector2(width, 130f);
                Image image = button.GetComponent<Image>();
                bool paint = designTab == CustomizeRules.Wall;
                image.color = paint && option > 0 ? WallPaints[option] : new Color(0.995f, 0.99f, 0.955f);
                bool owned = CustomizeRules.Owns(style, designTab, option);
                string price = owned ? (style.choice[designTab] == option ? DT("inUse") : DT("owned"))
                    : CustomizeRules.IsDiamondItem(designTab, option) ? "◆ " + CustomizeRules.DiamondPrice(designTab, option)
                    : CustomizeRules.GoldPrice(shop.stationCosts, designTab, option).ToString("N0");
                labels["designOpt" + option].text = DT("opt" + designTab + "_" + option) + "\n" + price;
                labels["designOpt" + option].color = paint && option == 7 ? Color.white : Navy;
                bool picked = option == designPreview;
                button.GetComponent<Outline>().enabled = picked;
                rect.localScale = picked ? Vector3.one * 1.08f : Vector3.one;
            }
            bool previewOwned = CustomizeRules.Owns(style, designTab, designPreview);
            bool inUse = style.choice[designTab] == designPreview;
            Button action = buttons["designAction"];
            if (inUse) { labels["designAction"].text = DT("inUse"); action.interactable = false; action.GetComponent<Image>().color = new Color(0.55f, 0.62f, 0.66f); }
            else if (previewOwned) { labels["designAction"].text = DT("use"); action.interactable = true; action.GetComponent<Image>().color = Teal; }
            else if (CustomizeRules.IsDiamondItem(designTab, designPreview))
            {
                int gems = CustomizeRules.DiamondPrice(designTab, designPreview);
                labels["designAction"].text = string.Format(DT("buyFor"), DiamondCount(gems));
                action.interactable = true;
                action.GetComponent<Image>().color = new Color(0.36f, 0.55f, 0.92f);
            }
            else
            {
                long gold = CustomizeRules.GoldPrice(shop.stationCosts, designTab, designPreview);
                labels["designAction"].text = string.Format(DT("buyFor"), gold.ToString("N0") + " " + T("coins"));
                action.interactable = save.coins >= gold;
                action.GetComponent<Image>().color = Gold;
            }
            labels["designHint"].text = DT("designHint");
        }

        private void DesignAction()
        {
            if (designShop < 0) return;
            ShopRuntime shop = shops[designShop];
            ShopStyleSave style = StyleOf(designShop);
            if (!CustomizeRules.Owns(style, designTab, designPreview))
            {
                if (CustomizeRules.IsDiamondItem(designTab, designPreview))
                {
                    int gems = CustomizeRules.DiamondPrice(designTab, designPreview);
                    if (save.diamonds < gems) { CloseDesign(); OpenStore(); return; }
                    save.diamonds -= gems;
                }
                else if (!Spend(CustomizeRules.GoldPrice(shop.stationCosts, designTab, designPreview))) return;
                CustomizeRules.Grant(style, designTab, designPreview);
                Celebrate();
                PlaySound(purchaseSound);
                Haptics.Purchase();
                Notice(DT("designBought") + "  +" + CustomizeRules.CharmPercent(style) + "%");
            }
            style.choice[designTab] = designPreview;
            Save();
            RefreshAll();
            RefreshDesign();
        }

        // ================= UI: bazaar layout =================

        private void BuildLayoutPanel()
        {
            layoutPanel = ModalCard("Bazaar layout", new Vector2(800f, 900f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 385f), new Vector2(760f, 92f));
            StyleRibbonHeader(card, new Color(0.20f, 0.58f, 0.50f));
            ModalLabel("layoutTitle", new Vector2(0f, 385f), new Vector2(640f, 60f), 36, Color.white, card);
            ModalLabel("layoutHint", new Vector2(0f, 310f), new Vector2(720f, 50f), 24, Navy, card);
            ModalLabel("layoutBack", new Vector2(0f, 255f), new Vector2(700f, 36f), 22, Road, card);
            // Back lane on top, main street below, as the camera sees the town.
            RectTransform street = UiImage("Layout street", card, new Vector2(0f, -150f), new Vector2(740f, 46f), RoundedUiSprite(), new Color(0.34f, 0.40f, 0.45f));
            street.GetComponent<Image>().type = Image.Type.Sliced;
            ModalLabel("layoutMain", new Vector2(0f, -150f), new Vector2(700f, 40f), 22, Color.white, card);
            RectTransform lane = UiImage("Layout lane", card, new Vector2(0f, 35f), new Vector2(740f, 26f), RoundedUiSprite(), new Color(0.91f, 0.82f, 0.66f));
            lane.GetComponent<Image>().type = Image.Type.Sliced;
            for (int plot = 0; plot < CustomizeRules.PlotCount; plot++)
            {
                int p = plot;
                float x = -240f + (plot % 3) * 240f;
                float y = plot < 3 ? -55f : 140f;
                MakeButton("plotTile" + plot, "", new Vector2(x, y), new Vector2(224f, 150f), () => TapPlot(p), false, Color.white, false, card);
                labels["plotTile" + plot].resizeTextMaxSize = 26;
                RectTransform closedIcon = UiPart("Closed plot indicator", buttons["plotTile" + plot].transform,
                    new Vector2(-76f, 46f), new Vector2(38f, 38f), UiArtIcon("hardhat"), Color.white);
                closedIcon.GetComponent<Image>().raycastTarget = false;
            }
            MakeButton("layoutApply", "", new Vector2(0f, -250f), new Vector2(620f, 84f), ApplyLayout, false, Teal, false, card);
            MakeButton("layoutReset", "", new Vector2(-160f, -350f), new Vector2(300f, 66f), () => { pendingLayout = (int[])CustomizeRules.DefaultLayout.Clone(); pickedPlot = -1; RefreshLayout(); }, false, new Color(0.45f, 0.52f, 0.60f), false, card);
            MakeButton("layoutCancel", "", new Vector2(160f, -350f), new Vector2(300f, 66f), () => layoutPanel.SetActive(false), false, Coral, false, card);
            layoutPanel.SetActive(false);
        }

        private void OpenLayout()
        {
            pendingLayout = (int[])save.plotOf.Clone();
            pickedPlot = -1;
            if (cityPanel != null) cityPanel.SetActive(false);
            layoutPanel.SetActive(true);
            layoutPanel.transform.SetAsLastSibling();
            RefreshLayout();
        }

        private void TapPlot(int plot)
        {
            if (pickedPlot < 0) { pickedPlot = plot; Haptics.Tap(); }
            else if (pickedPlot == plot) pickedPlot = -1;
            else
            {
                CustomizeRules.SwapPlots(pendingLayout, pickedPlot, plot);
                pickedPlot = -1;
                PlaySound(purchaseSound);
                Haptics.Tap();
            }
            RefreshLayout();
        }

        private void RefreshLayout()
        {
            if (layoutPanel == null || !layoutPanel.activeSelf) return;
            labels["layoutTitle"].text = DT("layoutTitle");
            labels["layoutBack"].text = DT("backLane");
            labels["layoutMain"].text = DT("mainStreet");
            labels["layoutHint"].text = pickedPlot >= 0
                ? string.Format(DT("layoutPicked"), BusinessName(CustomizeRules.BusinessAt(pendingLayout, pickedPlot)))
                : DT("layoutHint");
            for (int plot = 0; plot < CustomizeRules.PlotCount; plot++)
            {
                int business = CustomizeRules.BusinessAt(pendingLayout, plot);
                bool open = BusinessOpen(business);
                Image image = buttons["plotTile" + plot].GetComponent<Image>();
                Color tint = BusinessColor(business);
                image.color = plot == pickedPlot ? new Color(1f, 0.80f, 0.25f) : open ? Color.Lerp(tint, Color.white, 0.25f) : Color.Lerp(tint, new Color(0.85f, 0.85f, 0.85f), 0.7f);
                buttons["plotTile" + plot].transform.localScale = plot == pickedPlot ? Vector3.one * 1.06f : Vector3.one;
                labels["plotTile" + plot].text = BusinessName(business) + (open ? "" : "\n" + DT("soon"));
                buttons["plotTile" + plot].transform.Find("Closed plot indicator").gameObject.SetActive(!open);
                labels["plotTile" + plot].color = plot == pickedPlot ? Navy : Color.white;
            }
            bool changed = !CustomizeRules.SameLayout(pendingLayout, save.plotOf);
            labels["layoutApply"].text = DT("apply");
            buttons["layoutApply"].interactable = changed;
            labels["layoutReset"].text = DT("reset");
            labels["layoutCancel"].text = DT("cancel");
        }

        // The town is rebuilt from the save, like a city move: routes, tills and signs follow the new plots.
        private void ApplyLayout()
        {
            if (!CustomizeRules.IsValidLayout(pendingLayout) || CustomizeRules.SameLayout(pendingLayout, save.plotOf)) return;
            save.plotOf = (int[])pendingLayout.Clone();
            save.pendingLayoutNotice = true;
            Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ================= entry rows =================

        private void AddCustomizeRows()
        {
            // Workshop card: one more row under the manager row.
            RectTransform card = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            const float extra = 92f;
            card.sizeDelta += new Vector2(0f, extra);
            foreach (RectTransform child in card) child.anchoredPosition += new Vector2(0f, extra * 0.5f);
            string lowestKey = buttons.ContainsKey("manager") ? "manager" : "night";
            float lowest = buttons[lowestKey].GetComponent<RectTransform>().anchoredPosition.y;
            Color purple = new Color(0.62f, 0.42f, 0.78f);
            MakeButton("designRow", "", new Vector2(0f, lowest - 90f), new Vector2(680f, 82f), () => OpenDesign(selectedShop), false, purple, false, card);
            StyleUpgradeRow("designRow", 3, purple);
            if (labels.ContainsKey("upgradeHint")) labels["upgradeHint"].rectTransform.anchoredPosition = new Vector2(0f, lowest - 168f);

            // City card: the bazaar layout row above the close button.
            RectTransform cityCard = cityPanel.transform.GetChild(0).GetComponent<RectTransform>();
            const float cityExtra = 84f;
            cityCard.sizeDelta += new Vector2(0f, cityExtra);
            foreach (RectTransform child in cityCard) child.anchoredPosition += new Vector2(0f, cityExtra * 0.5f);
            float close = buttons["cityClose"].GetComponent<RectTransform>().anchoredPosition.y;
            buttons["cityClose"].GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, close - cityExtra);
            MakeButton("layoutRow", "", new Vector2(0f, close - 6f), new Vector2(620f, 70f), OpenLayout, false, new Color(0.20f, 0.58f, 0.50f), false, cityCard);
            StyleUpgradeRow("layoutRow", 7, new Color(0.20f, 0.58f, 0.50f));
            if (save.pendingLayoutNotice)
            {
                save.pendingLayoutNotice = false;
                MarkSaveDirty();
                Notice(DT("layoutDone"));
            }
            RefreshCustomizeRows();
            MaybeStartAutoTour();
        }

        private void RefreshCustomizeRows()
        {
            if (labels.ContainsKey("designRow") && shops != null && selectedShop >= 0 && selectedShop < shops.Length)
            {
                bool workshop = selectedResaleStore < 0;
                if (buttons["designRow"].gameObject.activeSelf != workshop) buttons["designRow"].gameObject.SetActive(workshop);
                labels["designRow"].text = DT("designRow") + "  +" + CustomizeRules.CharmPercent(StyleOf(selectedShop)) + "%\n" + DT("designRowHint");
                buttons["designRow"].interactable = shops[selectedShop].state.unlocked;
            }
            if (labels.ContainsKey("layoutRow")) labels["layoutRow"].text = DT("layoutRow");
        }
    }
}
