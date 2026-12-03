using UnityEngine;

namespace RepairTown
{
    // Locked lots read as building sites, not empty plots: an "opening soon" sign facing the camera
    // with the trade, and on workshop lots a yellow tower crane with a load on its hook.
    public sealed partial class RepairTownGame
    {
        private readonly TextMesh[] lotSignTrade = new TextMesh[6];
        private readonly TextMesh[] lotSignSoon = new TextMesh[6];
        private readonly string[] lotSignShown = new string[6];
        private readonly Transform[] lotSignRoots = new Transform[6];

        // index 0-3: workshops, 4-5: resale stores.
        private void DressConstructionLot(Vector3 c, Transform lot, int index, Color accent)
        {
            Quaternion facing = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
            Transform root = new GameObject("Lot sign").transform;
            root.SetParent(lot, false);
            lotSignRoots[index] = root;
            // Mount the permit on the front fence instead of suspending a
            // billboard high above the empty plot.
            root.position = c + new Vector3(-2.65f, 0.96f, -2.82f);
            root.rotation = facing;
            Sprite plaque = Resources.Load<Sprite>("SignArt/LotPlaque");
            if (plaque == null) throw new System.InvalidOperationException("Missing SignArt/LotPlaque sprite");
            GameObject face = new GameObject("Lot sign face", typeof(SpriteRenderer));
            face.transform.SetParent(root, false);
            face.transform.localScale = new Vector3(3.65f / plaque.bounds.size.x, 1.08f / plaque.bounds.size.y, 1f);
            face.GetComponent<SpriteRenderer>().sprite = plaque;
            lotSignTrade[index] = SignText(root, new Vector3(0f, 0.16f, -0.10f), Navy, root, false);
            lotSignSoon[index] = SignText(root, new Vector3(0f, -0.18f, -0.10f), new Color(0.30f, 0.43f, 0.38f), root, false);
            if (index < 4) BuildTowerCrane(c + new Vector3(3.4f, 0f, 3.6f), lot);
            RefreshLotSign(index);
        }

        private static void BuildTowerCrane(Vector3 foot, Transform parent)
        {
            Color yellow = new Color(0.99f, 0.76f, 0.18f), steel = new Color(0.36f, 0.40f, 0.44f);
            Cube("Crane base", foot + new Vector3(0f, 0.25f, 0f), new Vector3(1.4f, 0.5f, 1.4f), steel, parent);
            Cube("Crane mast", foot + new Vector3(0f, 4.75f, 0f), new Vector3(0.45f, 8.5f, 0.45f), yellow, parent);
            for (int band = 0; band < 6; band++)
                Cube("Crane mast band", foot + new Vector3(0f, 1.2f + band * 1.4f, 0f), new Vector3(0.52f, 0.08f, 0.52f), steel, parent);
            Cube("Crane cab", foot + new Vector3(0.45f, 9.2f, 0f), new Vector3(0.9f, 0.8f, 0.9f), Color.Lerp(yellow, Coral, 0.25f), parent);
            Cube("Crane cab window", foot + new Vector3(0.45f, 9.25f, -0.46f), new Vector3(0.6f, 0.4f, 0.04f), Navy, parent);
            Cube("Crane jib", foot + new Vector3(-3.6f, 9.75f, 0f), new Vector3(8.6f, 0.32f, 0.32f), yellow, parent);
            Cube("Crane counter jib", foot + new Vector3(1.8f, 9.75f, 0f), new Vector3(3.0f, 0.3f, 0.3f), yellow, parent);
            Cube("Crane counterweight", foot + new Vector3(2.9f, 9.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), steel, parent);
            Cube("Crane peak", foot + new Vector3(0f, 10.6f, 0f), new Vector3(0.25f, 1.4f, 0.25f), yellow, parent);
            // Load hanging from the hook.
            Cylinder("Crane cable", foot + new Vector3(-6.4f, 7.3f, 0f), new Vector3(0.03f, 2.35f, 0.03f), Navy, parent);
            Cube("Crane hook block", foot + new Vector3(-6.4f, 4.85f, 0f), new Vector3(0.36f, 0.3f, 0.3f), Coral, parent);
            Cube("Crane load", foot + new Vector3(-6.4f, 4.35f, 0f), new Vector3(1.2f, 0.35f, 0.8f), new Color(0.62f, 0.42f, 0.27f), parent);
        }

        private void RefreshLotSigns()
        {
            for (int i = 0; i < lotSignTrade.Length; i++) RefreshLotSign(i);
        }

        private void RefreshLotSign(int index)
        {
            if (lotSignTrade[index] == null) return;
            bool tr = save.language == "tr";
            string trade = index < 4
                ? (tr ? TurkishShopSigns : EnglishShopSigns)[index]
                : index == 4 ? (tr ? "İKİNCİ EL ELEKTRONİK" : "SECOND-HAND TECH") : (tr ? "İKİNCİ EL EŞYA" : "SECOND-HAND HOME");
            string soon = tr ? "YAKINDA AÇILIYOR" : "OPENING SOON";
            string key = trade + "|" + soon;
            if (lotSignShown[index] == key) return;
            lotSignShown[index] = key;
            System.Globalization.CultureInfo culture = tr ? new System.Globalization.CultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture;
            lotSignTrade[index].text = trade.ToUpper(culture);
            FitText(lotSignTrade[index], 2.75f, 0.33f);
            lotSignSoon[index].text = soon;
            FitText(lotSignSoon[index], 2.6f, 0.27f);
        }
    }
}
