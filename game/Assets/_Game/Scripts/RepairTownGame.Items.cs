using UnityEngine;

namespace RepairTown
{
    // How repair items look and how people hold them. Televisions are drawn here (flat screen, wooden
    // cabinet set, rabbit-ears set) with a cracked screen while broken and a bright picture once fixed.
    // Bulky items are carried in front with the screen or door facing out; small ones in one hand.
    public sealed partial class RepairTownGame
    {
        private static Material brokenScreenMaterial;
        private static Material fixedScreenMaterial;

        private static bool IsTelevision(ItemKind kind)
        {
            return kind == ItemKind.TelevisionModern || kind == ItemKind.TelevisionVintage || kind == ItemKind.TelevisionAntenna;
        }

        private static bool IsBulky(ItemKind kind)
        {
            return IsTelevision(kind) || kind == ItemKind.Microwave || kind == ItemKind.Washer || kind == ItemKind.FridgeSmall
                || kind == ItemKind.FridgeLarge || kind == ItemKind.Monitor;
        }

        private static bool IsPushed(ItemKind kind)
        {
            return kind == ItemKind.BicycleCity || kind == ItemKind.BicycleSport || kind == ItemKind.Scooter;
        }

        // In the arms: bulky items in front at chest height, turned so the screen or door faces back toward the camera
        // while the customer queues facing the shop; bikes pushed alongside, the rest in a hand.
        private static void HoldItem(Transform item, ItemKind kind)
        {
            if (IsPushed(kind))
            {
                item.localPosition = new Vector3(0.62f, 0.5f, 0.1f);
                item.localRotation = Quaternion.identity;
                item.localScale = Vector3.one;
                return;
            }
            bool bulky = IsBulky(kind);
            item.localPosition = bulky ? new Vector3(0f, 0.92f, 0.38f) : new Vector3(0.36f, 0.88f, 0.08f);
            item.localRotation = bulky ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            item.localScale = Vector3.one * (bulky ? 0.72f : HeldItemScale(kind));
        }

        // On the bench the front faces the customer side and the street.
        private static void PlaceOnBench(Transform item, ItemKind kind)
        {
            item.localPosition = Vector3.zero;
            item.localRotation = IsBulky(kind) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            item.localScale = Vector3.one * (IsBulky(kind) ? 1.15f : 1.35f * HeldItemScale(kind));
        }

        private static void SetItemScreen(Transform item, bool working)
        {
            Transform screen = item.Find("Item screen");
            if (screen == null) return;
            screen.GetComponent<Renderer>().sharedMaterial = working ? FixedScreenMaterial() : BrokenScreenMaterial();
        }

