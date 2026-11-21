using UnityEngine;

namespace RepairTown
{
    // A big sign on posts above each workshop, turned to face the camera, so from the town view every shop reads
    // at a glance: the company logo, the company name and the trade.
    public sealed partial class RepairTownGame
    {
        private readonly TextMesh[] roofSignName = new TextMesh[4];
        private readonly TextMesh[] roofSignTrade = new TextMesh[4];
        private readonly SpriteRenderer[] roofSignLogo = new SpriteRenderer[4];
        private readonly string[] roofSignShown = new string[4];
        private readonly SpriteRenderer[] roofSignCompany = new SpriteRenderer[4];

        private void BuildRoofSign(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            Quaternion facing = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
            Transform root = new GameObject("Roof sign").transform;
            root.SetParent(shop.building.transform, false);
            root.position = c + new Vector3(0f, 5.5f, 3.4f);
            root.rotation = facing;
            Transform parent = shop.building.transform;
            for (int side = 0; side < 2; side++)
                Cylinder("Roof sign post", c + new Vector3(side == 0 ? -2.2f : 2.2f, 4.3f, 3.95f), new Vector3(0.09f, 0.95f, 0.09f), Navy, parent);
            // Two-tone board: shop colour frame with a cream face, both turned to the camera.
            Board("Roof sign frame", root, Vector3.zero, new Vector3(6.6f, 2.0f, 0.14f), shop.color, parent);
            Board("Roof sign face", root, new Vector3(0f, 0f, -0.06f), new Vector3(6.25f, 1.68f, 0.06f), Cream, parent);
            // The company logo, baked once into a sprite (sprites render in every build without extra shaders).
            GameObject logo = new GameObject("Roof sign logo", typeof(SpriteRenderer));
            logo.transform.SetParent(parent, false);
            logo.transform.position = root.TransformPoint(new Vector3(-2.35f, 0f, -0.14f));
            logo.transform.rotation = root.rotation;
            roofSignLogo[shop.index] = logo.GetComponent<SpriteRenderer>();
            // The trade badge on the left says what the shop repairs; the company logo sits small at the top right.
            roofSignLogo[shop.index].sprite = TradeArt.Badge(shop.index, shop.color);
            roofSignRoot[shop.index] = root;
            GameObject company = new GameObject("Roof sign company logo", typeof(SpriteRenderer));
            company.transform.SetParent(parent, false);
            company.transform.position = root.TransformPoint(new Vector3(2.85f, 0.62f, -0.16f));
            company.transform.rotation = root.rotation;
            company.transform.localScale = Vector3.one * 0.36f;
            roofSignCompany[shop.index] = company.GetComponent<SpriteRenderer>();
            roofSignName[shop.index] = SignText(root, new Vector3(0.45f, 0.38f, -0.12f), Color.Lerp(shop.color, Navy, 0.55f), parent);
            roofSignTrade[shop.index] = SignText(root, new Vector3(0.55f, -0.34f, -0.12f), Navy, parent);
            RefreshRoofSign(shop.index);
        }

        // A primitive placed in the sign's plane; round ones are flat cylinders turned to face the camera.
        private static GameObject Board(string name, Transform root, Vector3 local, Vector3 size, Color color, Transform parent, bool round = false)
        {
            Vector3 at = root.TransformPoint(local);
            GameObject part = round
                ? Cylinder(name, at, new Vector3(size.x, size.z, size.y), color, parent)
                : SoftCube(name, at, size, color, parent);
            part.transform.rotation = round ? root.rotation * Quaternion.Euler(90f, 0f, 0f) : root.rotation;
            return part;
        }

        private TextMesh SignText(Transform root, Vector3 local, Color color, Transform parent)
        {
            GameObject label = new GameObject("Roof sign text", typeof(TextMesh));
            label.transform.SetParent(parent, false);
            label.transform.position = root.TransformPoint(local);
            label.transform.rotation = root.rotation;
            TextMesh mesh = label.GetComponent<TextMesh>();
            mesh.font = symbolFont;
            mesh.fontSize = 64;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            MeshRenderer renderer = label.GetComponent<MeshRenderer>();
            if (renderer != null && symbolFont != null) renderer.sharedMaterial = symbolFont.material;
            return mesh;
        }

        private static Sprite roofLogo;
        private static string roofLogoKey;

        // One baked logo shared by every sign; rebuilt only when the logo changes. 1.5 m across.
        private Sprite RoofLogoSprite()
        {
            string key = save.logoShape + "|" + save.logoColor + "|" + save.logoIcon;
            if (roofLogo != null && roofLogoKey == key) return roofLogo;
            if (roofLogo != null) { Destroy(roofLogo.texture); Destroy(roofLogo); }
            const int size = 256;
            Texture2D texture = LogoArt.RenderToTexture(save.logoShape, save.logoColor, save.logoIcon, size);
            roofLogo = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / 1.5f);
            roofLogoKey = key;
            return roofLogo;
        }

        private void RefreshRoofSigns()
        {
            for (int i = 0; i < roofSignName.Length; i++) RefreshRoofSign(i);
        }

        // Cheap when nothing changed: the text is only rebuilt when the name, language or logo colour differs.
        private void RefreshRoofSign(int index)
        {
            if (roofSignName[index] == null) return;
            string company = string.IsNullOrEmpty(save.companyName) ? T("title") : save.companyName;
            string trade = (save.language == "tr" ? TurkishShopSigns : EnglishShopSigns)[index];
            string key = company + "|" + trade + "|" + save.logoColor + "|" + save.logoShape + "|" + save.logoIcon;
            if (roofSignShown[index] == key) return;
            roofSignShown[index] = key;
            System.Globalization.CultureInfo culture = save.language == "tr" ? new System.Globalization.CultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture;
            roofSignName[index].text = company;
            FitText(roofSignName[index], 4.2f, 0.62f);
            roofSignTrade[index].text = trade.ToUpper(culture);
            FitText(roofSignTrade[index], 4.2f, 0.82f);
            if (roofSignCompany[index] != null) roofSignCompany[index].sprite = RoofLogoSprite();
        }
    }
}
