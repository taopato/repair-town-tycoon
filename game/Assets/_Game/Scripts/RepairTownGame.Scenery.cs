using UnityEngine;
using UnityEngine.Rendering;

namespace RepairTown
{
    // What the high camera sees around the town: woods of low-poly pines all round, and in the bigger
    // cities a skyline of blocks behind them. Simple generated meshes, combined into a few draw calls.
    public sealed partial class RepairTownGame
    {
        private void BuildFarScenery()
        {
            Transform root = new GameObject("Far scenery").transform;
            Color[] greens = { new Color(0.24f, 0.52f, 0.36f), new Color(0.30f, 0.60f, 0.40f), new Color(0.20f, 0.45f, 0.33f) };
            Color trunk = new Color(0.43f, 0.30f, 0.22f);
            // The middle of the map already has the town, its streets and the city of this tier.
            Rect town = new Rect(-46f, -27f, 130f, 73f);
            int seed = 7;
            for (float x = -96f; x <= 128f; x += 8.5f)
            for (float z = -58f; z <= 82f; z += 8.5f)
            {
                seed = seed * 1103515245 + 12345;
                float jx = ((seed >> 8) & 255) / 255f - 0.5f, jz = ((seed >> 16) & 255) / 255f - 0.5f;
                Vector3 p = new Vector3(x + jx * 5f, 0f, z + jz * 5f);
                if (p.x > town.xMin && p.x < town.xMax && p.z > town.yMin && p.z < town.yMax) continue;
                if (OnSideStreet(p.x, 8f)) continue; // the side streets run off the map
                if (p.x > -27f && p.x < 37f && p.z > -46f && p.z < -24f) continue; // the district south of the street
                if (Mathf.Abs(p.z + 8f) < 7f || Mathf.Abs(p.z - ParkWalkZ) < 3f) continue; // keep the main street and park path open
                bool city = cityTier > 0 && p.z > 52f && ((seed >> 4) & 3) == 0;
                if (city) { FarBlock(p, seed, root); continue; }
                if (((seed >> 12) & 3) == 0) continue;
                float height = 3.2f + ((seed >> 20) & 7) * 0.35f;
                Pine(p, height, greens[((seed >> 2) & 0xFFFF) % greens.Length], trunk, root);
            }
            StaticBatchingUtility.Combine(root.gameObject);
        }

        private static void Pine(Vector3 p, float height, Color green, Color trunk, Transform parent)
        {
            SoftCube("Pine trunk", p + new Vector3(0f, height * 0.15f, 0f), new Vector3(0.35f, height * 0.3f, 0.35f), trunk, parent).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int layer = 0; layer < 2; layer++)
            {
                float size = height * (layer == 0 ? 0.62f : 0.44f);
                GameObject cone = new GameObject("Pine crown", typeof(MeshFilter), typeof(MeshRenderer));
                cone.transform.SetParent(parent);
                cone.transform.position = p + new Vector3(0f, height * (layer == 0 ? 0.52f : 0.82f), 0f);
                cone.transform.localScale = new Vector3(size, height * 0.28f, size);
                cone.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
                cone.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(layer == 0 ? green : Color.Lerp(green, Color.white, 0.12f));
                cone.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void FarBlock(Vector3 p, int seed, Transform parent)
        {
            Color[] walls = { new Color(0.86f, 0.84f, 0.80f), new Color(0.72f, 0.80f, 0.88f), new Color(0.90f, 0.80f, 0.74f) };
            Color wall = walls[((seed >> 6) & 0xFFFF) % walls.Length];
            float height = 9f + ((seed >> 10) & 15) * 1.6f;
            Vector3 size = new Vector3(6f + ((seed >> 14) & 3), height, 6f + ((seed >> 18) & 3));
            CityBox(p, size, wall, 3f, parent);
            SoftCube("City roof cap", p + new Vector3(0f, height + 0.08f, 0f), new Vector3(size.x + 0.25f, 0.16f, size.z + 0.25f), Color.Lerp(wall, Navy, 0.35f), parent);
        }
    }
}
