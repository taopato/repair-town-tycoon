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

        // v26 sign: a chunky game banner in the shop colour, the trade in big white outlined letters, the company
        // name on a cream ribbon over the top edge and the trade badge overlapping the left end.
        private void BuildRoofSign(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            Quaternion facing = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
            Transform root = new GameObject("Roof sign").transform;
            root.SetParent(shop.building.transform, false);
            root.position = c + new Vector3(0f, 4.55f, 3.65f);
            root.rotation = facing;
            Transform parent = shop.building.transform;
            SignPlate("Roof sign plate", root, new Vector2(5.4f, 1.25f), shop.color, parent, new Vector3(0.3f, 0f, 0f));
            BannerPlate("Roof sign ribbon", root, new Vector2(3.1f, 0.5f), new Vector3(0.45f, 0.66f, -0.05f), parent);
            GameObject logo = new GameObject("Roof sign logo", typeof(SpriteRenderer));
            logo.transform.SetParent(parent, false);
            logo.transform.position = root.TransformPoint(new Vector3(-2.42f, 0.02f, -0.14f));
            logo.transform.rotation = root.rotation;
            logo.transform.localScale = Vector3.one * 1.3f;
            roofSignLogo[shop.index] = logo.GetComponent<SpriteRenderer>();
            roofSignLogo[shop.index].sprite = TradeArt.Badge(shop.index, shop.color);
            roofSignRoot[shop.index] = root;
            roofSignCompany[shop.index] = null;
            roofSignName[shop.index] = SignText(root, new Vector3(0.45f, 0.66f, -0.1f), new Color(0.10f, 0.16f, 0.24f), parent, false);
            roofSignTrade[shop.index] = SignText(root, new Vector3(0.42f, -0.1f, -0.12f), Color.white, parent, true);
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
            return SignText(root, local, color, parent, color == Color.white);
        }

        private TextMesh SignText(Transform root, Vector3 local, Color color, Transform parent, bool outlined)
        {
            GameObject label = new GameObject("Roof sign text", typeof(TextMesh));
            label.transform.SetParent(parent, false);
            label.transform.position = root.TransformPoint(local);
            label.transform.rotation = root.rotation;
            TextMesh mesh = label.GetComponent<TextMesh>();
            Font signFont = headlineFont != null ? headlineFont : symbolFont;
            mesh.font = signFont;
            mesh.fontSize = 64;
            mesh.fontStyle = FontStyle.Normal;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            MeshRenderer renderer = label.GetComponent<MeshRenderer>();
            if (renderer != null && signFont != null) renderer.sharedMaterial = signFont.material;
            if (outlined) OutlinedText.Add(mesh, new Color(0.07f, 0.10f, 0.16f), 0.075f);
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
            FitText(roofSignName[index], 2.6f, 0.34f);
            roofSignTrade[index].text = trade.ToUpper(culture);
            FitText(roofSignTrade[index], 3.9f, 0.8f);
            if (roofSignCompany[index] != null) roofSignCompany[index].sprite = RoofLogoSprite();
        }
    }
}
