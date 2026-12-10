using System;
using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // The city around the workshop block. Tier 0 is a country town (fields, barn, windmill, roadside boards),
    // tier 1 a harbour town (apartments, hospital, newspaper, TV screen), tier 2 a metropolis (towers,
    // LED screens, airport). Everything here is decoration; ad surfaces switch to the player's logo
    // while a matching campaign runs.
    public sealed partial class RepairTownGame
    {
        private static readonly Dictionary<string, Material> cityMaterials = new Dictionary<string, Material>();
        private static Texture2D windowTexture;
        private readonly List<AdSurface> adSurfaces = new List<AdSurface>();
        private readonly List<Transform> windmillRotors = new List<Transform>();
        private Transform takeoffPlane;
        private float takeoffClock;
        private float nextAdRefresh;
        private int cityTier;

        private static readonly string[] GenericAds = { "COLA", "BANK", "PIZZA", "TRAVEL", "MILK", "MOBILE" };
        private static readonly Color[] GenericAdColors =
        {
            new Color(0.86f, 0.25f, 0.25f), new Color(0.22f, 0.45f, 0.75f), new Color(0.95f, 0.62f, 0.20f),
            new Color(0.30f, 0.65f, 0.75f), new Color(0.92f, 0.92f, 0.95f), new Color(0.45f, 0.35f, 0.75f)
        };

        private sealed class AdSurface
        {
            public CampaignKind[] kinds;
            public Renderer face;
            public Renderer logo;
            public TextMesh text;
            public float width;
            public float height;
            public int genericIndex;
            public bool ours;
            public bool initialised;
        }

        private void BuildCity()
        {
            Transform staticRoot = new GameObject("City static").transform;
            Transform liveRoot = new GameObject("City live").transform;
            BuildNeighbourStores(staticRoot, liveRoot);
            BuildCommonAdPlaces(staticRoot, liveRoot);
            if (cityTier == 0) BuildCountryTown(staticRoot, liveRoot);
            else if (cityTier == 1) BuildHarbourTown(staticRoot, liveRoot);
            else BuildMetropolis(staticRoot, liveRoot);
            if (cityTier > 0) BuildCityFrontage(staticRoot);
            StaticBatchingUtility.Combine(staticRoot.gameObject);
            cameraController.SetBounds(-26f, cityTier >= 2 ? 56f : 36f);
            RefreshAdSurfaces(true);
        }

        // ---------- shared pieces ----------

        private static readonly Vector3 CityFrontageCenter = new Vector3(5.5f, 0f, -17.4f);
        private static readonly Color[] DistrictPaving =
        {
            new Color(0.72f, 0.86f, 0.85f), new Color(0.78f, 0.84f, 0.66f),
            new Color(0.67f, 0.76f, 0.87f), new Color(0.87f, 0.93f, 0.98f),
            new Color(0.85f, 0.77f, 0.68f), new Color(0.82f, 0.77f, 0.64f)
        };

        private Color CityPaving()
        {
            int district = CityRules.District(save.cityIndex);
            if (district >= 0) return DistrictPaving[district];
            return cityTier == 0 ? Pavement : cityTier == 1 ? new Color(0.69f, 0.82f, 0.77f) : new Color(0.68f, 0.77f, 0.87f);
        }

        private Color CityAsphalt()
        {
            return cityTier == 0 ? Road : Color.Lerp(Road, CityPaving(), cityTier == 1 ? 0.21f : 0.10f);
        }

        private void BuildCityFrontage(Transform parent)
        {
            bool quay = cityTier == 1 || CityRules.District(save.cityIndex) == 0;
            string modelName = quay ? "HarbourQuay" : "MetroTerminal";
            GameObject model = Resources.Load<GameObject>("TownArt/" + modelName);
            if (model == null)
            {
                Debug.LogError("Missing city frontage: " + modelName);
                return;
            }

            GameObject frontage = Instantiate(model, CityFrontageCenter, Quaternion.identity, parent);
            frontage.name = modelName;
            Color paving = CityPaving();
            foreach (MeshRenderer renderer in frontage.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    Material source = materials[slot];
                    if (source == null) continue;
                    Color tint = source.name switch
                    {
                        "Quay" => paving,
                        "Glass" => Color.Lerp(paving, Teal, 0.50f),
                        "BoatRoof" when !quay => Color.Lerp(Teal, paving, 0.40f),
                        _ => source.color
                    };
                    materials[slot] = MaterialFor(tint);
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static Texture2D WindowTexture()
        {
            if (windowTexture != null) return windowTexture;
            const int size = 32;
            windowTexture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "City windows" };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool window = x >= 7 && x < 25 && y >= 9 && y < 27;
                bool sill = x >= 6 && x < 26 && y >= 7 && y < 9;
                bool shine = window && x - 7 < 6 && y - 9 > 10;
                Color32 c = window ? (shine ? new Color32(214, 232, 240, 255) : new Color32(132, 168, 194, 255)) : sill ? new Color32(205, 200, 190, 255) : new Color32(255, 255, 255, 255);
                pixels[y * size + x] = c;
            }
            windowTexture.SetPixels32(pixels);
            windowTexture.Apply(true);
            return windowTexture;
        }

        private static Material CityMaterial(Color tint, Vector2 tiling)
        {
            string key = ColorUtility.ToHtmlStringRGB(tint) + tiling.x.ToString("0") + "x" + tiling.y.ToString("0");
            if (cityMaterials.TryGetValue(key, out Material cached)) return cached;
            // Emissive window mask: dark by day, lit windows after dusk (TickSky sets the emission colour).
            Material material = NightMaterial(tint);
            material.mainTexture = WindowTexture();
            material.mainTextureScale = tiling;
            material.SetTexture("_EmissionMap", NightWindowMask());
            cityMaterials.Add(key, material);
            return material;
        }

        private static void DestroyCityMaterials()
        {
            foreach (Material material in cityMaterials.Values) if (material != null) Destroy(material);
            cityMaterials.Clear();
        }

        // A block with window rows, a ground-floor cornice and roof clutter. Towers over 20 m step back
        // for their top 30% and carry an antenna, so the skyline is not a row of boxes.
        private static GameObject CityBlock(Vector3 basePosition, Vector3 size, Color wall, float floorHeight, Transform parent, bool roofClutter = true)
        {
            bool stepped = size.y > 20f;
            float lower = stepped ? Mathf.Max(floorHeight, Mathf.Round(size.y * 0.7f / floorHeight) * floorHeight) : size.y;
            Color trim = Color.Lerp(wall, Navy, 0.35f);
            GameObject block = CityBox(basePosition, new Vector3(size.x, lower, size.z), wall, floorHeight, parent);
            SoftCube("City roof cap", basePosition + new Vector3(0f, lower + 0.08f, 0f), new Vector3(size.x + 0.25f, 0.16f, size.z + 0.25f), trim, parent);
            if (size.y >= 6f)
                SoftCube("City cornice", basePosition + new Vector3(0f, 3f, 0f), new Vector3(size.x + 0.2f, 0.22f, size.z + 0.2f), trim, parent);
            Vector3 roof = basePosition + new Vector3(0f, lower + 0.16f, 0f);
            if (stepped)
            {
                float upper = size.y - lower;
                Vector3 upperSize = new Vector3(size.x * 0.7f, upper, size.z * 0.7f);
                CityBox(roof, upperSize, Color.Lerp(wall, Color.white, 0.12f), floorHeight, parent);
                SoftCube("City roof cap", roof + new Vector3(0f, upper + 0.08f, 0f), new Vector3(upperSize.x + 0.2f, 0.16f, upperSize.z + 0.2f), trim, parent);
                Cylinder("City antenna", roof + new Vector3(size.x * 0.15f, upper + 2.2f, 0f), new Vector3(0.12f, 2.1f, 0.12f), new Color(0.75f, 0.76f, 0.78f), parent);
                Sphere("City antenna light", roof + new Vector3(size.x * 0.15f, upper + 4.4f, 0f), new Vector3(0.3f, 0.3f, 0.3f), new Color(1f, 0.35f, 0.3f), parent);
            }
            if (!roofClutter) return block;
            // Air-conditioning boxes on the (lower) roof and, on some low blocks, a water tank on legs.
            Color metal = new Color(0.72f, 0.74f, 0.76f);
            float ringX = stepped ? size.x * 0.42f : size.x * 0.25f;
            SoftCube("City roof unit", roof + new Vector3(-ringX, 0.3f, size.z * 0.3f), new Vector3(0.9f, 0.6f, 0.7f), metal, parent);
            if (!stepped || size.x * 0.15f > 1f)
                SoftCube("City roof unit", roof + new Vector3(ringX, 0.25f, -size.z * 0.32f), new Vector3(0.7f, 0.5f, 0.6f), metal, parent);
            if (!stepped && size.y >= 6f && Variant(basePosition, 2) == 0)
            {
                Vector3 tank = roof + new Vector3(size.x * 0.22f, 0f, size.z * 0.18f);
                for (int leg = 0; leg < 4; leg++)
                    Cylinder("City water tank leg", tank + new Vector3(leg % 2 == 0 ? -0.45f : 0.45f, 0.4f, leg < 2 ? -0.45f : 0.45f), new Vector3(0.08f, 0.4f, 0.08f), Navy, parent);
                Cylinder("City water tank", tank + new Vector3(0f, 1.45f, 0f), new Vector3(1.3f, 0.65f, 1.3f), new Color(0.62f, 0.45f, 0.32f), parent);
                Sphere("City water tank lid", tank + new Vector3(0f, 2.1f, 0f), new Vector3(1.35f, 0.35f, 1.35f), Color.Lerp(trim, Navy, 0.3f), parent);
            }
            return block;
        }

        private static GameObject CityBox(Vector3 basePosition, Vector3 size, Color wall, float floorHeight, Transform parent)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "City building";
            Destroy(block.GetComponent<Collider>());
            block.transform.SetParent(parent);
            block.transform.position = basePosition + new Vector3(0f, size.y * 0.5f, 0f);
            block.transform.localScale = size;
            int floors = Mathf.Max(1, Mathf.RoundToInt(size.y / floorHeight));
            int columns = Mathf.Max(1, Mathf.RoundToInt(size.x / 2.2f));
            block.GetComponent<Renderer>().sharedMaterial = CityMaterial(wall, new Vector2(columns, floors));
            return block;
        }

        // Two tilted slabs make a gable roof along x.
        private static void GableRoof(Vector3 top, Vector3 size, Color color, Transform parent)
        {
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1f : -1f;
                GameObject slab = SoftCube("City roof slab", top + new Vector3(0f, size.y * 0.5f, sign * size.z * 0.25f), new Vector3(size.x + 0.5f, 0.16f, size.z * 0.62f), color, parent);
                slab.transform.rotation = Quaternion.Euler(sign * 32f, 0f, 0f);
            }
        }

        private static void House(Vector3 basePosition, Vector3 size, Color wall, Color roof, Transform parent)
        {
            SoftCube("City house", basePosition + new Vector3(0f, size.y * 0.5f, 0f), size, wall, parent);
            GableRoof(basePosition + new Vector3(0f, size.y, 0f), new Vector3(size.x, size.z * 0.55f, size.z), roof, parent);
            SoftCube("City house door", basePosition + new Vector3(0f, 0.8f, -size.z * 0.5f - 0.03f), new Vector3(0.9f, 1.6f, 0.08f), new Color(0.45f, 0.30f, 0.22f), parent);
            for (int i = 0; i < 2; i++)
                SoftCube("City house window", basePosition + new Vector3(i == 0 ? -size.x * 0.28f : size.x * 0.28f, size.y * 0.6f, -size.z * 0.5f - 0.03f), new Vector3(0.9f, 0.8f, 0.08f), new Color(0.55f, 0.72f, 0.82f), parent);
        }

        private TextMesh WorldText(Transform parent, Vector3 position, string text, Color color, float width, float height)
        {
            GameObject label = new GameObject("City text", typeof(TextMesh));
            label.transform.SetParent(parent, false);
            label.transform.position = position;
            TextMesh mesh = label.GetComponent<TextMesh>();
            mesh.font = symbolFont;
            mesh.fontSize = 64;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            mesh.text = text;
            FitText(mesh, width, height);
            return mesh;
        }

        // TextMesh glyph metrics at fontSize 64 are wider than nominal characterSize.
        private static void FitText(TextMesh mesh, float width, float height)
        {
            string[] lines = mesh.text.Split('\n');
            int longest = 1;
            foreach (string line in lines) longest = Mathf.Max(longest, line.Length);
            float byWidth = width * 0.88f / (longest * 4.6f);
            float byHeight = height * 0.8f / (lines.Length * 5.5f);
            mesh.characterSize = Mathf.Min(byWidth, byHeight);
        }

        // A board facing the camera (south). Its face, text and logo disc switch between a city brand and the player's company.
        private void AdBoard(Vector3 center, Vector2 size, Transform staticParent, Transform liveParent, params CampaignKind[] kinds)
        {
            SoftCube("City ad frame", center + new Vector3(0f, 0f, 0.08f), new Vector3(size.x + 0.3f, size.y + 0.3f, 0.16f), Navy, staticParent);
            AdSurface surface = new AdSurface { kinds = kinds, width = size.x, height = size.y, genericIndex = adSurfaces.Count % GenericAds.Length };
            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
            face.name = "City ad face";
            Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(liveParent);
            face.transform.position = center + new Vector3(0f, 0f, -0.02f);
            face.transform.localScale = new Vector3(size.x, size.y, 0.05f);
            surface.face = face.GetComponent<Renderer>();
            GameObject logo = Sphere("City ad logo", center + new Vector3(-size.x * 0.36f, 0f, -0.08f), new Vector3(size.y * 0.5f, size.y * 0.5f, 0.05f), Coral, liveParent);
            surface.logo = logo.GetComponent<Renderer>();
            surface.text = WorldText(liveParent, center + new Vector3(size.x * 0.1f, 0f, -0.1f), "", Navy, size.x * 0.7f, size.y);
            adSurfaces.Add(surface);
        }

        private void BillboardOnPosts(Vector3 ground, Vector2 size, float clearance, Transform staticParent, Transform liveParent, params CampaignKind[] kinds)
        {
            for (int side = 0; side < 2; side++)
                Cylinder("City billboard post", ground + new Vector3(side == 0 ? -size.x * 0.35f : size.x * 0.35f, clearance * 0.5f, 0.1f), new Vector3(0.14f, clearance * 0.5f, 0.14f), new Color(0.40f, 0.43f, 0.46f), staticParent);
            AdBoard(ground + new Vector3(0f, clearance + size.y * 0.5f, 0f), size, staticParent, liveParent, kinds);
        }

        private void RefreshAdSurfaces(bool force)
        {
            DateTime now = DateTime.UtcNow;
            Color logoColor = LogoColors[Mathf.Clamp(save.logoColor, 0, LogoColors.Length - 1)];
            string company = string.IsNullOrEmpty(save.companyName) ? "REPAIR TOWN" : save.companyName.ToUpperInvariant();
            foreach (AdSurface surface in adSurfaces)
            {
                bool ours = false;
                foreach (CampaignKind kind in surface.kinds) ours |= CampaignRules.Active(save, kind, now);
                if (!force && surface.initialised && ours == surface.ours) continue;
                surface.initialised = true;
                surface.ours = ours;
                if (ours)
                {
                    surface.face.sharedMaterial = MaterialFor(Cream);
                    surface.logo.sharedMaterial = MaterialFor(logoColor);
                    surface.text.text = company;
                    surface.text.color = Navy;
                }
                else
                {
                    Color brand = GenericAdColors[surface.genericIndex];
                    surface.face.sharedMaterial = MaterialFor(brand);
                    surface.logo.sharedMaterial = MaterialFor(Color.Lerp(brand, Color.white, 0.55f));
                    surface.text.text = GenericAds[surface.genericIndex];
                    surface.text.color = brand.grayscale > 0.7f ? Navy : Color.white;
                }
                FitText(surface.text, surface.width * 0.7f, surface.height);
            }
        }

        private void TickCity(float dt)
        {
            TickAdBoardFlash();
            foreach (Transform rotor in windmillRotors) rotor.Rotate(0f, 0f, dt * 40f, Space.Self);
            foreach (AdSurface surface in adSurfaces)
                if (surface.ours) surface.logo.transform.localScale = new Vector3(surface.height * 0.5f, surface.height * 0.5f, 0.05f) * (1f + 0.08f * Mathf.Sin(Time.time * 4f));
            if (takeoffPlane != null)
            {
                // Taxi, take off over the runway, disappear, repeat every 30 s.
                takeoffClock = (takeoffClock + dt) % 30f;
                float t = takeoffClock;
                float z = 2f + t * t * 0.9f;
                float height = t < 6f ? 0.6f : 0.6f + (t - 6f) * (t - 6f) * 0.35f;
                takeoffPlane.position = new Vector3(58f, height, z);
                takeoffPlane.rotation = Quaternion.Euler(t < 6f ? 0f : -10f, 0f, 0f);
                takeoffPlane.gameObject.SetActive(t < 16f);
            }
            if (Time.unscaledTime < nextAdRefresh) return;
            nextAdRefresh = Time.unscaledTime + 0.5f;
            RefreshAdSurfaces(false);
        }

        // ---------- every city ----------

        // Neighbouring shops on both streets: the player's block sits in a real shopping street.
        private void BuildNeighbourStores(Transform staticRoot, Transform liveRoot)
        {
            string[][] names =
            {
                new[] { T("storeGrocer"), T("storeBakery"), T("storeBarber"), T("storeFlorist") },
                new[] { T("storeMarket"), T("storeCafe"), T("storePharmacy"), T("storeBoutique") },
                new[] { T("storeSupermarket"), T("storeCoffee"), T("storeFashion"), T("storeCinema") }
            };
            Color[] awnings = { new Color(0.86f, 0.35f, 0.35f), new Color(0.35f, 0.62f, 0.85f), new Color(0.95f, 0.70f, 0.30f), new Color(0.55f, 0.75f, 0.45f) };
            Vector3[] centers = { new Vector3(-16.5f, 0f, 1.4f), new Vector3(27.5f, 0f, 1.4f), new Vector3(-16.5f, 0f, 1.4f + RowSpacing), new Vector3(27.5f, 0f, 1.4f + RowSpacing) };
            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 c = centers[i];
                Color wall = Color.Lerp(awnings[i], Cream, 0.7f);
                SoftCube("Neighbour floor", c + new Vector3(0f, 0.1f, 0.9f), new Vector3(9.4f, 0.2f, 7.2f), new Color(0.80f, 0.77f, 0.70f), staticRoot);
                SoftCube("Neighbour back wall", c + new Vector3(0f, 1.9f, 4.4f), new Vector3(9.2f, 3.8f, 0.3f), wall, staticRoot);
                for (int side = 0; side < 2; side++)
                    SoftCube("Neighbour side wall", c + new Vector3(side == 0 ? -4.45f : 4.45f, 1.9f, 1.6f), new Vector3(0.3f, 3.8f, 5.7f), wall, staticRoot);
                SoftCube("Neighbour shop window", c + new Vector3(0f, 1.3f, -1.2f), new Vector3(8.6f, 2.0f, 0.12f), new Color(0.60f, 0.78f, 0.86f), staticRoot);
                SoftCube("Neighbour door", c + new Vector3(2.6f, 1.05f, -1.28f), new Vector3(1.3f, 2.1f, 0.1f), Navy, staticRoot);
                // Striped scalloped awning like the workshops', in the store's colour.
                for (int panel = 0; panel < 12; panel++)
                {
                    GameObject stripe = new GameObject("Neighbour awning panel", typeof(MeshFilter), typeof(MeshRenderer));
                    stripe.transform.SetParent(staticRoot);
                    stripe.transform.position = c + new Vector3(-4.4f + panel * 0.8f, 2.85f, -1.55f);
                    stripe.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.CurvedAwningPanel();
                    stripe.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(panel % 2 == 0 ? awnings[i] : Cream);
                }
                // Flat roof seen from above: light deck, a parapet in the store colour, plant, skylight and two units.
                SoftCube("Neighbour roof", c + new Vector3(0f, 3.9f, 1.6f), new Vector3(9.6f, 0.25f, 6.4f), new Color(0.88f, 0.86f, 0.81f), staticRoot);
                Color parapet = Color.Lerp(awnings[i], Navy, 0.18f);
                SoftCube("Neighbour roof parapet", c + new Vector3(0f, 4.17f, -1.5f), new Vector3(9.6f, 0.3f, 0.22f), parapet, staticRoot);
                SoftCube("Neighbour roof parapet", c + new Vector3(0f, 4.17f, 4.7f), new Vector3(9.6f, 0.3f, 0.22f), parapet, staticRoot);
                for (int side = 0; side < 2; side++)
                    SoftCube("Neighbour roof parapet", c + new Vector3(side == 0 ? -4.69f : 4.69f, 4.17f, 1.6f), new Vector3(0.22f, 0.3f, 6.4f), parapet, staticRoot);
                SoftCube("Neighbour roof unit", c + new Vector3(-2.7f, 4.3f, 2.9f), new Vector3(1.1f, 0.55f, 0.85f), new Color(0.78f, 0.80f, 0.82f), staticRoot);
                Cylinder("Neighbour roof fan", c + new Vector3(-2.7f, 4.6f, 2.9f), new Vector3(0.62f, 0.03f, 0.62f), new Color(0.36f, 0.40f, 0.44f), staticRoot);
                SoftCube("Neighbour roof unit", c + new Vector3(-1.2f, 4.25f, 3.3f), new Vector3(0.7f, 0.45f, 0.6f), new Color(0.78f, 0.80f, 0.82f), staticRoot);
                SoftCube("Neighbour skylight frame", c + new Vector3(1.8f, 4.1f, 1.8f), new Vector3(2.1f, 0.16f, 1.5f), Color.Lerp(parapet, Color.white, 0.4f), staticRoot);
                SoftCube("Neighbour skylight", c + new Vector3(1.8f, 4.16f, 1.8f), new Vector3(1.8f, 0.12f, 1.2f), new Color(0.55f, 0.78f, 0.88f), staticRoot);
                for (int plant = 0; plant < 3; plant++)
                    SoftCube("Neighbour roof planter", c + new Vector3(0.6f + plant * 1.25f, 4.2f, 4.2f), new Vector3(1.0f, 0.35f, 0.5f), new Color(0.42f, 0.64f, 0.38f), staticRoot);
                SoftCube("Neighbour sign", c + new Vector3(0f, 3.35f, -1.3f), new Vector3(5.2f, 0.75f, 0.14f), Cream, staticRoot);
                WorldText(staticRoot, c + new Vector3(0f, 3.35f, -1.4f), names[cityTier][i], Navy, 5.0f, 0.75f);
                PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "Neighbour shelf", c + new Vector3(-2.6f, 0.95f, 3.6f), new Vector3(2.4f, 1.5f, 0.7f), 0f, liveRoot);
                PlaceSizedModel("KenneyFurniture/pottedPlant", "Neighbour plant", c + new Vector3(4.0f, 0.75f, -1.9f), new Vector3(0.8f, 1.1f, 0.8f), 0f, liveRoot);
            }
        }

        // Ad places every city has: two roadside boards at the street ends, a raised board between the rows,
        // a newspaper kiosk, a flyer board and a radio mast.
        private void BuildCommonAdPlaces(Transform staticRoot, Transform liveRoot)
        {
            BillboardOnPosts(new Vector3(-31f, 0f, -3.0f), new Vector2(5.5f, 2.6f), 2.6f, staticRoot, liveRoot, CampaignKind.RoadBillboards, CampaignKind.CityScreens);
            BillboardOnPosts(new Vector3(41f, 0f, -3.0f), new Vector2(5.5f, 2.6f), 2.6f, staticRoot, liveRoot, CampaignKind.RoadBillboards, CampaignKind.CityScreens);
            BillboardOnPosts(new Vector3(2.75f, 0f, 7.3f), new Vector2(6.5f, 2.8f), 4.6f, staticRoot, liveRoot, CampaignKind.RoadBillboards, CampaignKind.CityScreens);
            // Newspaper kiosk with its front poster.
            Vector3 kiosk = new Vector3(-17.5f, 0f, -2.7f);
            SoftCube("Newspaper kiosk", kiosk + new Vector3(0f, 1.1f, 0.3f), new Vector3(1.8f, 2.2f, 1.2f), new Color(0.30f, 0.52f, 0.42f), staticRoot);
            SoftCube("Newspaper kiosk roof", kiosk + new Vector3(0f, 2.3f, 0.2f), new Vector3(2.1f, 0.18f, 1.5f), Navy, staticRoot);
            AdBoard(kiosk + new Vector3(0f, 1.25f, -0.35f), new Vector2(1.5f, 1.0f), staticRoot, liveRoot, CampaignKind.Newspaper);
            // Flyer notice board between the phone shop and the electronics store.
            Vector3 board = new Vector3(11.0f, 0f, -2.9f);
            Cylinder("Notice board post", board + new Vector3(0f, 0.7f, 0.1f), new Vector3(0.1f, 0.7f, 0.1f), Navy, staticRoot);
            AdBoard(board + new Vector3(0f, 1.75f, 0f), new Vector2(1.3f, 0.9f), staticRoot, liveRoot, CampaignKind.Flyers);
            // Radio mast with its station sign.
            Vector3 mast = new Vector3(-31f, 0f, 24f);
            Cylinder("Radio mast", mast + new Vector3(0f, 6f, 0f), new Vector3(0.25f, 6f, 0.25f), new Color(0.75f, 0.32f, 0.30f), staticRoot);
            for (int ring = 1; ring <= 3; ring++)
                Cylinder("Radio mast ring", mast + new Vector3(0f, ring * 3f, 0f), new Vector3(0.8f, 0.05f, 0.8f), Cream, staticRoot);
            Sphere("Radio mast light", mast + new Vector3(0f, 12.2f, 0f), new Vector3(0.4f, 0.4f, 0.4f), new Color(1f, 0.35f, 0.3f), staticRoot);
            AdBoard(mast + new Vector3(0f, 2.4f, -0.6f), new Vector2(3.4f, 1.5f), staticRoot, liveRoot, CampaignKind.Radio);
        }

        // ---------- tier 0: country town ----------

        private void BuildCountryTown(Transform staticRoot, Transform liveRoot)
        {
            // A cheerful small town: pastel rows with shop-front windows, a clock-tower square in the middle.
            Color[] pastel =
            {
                new Color(0.98f, 0.80f, 0.70f), new Color(0.80f, 0.90f, 0.95f), new Color(0.99f, 0.91f, 0.66f), new Color(0.82f, 0.93f, 0.80f),
                new Color(0.93f, 0.82f, 0.94f), new Color(0.97f, 0.88f, 0.80f)
            };
            float[] rowX = { -38f, -15f, -8.5f, 9f, 15.5f, 23.5f, 46f };
            float[] rowHeight = { 8.4f, 6f, 8.4f, 8.4f, 6f, 8.4f, 6f };
            float[] rowWidth = { 9f, 6f, 6.5f, 6.5f, 6f, 8f, 9f };
            for (int i = 0; i < rowX.Length; i++)
                CityBlock(new Vector3(rowX[i], 0f, 36.5f), new Vector3(rowWidth[i], rowHeight[i], 7f), pastel[i % pastel.Length], 2.8f, staticRoot);
            BuildClockTower(new Vector3(0.3f, 0f, 35.5f), staticRoot);
            // Little square in front of the tower: paving, benches and two trees.
            SoftCube("Town square paving", new Vector3(0.3f, 0.06f, 31f), new Vector3(9f, 0.08f, 4.5f), new Color(0.86f, 0.80f, 0.70f), staticRoot);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -3.2f : 3.8f;
                PlaceSizedModel(ParkTrees[side + 1], "Town square tree", new Vector3(x, 0f, 31f), new Vector3(2.2f, 3.2f, 2.2f), side * 70f, liveRoot, true, 0.06f);
                PlaceSizedModel("KenneyFurniture/bench", "Town square bench", new Vector3(x + (side == 0 ? 1.8f : -1.8f), 0.44f, 29.6f), new Vector3(1.35f, 0.83f, 0.62f), 0f, liveRoot);
            }
            House(new Vector3(-31f, 0f, 2f), new Vector3(6f, 3.4f, 5f), new Color(0.95f, 0.88f, 0.70f), new Color(0.40f, 0.45f, 0.55f), staticRoot);
            House(new Vector3(-31f, 0f, 14f), new Vector3(5f, 3f, 4.5f), new Color(0.82f, 0.90f, 0.86f), new Color(0.62f, 0.30f, 0.25f), staticRoot);
            House(new Vector3(42f, 0f, 3f), new Vector3(6f, 3.4f, 5f), new Color(0.96f, 0.84f, 0.80f), new Color(0.35f, 0.40f, 0.48f), staticRoot);
            House(new Vector3(42f, 0f, 15f), new Vector3(5f, 3f, 4.5f), Cream, new Color(0.30f, 0.50f, 0.38f), staticRoot);
            // South of the main street: houses with front gardens instead of fields.
            float[] southX = { -36f, -10f, 2f, 14f, 26f };
            for (int i = 0; i < southX.Length; i++)
            {
                Vector3 home = new Vector3(southX[i], 0f, -21f);
                House(home, new Vector3(6f, 3.4f, 5f), pastel[(i + 2) % pastel.Length], i % 2 == 0 ? new Color(0.70f, 0.32f, 0.26f) : new Color(0.33f, 0.42f, 0.55f), staticRoot);
                SoftCube("Front garden", home + new Vector3(0f, 0.05f, -3.6f), new Vector3(6f, 0.06f, 2.2f), new Color(0.50f, 0.72f, 0.40f), staticRoot);
                PlaceSizedModel(Bushes[i % Bushes.Length], "Front garden bush", home + new Vector3(-2.2f, 0f, -3.6f), new Vector3(1.0f, 0.8f, 0.9f), i * 40f, liveRoot, true, 0.06f);
                PlaceSizedModel(Flowers[i % Flowers.Length], "Front garden flower", home + new Vector3(2.0f, 0f, -3.8f), new Vector3(0.45f, 0.55f, 0.45f), 0f, liveRoot, true, 0.06f);
            }
        }

        private void BuildWindmill(Vector3 basePosition, Transform staticRoot, Transform liveRoot)
        {
            Cylinder("Windmill tower", basePosition + new Vector3(0f, 4f, 0f), new Vector3(2.2f, 4f, 2.2f), Cream, staticRoot);
            SoftCube("Windmill cap", basePosition + new Vector3(0f, 8.4f, 0f), new Vector3(2.0f, 1.2f, 2.4f), new Color(0.55f, 0.30f, 0.25f), staticRoot);
            Transform rotor = new GameObject("Windmill rotor").transform;
            rotor.SetParent(liveRoot);
            rotor.position = basePosition + new Vector3(0f, 8.4f, -1.4f);
            for (int blade = 0; blade < 4; blade++)
            {
                GameObject sail = SoftCube("Windmill sail", rotor.position + new Vector3(0f, 2.1f, 0f), new Vector3(0.7f, 4.0f, 0.08f), new Color(0.96f, 0.94f, 0.88f), rotor);
                sail.transform.RotateAround(rotor.position, Vector3.forward, blade * 90f);
            }
            windmillRotors.Add(rotor);
        }

        // ---------- tier 1: harbour town ----------

        // Town landmark: a tall tower with clock faces towards the camera and a pointed roof.
        private static void BuildClockTower(Vector3 at, Transform parent)
        {
            Color stone = new Color(0.94f, 0.87f, 0.74f), trim = new Color(0.66f, 0.33f, 0.26f), roof = new Color(0.36f, 0.45f, 0.58f);
            SoftCube("Clock tower base", at + new Vector3(0f, 1.2f, 0f), new Vector3(4.2f, 2.4f, 4.2f), Color.Lerp(stone, trim, 0.25f), parent);
            SoftCube("Clock tower", at + new Vector3(0f, 7.2f, 0f), new Vector3(3.4f, 9.6f, 3.4f), stone, parent);
            SoftCube("Clock tower cornice", at + new Vector3(0f, 12.1f, 0f), new Vector3(4.0f, 0.4f, 4.0f), trim, parent);
            SoftCube("Clock tower belfry", at + new Vector3(0f, 13.2f, 0f), new Vector3(3.0f, 1.8f, 3.0f), Color.Lerp(stone, Color.white, 0.3f), parent);
            Cylinder("Clock tower spire", at + new Vector3(0f, 15.6f, 0f), new Vector3(3.6f, 1.5f, 3.6f), roof, parent);
            Sphere("Clock tower finial", at + new Vector3(0f, 17.3f, 0f), new Vector3(0.35f, 0.35f, 0.35f), new Color(1f, 0.80f, 0.30f), parent);
            // Faces on the two sides the camera sees (-z and -x).
            for (int face = 0; face < 2; face++)
            {
                Quaternion turn = face == 0 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f);
                Vector3 outward = face == 0 ? new Vector3(0f, 0f, -1.72f) : new Vector3(-1.72f, 0f, 0f);
                Vector3 centre = at + new Vector3(0f, 10.2f, 0f) + outward;
                Cylinder("Clock rim", centre, new Vector3(2.2f, 0.06f, 2.2f), trim, parent).transform.rotation = turn;
                Cylinder("Clock face", centre + outward * 0.03f, new Vector3(1.9f, 0.06f, 1.9f), Cream, parent).transform.rotation = turn;
                Vector3 front = outward.normalized * 0.12f;
                SoftCube("Clock hand", centre + front + new Vector3(0f, 0.3f, 0f), face == 0 ? new Vector3(0.12f, 0.6f, 0.04f) : new Vector3(0.04f, 0.6f, 0.12f), Navy, parent);
                SoftCube("Clock hand", centre + front + (face == 0 ? new Vector3(0.38f, 0f, 0f) : new Vector3(0f, 0f, 0.38f)), face == 0 ? new Vector3(0.76f, 0.08f, 0.04f) : new Vector3(0.04f, 0.08f, 0.76f), Navy, parent);
            }
        }

        private void BuildHarbourTown(Transform staticRoot, Transform liveRoot)
        {
            Color[] walls = { new Color(0.95f, 0.86f, 0.72f), new Color(0.82f, 0.88f, 0.92f), new Color(0.92f, 0.78f, 0.74f), new Color(0.86f, 0.90f, 0.80f) };
            float[] heights = { 9f, 13f, 11f, 16f, 10f, 14f };
            for (int i = 0; i < heights.Length; i++)
                CityBlock(new Vector3(i == 0 ? -35f : i == 5 ? 44f : -24f + i * 11f, 0f, 34f), new Vector3(9f, heights[i], 7f), walls[i % walls.Length], 3f, staticRoot);
            // The TV screen hangs on the tallest apartment block.
            AdBoard(new Vector3(9f, 10.5f, 30.3f), new Vector2(6.5f, 3.6f), staticRoot, liveRoot, CampaignKind.Television, CampaignKind.CityScreens);
            BuildHospital(new Vector3(-34f, 0f, 8f), staticRoot, liveRoot);
            BuildNewspaperOffice(new Vector3(44f, 0f, 7f), staticRoot, liveRoot);
            House(new Vector3(-39f, 0f, -21f), new Vector3(7f, 4f, 5f), walls[0], new Color(0.62f, 0.30f, 0.25f), staticRoot);
            House(new Vector3(44f, 0f, -21f), new Vector3(7f, 4f, 5f), walls[1], new Color(0.62f, 0.30f, 0.25f), staticRoot);
            BillboardOnPosts(new Vector3(20f, 10.2f, 31f), new Vector2(6f, 2.6f), 0.6f, staticRoot, liveRoot, CampaignKind.RoadBillboards, CampaignKind.CityScreens);
        }

        private void BuildHospital(Vector3 basePosition, Transform staticRoot, Transform liveRoot)
        {
            CityBlock(basePosition, new Vector3(12f, 10f, 10f), new Color(0.96f, 0.97f, 0.98f), 2.5f, staticRoot, false);
            SoftCube("Hospital cross", basePosition + new Vector3(0f, 8f, -5.1f), new Vector3(2.6f, 0.8f, 0.12f), new Color(0.88f, 0.20f, 0.22f), staticRoot);
            SoftCube("Hospital cross", basePosition + new Vector3(0f, 8f, -5.1f), new Vector3(0.8f, 2.6f, 0.12f), new Color(0.88f, 0.20f, 0.22f), staticRoot);
            WorldText(staticRoot, basePosition + new Vector3(0f, 5.8f, -5.15f), T("cityHospital"), new Color(0.88f, 0.20f, 0.22f), 9f, 1.2f);
            Cylinder("Helipad", basePosition + new Vector3(0f, 10.25f, 0f), new Vector3(6f, 0.05f, 6f), new Color(0.30f, 0.33f, 0.36f), staticRoot);
            WorldText(staticRoot, basePosition + new Vector3(0f, 10.35f, 0f), "H", Color.white, 3f, 3f).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            PlaceSizedModel("KenneyCars/ambulance", "Ambulance", basePosition + new Vector3(3f, 0f, -7.5f), new Vector3(1.6f, 1.9f, 3.2f), 90f, liveRoot, true, 0.05f);
        }

        private void BuildNewspaperOffice(Vector3 basePosition, Transform staticRoot, Transform liveRoot)
        {
            CityBlock(basePosition, new Vector3(10f, 12f, 8f), new Color(0.84f, 0.84f, 0.80f), 3f, staticRoot);
            SoftCube("Newspaper sign", basePosition + new Vector3(0f, 12.9f, -3.8f), new Vector3(8f, 1.4f, 0.2f), Navy, staticRoot);
            WorldText(staticRoot, basePosition + new Vector3(0f, 12.9f, -3.95f), T("cityNewspaper"), Cream, 7.6f, 1.4f);
            AdBoard(basePosition + new Vector3(0f, 6f, -4.2f), new Vector2(7f, 4f), staticRoot, liveRoot, CampaignKind.Newspaper);
        }

        // ---------- tier 2: metropolis ----------

        private void BuildMetropolis(Transform staticRoot, Transform liveRoot)
        {
            Color[] glass = { new Color(0.62f, 0.76f, 0.88f), new Color(0.72f, 0.80f, 0.86f), new Color(0.55f, 0.68f, 0.80f), new Color(0.80f, 0.84f, 0.90f) };
            float[] heights = { 32f, 48f, 26f, 56f, 38f, 30f, 44f };
            for (int i = 0; i < heights.Length; i++)
            {
                Vector3 b = new Vector3(i == 0 ? -37f : i == 6 ? -47f : -27f + i * 10f, 0f, 35f + (i % 2) * 4f);
                CityBlock(b, new Vector3(8f, heights[i], 8f), glass[i % glass.Length], 3.2f, staticRoot);
                // Every other tower carries an LED screen low enough to show in the frame.
                if (i % 2 == 1) AdBoard(b + new Vector3(0f, 9f, -4.25f), new Vector2(6.4f, 3.6f), staticRoot, liveRoot, CampaignKind.CityScreens, CampaignKind.Television);
            }
            BuildHospital(new Vector3(-34f, 0f, 8f), staticRoot, liveRoot);
            BuildNewspaperOffice(new Vector3(44f, 0f, 7f), staticRoot, liveRoot);
            CityBlock(new Vector3(-37f, 0f, -21f), new Vector3(10f, 5f, 6f), glass[0], 2.5f, staticRoot);
            CityBlock(new Vector3(46f, 0f, -21f), new Vector3(10f, 5f, 6f), glass[2], 2.5f, staticRoot);
            BuildAirport(new Vector3(58f, 0f, 24f), staticRoot, liveRoot);
            BillboardOnPosts(new Vector3(-12f, 0f, 29.5f), new Vector2(7f, 3f), 5f, staticRoot, liveRoot, CampaignKind.CityScreens, CampaignKind.RoadBillboards);
            BillboardOnPosts(new Vector3(20f, 0f, 29.5f), new Vector2(7f, 3f), 5f, staticRoot, liveRoot, CampaignKind.CityScreens, CampaignKind.Television);
        }

        private void BuildAirport(Vector3 center, Transform staticRoot, Transform liveRoot)
        {
            SoftCube("Runway", center + new Vector3(0f, 0.04f, 0f), new Vector3(7f, 0.05f, 48f), new Color(0.24f, 0.27f, 0.30f), staticRoot);
            for (int i = 0; i < 10; i++)
                SoftCube("Runway marking", center + new Vector3(0f, 0.08f, -21f + i * 4.6f), new Vector3(0.35f, 0.02f, 2.2f), Cream, staticRoot);
            CityBlock(center + new Vector3(-9f, 0f, 4f), new Vector3(6f, 4f, 16f), new Color(0.78f, 0.86f, 0.92f), 2f, staticRoot);
            Cylinder("Control tower", center + new Vector3(-9f, 6f, -10f), new Vector3(1.4f, 6f, 1.4f), Cream, staticRoot);
            SoftCube("Control tower cab", center + new Vector3(-9f, 12.6f, -10f), new Vector3(3.2f, 1.4f, 3.2f), new Color(0.45f, 0.65f, 0.80f), staticRoot);
            Airplane(center + new Vector3(-5f, 0.6f, 14f), 180f, staticRoot);
            takeoffPlane = Airplane(Vector3.zero, 0f, liveRoot).transform;
        }

        private static GameObject Airplane(Vector3 position, float yaw, Transform parent)
        {
            GameObject plane = new GameObject("Airplane");
            plane.transform.SetParent(parent);
            plane.transform.position = position;
            Color body = new Color(0.95f, 0.96f, 0.98f), accent = new Color(0.25f, 0.45f, 0.75f);
            SoftCube("Airplane body", position + new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 1.2f, 9f), body, plane.transform);
            SoftCube("Airplane wing", position + new Vector3(0f, 0.5f, 0.3f), new Vector3(10f, 0.2f, 1.8f), body, plane.transform);
            SoftCube("Airplane tail", position + new Vector3(0f, 1.6f, 4f), new Vector3(0.2f, 1.8f, 1.4f), accent, plane.transform);
            SoftCube("Airplane stabiliser", position + new Vector3(0f, 0.9f, 4.1f), new Vector3(3.6f, 0.15f, 1f), body, plane.transform);
            SoftCube("Airplane stripe", position + new Vector3(0f, 0.85f, 0f), new Vector3(1.25f, 0.18f, 8.4f), accent, plane.transform);
            plane.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return plane;
        }
    }
}
