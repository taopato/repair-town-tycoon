using UnityEngine;

namespace RepairTown
{
    // Each business gets its own floor, wall feature and bench details, so the shops are not colour copies of one room.
    // The appliance workshop already uses its own prefabs and is left as it is.
    public sealed partial class RepairTownGame
    {
        private static readonly Color PhoneTile = new Color(0.88f, 0.91f, 0.90f);
        private static readonly Color ComputerTile = new Color(0.60f, 0.67f, 0.73f);
        private static readonly Color BicycleConcrete = new Color(0.70f, 0.71f, 0.68f);
        private static readonly Color Charcoal = new Color(0.16f, 0.20f, 0.24f);

        private static Color ShopFloorColor(int index)
        {
            return index == 1 ? PhoneTile : index == 2 ? ComputerTile : index == 3 ? BicycleConcrete : new Color(0.69f, 0.76f, 0.72f);
        }

        private void BuildShopInterior(ShopRuntime shop)
        {
            if (shop.index == 0) return;
            Vector3 c = shop.center;
            Transform root = new GameObject("Interior identity").transform;
            root.SetParent(shop.building.transform, false);
            if (shop.index == 1) BuildPhoneInterior(c, root);
            else if (shop.index == 2) BuildComputerInterior(c, root);
            else BuildBicycleInterior(c, root);
        }

        // Floor joints; ShowDecor hides them once the level 2 parquet covers the floor.
        private static void FloorJoints(Vector3 c, float step, Color color, Transform root)
        {
            Transform group = new GameObject("Floor joints").transform;
            group.SetParent(root, false);
            root = group;
            for (float x = -4.5f + step; x < 4.5f; x += step)
                Cube("Floor joint", c + new Vector3(x, 0.191f, 0.9f), new Vector3(0.035f, 0.004f, 6.9f), color, root);
            for (float z = -2.6f + step; z < 4.3f; z += step)
                Cube("Floor joint", c + new Vector3(0f, 0.191f, z), new Vector3(9.1f, 0.004f, 0.035f), color, root);
        }

        private static void BuildPhoneInterior(Vector3 c, Transform root)
        {
            FloorJoints(c, 1.5f, new Color(0.58f, 0.81f, 0.77f), root);
            // Phone case wall where the other shops hang their tool pegboard.
            SoftCube("Case wall panel", c + new Vector3(-2.8f, 1.92f, 4.17f), new Vector3(2.2f, 1.12f, 0.08f), new Color(0.97f, 0.97f, 0.95f), root);
            Color[] cases = { Coral, Teal, new Color(1f, 0.78f, 0.30f), Navy, new Color(0.95f, 0.56f, 0.66f), new Color(0.55f, 0.85f, 0.75f) };
            for (int row = 0; row < 2; row++)
            for (int column = 0; column < 6; column++)
                SoftCube("Phone case", c + new Vector3(-3.6f + column * 0.32f, 1.68f + row * 0.48f, 4.11f), new Vector3(0.24f, 0.42f, 0.035f), cases[(column + row * 3) % cases.Length], root);
        }

        private static void BuildComputerInterior(Vector3 c, Transform root)
        {
            FloorJoints(c, 1.2f, new Color(0.76f, 0.82f, 0.87f), root);
            // Two test monitors on a wall shelf, where the other shops hang their tool pegboard.
            SoftCube("Monitor shelf", c + new Vector3(-3.0f, 1.62f, 3.98f), new Vector3(1.9f, 0.07f, 0.42f), Charcoal, root);
            for (int screen = 0; screen < 2; screen++)
                PlaceSizedModel("KenneyFurniture/computerScreen", "Wall monitor", c + new Vector3(-3.47f + screen * 0.94f, 1.95f, 3.98f), new Vector3(0.85f, 0.56f, 0.28f), 0f, root, false, 1.655f);
            // A cyan LED strip along the front edge of the monitor shelf.
            GameObject strip = SoftCube("Shelf light strip", c + new Vector3(-3.0f, 1.6f, 3.76f), new Vector3(1.9f, 0.025f, 0.025f), new Color(0.35f, 0.85f, 0.92f), root);
            Renderer stripRenderer = strip.GetComponent<Renderer>();
            if (stripRenderer != null) stripRenderer.sharedMaterial = GlowMaterial(new Color(0.35f, 0.85f, 0.92f));
        }

