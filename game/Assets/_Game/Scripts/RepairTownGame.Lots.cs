using UnityEngine;

namespace RepairTown
{
    // A small trade emblem marks the construction fence. Unlock details live in
    // the focused lot action, so text does not float over the world.
    public sealed partial class RepairTownGame
    {
        private readonly Transform[] lotSignRoots = new Transform[6];

        // index 0-3: workshops, 4-5: resale stores.
        private void DressConstructionLot(Vector3 c, Transform lot, int index, Color accent)
        {
            Quaternion facing = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
            Transform root = new GameObject("Lot sign").transform;
            root.SetParent(lot, false);
            lotSignRoots[index] = root;
            // Mount the trade emblem on the fence at pedestrian height.
            root.position = c + new Vector3(-2.65f, 0.96f, -2.82f);
            root.rotation = facing;
            Sprite emblem = TradeArt.Badge(index < 4 ? index : index == 4 ? TradeGlyphs.Laptop : TradeGlyphs.Appliance, accent);
            GameObject face = new GameObject("Lot trade emblem", typeof(SpriteRenderer));
            face.transform.SetParent(root, false);
            face.transform.localScale = Vector3.one * (1.45f / emblem.bounds.size.x);
            face.GetComponent<SpriteRenderer>().sprite = emblem;
            if (index < 4) BuildTowerCrane(c + new Vector3(3.4f, 0f, 3.6f), lot);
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

    }
}