        // Front is +z; bottom sits at y -0.24 so the set centres on the holder like the imported models.
        private static Renderer BuildTelevision(ItemKind kind, Transform root)
        {
            Color shell, trim;
            Vector3 body, screenSize, screenAt;
            if (kind == ItemKind.TelevisionModern)
            {
                shell = new Color(0.86f, 0.87f, 0.90f); trim = new Color(0.62f, 0.64f, 0.68f);
                body = new Vector3(0.66f, 0.40f, 0.06f); screenSize = new Vector3(0.60f, 0.34f, 0.012f); screenAt = new Vector3(0f, 0.03f, 0.031f);
                Part("TV body", root, new Vector3(0f, 0.03f, 0f), body, shell);
                Part("TV bezel", root, new Vector3(0f, 0.03f, 0.028f), new Vector3(0.64f, 0.38f, 0.012f), new Color(0.12f, 0.13f, 0.16f));
                Part("TV neck", root, new Vector3(0f, -0.2f, -0.01f), new Vector3(0.05f, 0.08f, 0.03f), trim);
                Part("TV foot", root, new Vector3(0f, -0.24f, 0f), new Vector3(0.26f, 0.025f, 0.12f), trim);
            }
            else if (kind == ItemKind.TelevisionVintage)
            {
                shell = new Color(0.60f, 0.40f, 0.24f); trim = new Color(0.86f, 0.70f, 0.38f);
                body = new Vector3(0.56f, 0.40f, 0.36f); screenSize = new Vector3(0.32f, 0.27f, 0.012f); screenAt = new Vector3(-0.08f, 0.0f, 0.181f);
                Part("TV cabinet", root, new Vector3(0f, -0.02f, 0f), body, shell);
                Part("TV screen frame", root, new Vector3(-0.08f, 0f, 0.176f), new Vector3(0.37f, 0.32f, 0.012f), new Color(0.25f, 0.18f, 0.12f));
                for (int knob = 0; knob < 2; knob++)
                    SpherePart("TV knob", root, new Vector3(0.19f, 0.07f - knob * 0.12f, 0.185f), new Vector3(0.06f, 0.06f, 0.03f), trim);
                for (int leg = 0; leg < 4; leg++)
                    Part("TV leg", root, new Vector3(leg % 2 == 0 ? -0.23f : 0.23f, -0.24f, leg < 2 ? -0.13f : 0.13f), new Vector3(0.035f, 0.05f, 0.035f), new Color(0.35f, 0.24f, 0.15f));
            }
            else
            {
                shell = new Color(0.33f, 0.66f, 0.66f); trim = new Color(0.92f, 0.90f, 0.84f);
                body = new Vector3(0.46f, 0.38f, 0.36f); screenSize = new Vector3(0.30f, 0.25f, 0.012f); screenAt = new Vector3(-0.04f, 0.0f, 0.181f);
                Part("TV case", root, new Vector3(0f, -0.04f, 0f), body, shell);
                Part("TV screen frame", root, new Vector3(-0.04f, 0f, 0.176f), new Vector3(0.35f, 0.3f, 0.012f), trim);
                for (int grille = 0; grille < 3; grille++)
                    Part("TV speaker slot", root, new Vector3(0.18f, 0.06f - grille * 0.06f, 0.182f), new Vector3(0.06f, 0.015f, 0.01f), Navy);
                for (int side = -1; side <= 1; side += 2)
                {
                    Transform rod = Part("TV antenna", root, new Vector3(side * 0.07f, 0.28f, -0.04f), new Vector3(0.015f, 0.3f, 0.015f), new Color(0.75f, 0.76f, 0.78f)).transform;
                    rod.localRotation = Quaternion.Euler(0f, 0f, -side * 28f);
                }
                SpherePart("TV antenna base", root, new Vector3(0f, 0.15f, -0.04f), new Vector3(0.1f, 0.05f, 0.1f), Navy);
            }
            // A quad (it has texture coordinates, the rounded boxes do not), turned to face the front.
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Item screen";
            Destroy(screen.GetComponent<Collider>());
            screen.transform.SetParent(root, false);
            screen.transform.localPosition = screenAt + new Vector3(0f, 0f, 0.008f);
            screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            screen.transform.localScale = new Vector3(screenSize.x, screenSize.y, 1f);
            Renderer screenRenderer = screen.GetComponent<Renderer>();
            screenRenderer.sharedMaterial = BrokenScreenMaterial();
            screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Status LED in the corner of the front: red until repaired, then green.
            return SpherePart("Repair indicator", root, screenAt + new Vector3(screenSize.x * 0.5f - 0.03f, -screenSize.y * 0.5f - 0.025f, 0.01f), new Vector3(0.035f, 0.035f, 0.02f), new Color(0.94f, 0.33f, 0.27f)).GetComponent<Renderer>();
        }

        private static Material BrokenScreenMaterial()
        {
            if (brokenScreenMaterial != null) return brokenScreenMaterial;
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Cracked screen", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            Vector2 hit = new Vector2(40f, 38f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Dark glass with a few static bands and white cracks running out from the impact point.
                Color c = new Color(0.34f, 0.42f, 0.56f);
                if ((y / 4) % 7 == 2) c = Color.Lerp(c, new Color(0.65f, 0.25f, 0.55f), 0.35f);
                if ((y / 3) % 11 == 6) c = Color.Lerp(c, new Color(0.25f, 0.65f, 0.45f), 0.3f);
                Vector2 d = new Vector2(x, y) - hit;
                float angle = Mathf.Atan2(d.y, d.x);
                float ray = Mathf.Abs(Mathf.Sin(angle * 3.5f + d.magnitude * 0.05f));
                if (ray < 0.06f + 0.4f / Mathf.Max(1f, d.magnitude)) c = Color.Lerp(c, Color.white, 0.8f);
                if (d.magnitude < 2.2f) c = Color.white;
                pixels[y * size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            brokenScreenMaterial = new Material(MaterialFor(Color.white)) { mainTexture = texture };
            return brokenScreenMaterial;
        }

        private static Material FixedScreenMaterial()
        {
            if (fixedScreenMaterial != null) return fixedScreenMaterial;
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Working screen", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // A sunny picture: sky gradient, a sun and green hills.
                float t = y / (float)size;
                Color c = Color.Lerp(new Color(0.55f, 0.82f, 1f), new Color(0.25f, 0.55f, 0.95f), t);
                if (Vector2.Distance(new Vector2(x, y), new Vector2(46f, 46f)) < 7f) c = new Color(1f, 0.88f, 0.35f);
                float hill = 18f + 6f * Mathf.Sin(x * 0.12f) + 4f * Mathf.Sin(x * 0.31f + 1f);
                if (y < hill) c = Color.Lerp(new Color(0.35f, 0.75f, 0.40f), new Color(0.22f, 0.58f, 0.32f), (hill - y) / hill);
                pixels[y * size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            fixedScreenMaterial = NightMaterial(Color.white);
            fixedScreenMaterial.mainTexture = texture;
            fixedScreenMaterial.SetTexture("_EmissionMap", texture);
            fixedScreenMaterial.SetColor("_EmissionColor", new Color(0.45f, 0.45f, 0.45f));
            return fixedScreenMaterial;
        }
    }
}