        private static void BuildBicycleInterior(Vector3 c, Transform root)
        {
            FloorJoints(c, 2.2f, new Color(0.56f, 0.57f, 0.55f), root);
            // Spare tyres hanging from the top back rail (y 1.65), below the shop sign.
            for (int tyre = 0; tyre < 3; tyre++)
            {
                Vector3 at = c + new Vector3(-0.8f + tyre * 0.8f, 1.15f, 4.3f);
                Cube("Tyre hook", at + new Vector3(0f, 0.41f, 0.02f), new Vector3(0.04f, 0.2f, 0.04f), Navy, root);
                Cylinder("Hanging tyre", at, new Vector3(0.62f, 0.05f, 0.62f), new Color(0.16f, 0.17f, 0.19f), root).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Cylinder("Hanging tyre rim", at + new Vector3(0f, 0f, -0.01f), new Vector3(0.38f, 0.055f, 0.38f), new Color(0.78f, 0.80f, 0.82f), root).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        // Small tools beside the repair item (bench top 0.94 on the appliance desk, 0.84 on the phone and computer desks).
        // The three appliance benches differ, so the row does not look copied.
        private static void BuildBenchDetails(ShopRuntime shop, int index, Vector3 p, Transform station)
        {
            float top = shop.index == 0 ? 0.94f : 0.84f;
            if (shop.index == 0)
            {
                Vector3 at = p + new Vector3(-0.68f, top, -0.30f);
                if (index == 0)
                {
                    Cylinder("Cleaning spray", at + new Vector3(0f, 0.12f, 0f), new Vector3(0.09f, 0.12f, 0.09f), Teal, station);
                    SoftCube("Cleaning spray head", at + new Vector3(0.02f, 0.27f, 0f), new Vector3(0.08f, 0.06f, 0.12f), Navy, station);
                }
                else if (index == 1)
                {
                    SoftCube("Bench vice base", at + new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.06f, 0.18f), Navy, station);
                    SoftCube("Bench vice jaws", at + new Vector3(0f, 0.12f, -0.03f), new Vector3(0.22f, 0.12f, 0.08f), new Color(0.62f, 0.66f, 0.70f), station);
                }
                else PlaceSizedModel("KenneyFurniture/cardboardBoxOpen", "Parts box", at, new Vector3(0.32f, 0.22f, 0.28f), 12f, station, false, top);
            }
            else if (shop.index == 1)
            {
                SoftCube("Screw tray", p + new Vector3(-0.62f, top + 0.025f, -0.30f), new Vector3(0.38f, 0.05f, 0.26f), Navy, station);
                Color[] screws = { new Color(0.78f, 0.80f, 0.82f), new Color(1f, 0.78f, 0.30f), Coral };
                for (int part = 0; part < screws.Length; part++)
                    SoftCube("Screw compartment", p + new Vector3(-0.74f + part * 0.12f, top + 0.055f, -0.30f), new Vector3(0.09f, 0.012f, 0.18f), screws[part], station);
            }
            else if (shop.index == 2)
            {
                for (int drive = 0; drive < 2; drive++)
                    SoftCube("Spare drive", p + new Vector3(-0.62f, top + 0.03f + drive * 0.06f, -0.28f), new Vector3(0.26f, 0.05f, 0.34f), Charcoal, station);
                SoftCube("Drive label", p + new Vector3(-0.62f, top + 0.12f, -0.28f), new Vector3(0.14f, 0.004f, 0.12f), Cream, station);
                Cylinder("Cable coil", p + new Vector3(0.28f, top + 0.02f, -0.42f), new Vector3(0.22f, 0.02f, 0.22f), Teal, station);
            }
        }

        // The curved striped awning of the workshops, also used by the resale stores.
        private static void StripedAwning(Vector3 c, Color color, Transform parent)
        {
            SoftCube("Roof rim", c + new Vector3(0, 3.28f, 4.25f), new Vector3(9.6f, 0.34f, 0.72f), Color.Lerp(color, Color.white, 0.22f), parent);
            for (int panel = 0; panel < 12; panel++)
            {
                GameObject awning = new GameObject("Curved striped awning panel", typeof(MeshFilter), typeof(MeshRenderer));
                awning.transform.SetParent(parent);
                awning.transform.position = c + new Vector3(-4.4f + panel * 0.8f, 3.43f, 4.24f);
                awning.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.CurvedAwningPanel();
                awning.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(panel % 2 == 0 ? Color.Lerp(color, Cream, 0.15f) : Cream);
            }
        }
    }
}
