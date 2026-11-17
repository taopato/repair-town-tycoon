using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        // A named primitive drawn with a CC0 model instead; the primitive's position stays the anchor.
        private sealed class ArtSwap
        {
            public string[] models;
            public Vector3 size;
            public Vector3 offset;
            public float yaw;
            public bool uniform;
            public float bottomY = float.NaN;
        }

        private static ArtSwap Art(string[] models, Vector3 size = default, float bottomY = float.NaN, float yaw = 0f, bool uniform = false, Vector3 offset = default)
        {
            return new ArtSwap { models = models, size = size, bottomY = bottomY, yaw = yaw, uniform = uniform, offset = offset };
        }

        private static ArtSwap Art(string model, Vector3 size = default, float bottomY = float.NaN, float yaw = 0f, bool uniform = false, Vector3 offset = default)
        {
            return Art(new[] { model }, size, bottomY, yaw, uniform, offset);
        }

        private static Sprite candyButtonSprite;
        private static readonly string[] ParkTrees = { "KenneyNature/tree_default", "KenneyNature/tree_oak", "KenneyNature/tree_detailed", "KenneyNature/tree_fat" };
        private static readonly string[] BackTrees = { "KenneyNature/tree_small", "KenneyNature/tree_simple", "KenneyNature/tree_oak", "KenneyNature/tree_default" };
        private static readonly string[] Bushes = { "KenneyNature/plant_bush", "KenneyNature/plant_bushDetailed", "KenneyNature/plant_bushLarge" };
        private static readonly string[] Flowers = { "KenneyNature/flower_redA", "KenneyNature/flower_yellowA", "KenneyNature/flower_purpleA", "KenneyNature/flower_redB", "KenneyNature/flower_yellowB" };
        private static readonly string[] Rocks = { "KenneyNature/rock_smallA", "KenneyNature/rock_smallC" };
        private static readonly string[] Cars = { "KenneyCars/sedan", "KenneyCars/taxi", "KenneyCars/van", "KenneyCars/delivery", "KenneyCars/suv", "KenneyCars/hatchbackSports" };

        // Sizes are world metres (x, y, z) before yaw. bottomY puts the model's base on that height.
        private static readonly Dictionary<string, ArtSwap> ArtSwaps = new Dictionary<string, ArtSwap>
        {
            // Street and park
            { "Tree trunk", Art(ParkTrees, new Vector3(2.1f, 3.3f, 2.1f), 0.02f, 0f, true) },
            { "Flower bed foliage", Art(Bushes, new Vector3(1.0f, 0.65f, 0.8f), 0.02f, 0f, true) },
            { "Flower", Art(Flowers, new Vector3(0.38f, 0.5f, 0.38f), 0.02f, 0f, true) },
            // Workshop floor, entrance and ceiling
            { "Warm service area inset", Art("KenneyFurniture/rugRounded", new Vector3(3.9f, 0.02f, 2.22f), 0.192f) },
            { "Entrance welcome mat", Art("KenneyFurniture/rugDoormat") },
            { "Hanging light", Art("KenneyFurniture/lampSquareCeiling", new Vector3(0.5f, 0.75f, 0.5f), float.NaN, 0f, false, new Vector3(0f, 0.12f, 0f)) },
            { "Spare parts box", Art("KenneyFurniture/cardboardBoxClosed") },
            { "Sorted replacement part", Art("KenneyFurniture/cardboardBoxClosed") },
            { "Service lantern", Art("KenneyFurniture/lampWall", new Vector3(0.42f, 0.57f, 0.3f)) },
            // Reception counter of the phone, computer and bicycle workshops (front faces the street, -z)
            { "Counter body", Art("KenneyFurniture/kitchenCabinetDrawer", new Vector3(0.9f, 1.28f, 1.3f), 0.19f) },
            // Repair benches of the phone and computer workshops
            { "Bench top", Art("KenneyFurniture/desk", new Vector3(2.15f, 0.65f, 1.16f), 0.19f) },
            { "Desk lamp base", Art("KenneyFurniture/lampRoundTable", new Vector3(0.32f, 0.5f, 0.32f), 0.84f) },
            { "Parts trolley", Art("KenneyFurniture/sideTableDrawers") },
            // Waiting seats on the pavement face the workshop (+z), so the chair turns round
            { "Waiting bench seat", Art("KenneyFurniture/loungeChair", new Vector3(0.85f, 0.95f, 0.85f), 0.06f, 180f) },
            // Renovation pendant lights in the first workshop
            { "Pendant light shade", Art("KenneyFurniture/lampSquareCeiling", new Vector3(0.42f, 0.62f, 0.42f), float.NaN, 0f, false, new Vector3(0f, 0.16f, 0f)) },
        };

        // Parts that the models above already draw, or that only made sense as primitive details.
        private static readonly HashSet<string> HiddenParts = new HashSet<string>
        {
            "Clay planter", "Tree crown", "Tree canopy left", "Tree canopy right", "Tree canopy top", "Flower center",
            "Light cord", "Counter worktop", "Counter front inset", "Bench front trim", "Workbench leg", "Bench tool drawer",
            "Drawer knob", "Desk lamp arm", "Desk lamp shade", "Waiting bench back", "Organized parts shelf",
            "Pendant light cord", "Safety cone stripe"
        };

        // Cylinders with these names are drawn as cones.
        private static readonly HashSet<string> ConeParts = new HashSet<string> { "Safety cone" };

        // These boxes are resized every frame, so they stay unit cubes.
        private static readonly HashSet<string> SharpBoxes = new HashSet<string> { "Progress fill", "Progress background" };

        private static bool TryArtSwap(string name, Vector3 position, Vector3 primitiveSize, Transform parent, out GameObject result)
        {
            result = null;
            if (HiddenParts.Contains(name))
            {
                result = new GameObject(name);
                result.transform.SetParent(parent, false);
                result.transform.position = position;
                result.SetActive(false);
                return true;
            }
            if (!ArtSwaps.TryGetValue(name, out ArtSwap swap)) return false;
            string model = swap.models[Variant(position, swap.models.Length)];
            Vector3 size = swap.size == Vector3.zero ? primitiveSize : swap.size;
            result = PlaceSizedModel(model, name, position + swap.offset, size, swap.yaw, parent, swap.uniform, swap.bottomY);
            return result != null;
        }

        // Same position always picks the same variant, so rows look varied but stable between launches.
        private static int Variant(Vector3 position, int count)
        {
            if (count <= 1) return 0;
            int hash = Mathf.RoundToInt(position.x * 3.1f) * 31 + Mathf.RoundToInt(position.z * 1.7f) * 17;
            return Mathf.Abs(hash) % count;
        }

        // Props that give each later workshop its own trade. Offsets are from the shop centre; floor top is 0.19,
        // the reception counter top 1.47. Front-right (x 2.6..3.9, z -2.5..-0.8) and back-left (x -3.95..-2.95,
        // z 3.2..3.7) stay clear of benches, workers, customer paths and the pegboard above 1.4 m.
        private struct ShopProp
        {
            public int shop;
            public string model;
            public Vector3 offset;
            public Vector3 size;
            public float yaw;
            public float bottomY;
            public bool uniform;
        }

        private static ShopProp Prop(int shop, string model, Vector3 offset, Vector3 size, float bottomY, float yaw = 0f, bool uniform = false)
        {
            return new ShopProp { shop = shop, model = model, offset = offset, size = size, bottomY = bottomY, yaw = yaw, uniform = uniform };
        }

        private static readonly ShopProp[] ShopProps =
        {
            // Phone service: glass display case (phones are added on top), accessory cabinet, speaker on the counter
            Prop(1, "KenneyFurniture/tableGlass", new Vector3(3.25f, 0f, -1.45f), new Vector3(1.3f, 0.75f, 0.7f), 0.19f),
            Prop(1, "KenneyFurniture/bookcaseClosedWide", new Vector3(-3.45f, 0f, 3.45f), new Vector3(1.0f, 1.2f, 0.45f), 0.19f),
            Prop(1, "KenneyFurniture/speakerSmall", new Vector3(-3.7f, 0f, -1.1f), new Vector3(0.3f, 0.4f, 0.3f), 1.47f),
            // Computer repair: customer test desk with monitor and chair, closed rack, laptop on the counter
            Prop(2, "KenneyFurniture/deskCorner", new Vector3(3.2f, 0f, -1.35f), new Vector3(1.3f, 0.75f, 1.1f), 0.19f),
            Prop(2, "KenneyFurniture/computerScreen", new Vector3(3.35f, 0f, -1.15f), new Vector3(0.6f, 0.45f, 0.22f), 0.94f),
            Prop(2, "KenneyFurniture/chairDesk", new Vector3(3.1f, 0f, -2.15f), new Vector3(0.6f, 0.95f, 0.6f), 0.19f, 180f),
            Prop(2, "KenneyFurniture/bookcaseClosedWide", new Vector3(-3.45f, 0f, 3.45f), new Vector3(1.0f, 1.2f, 0.45f), 0.19f),
            Prop(2, "KenneyFurniture/laptop", new Vector3(-3.7f, 0f, -1.1f), new Vector3(0.55f, 0.3f, 0.4f), 1.47f),
            // Bicycle workshop: a rack of upright tyres and open parts shelving
            Prop(3, "KenneyCars/wheelDefault", new Vector3(2.9f, 0f, -1.5f), new Vector3(0.28f, 0.75f, 0.75f), 0.19f, 0f, true),
            Prop(3, "KenneyCars/wheelDefault", new Vector3(3.25f, 0f, -1.5f), new Vector3(0.28f, 0.75f, 0.75f), 0.19f, 0f, true),
            Prop(3, "KenneyCars/wheelDefault", new Vector3(3.6f, 0f, -1.5f), new Vector3(0.28f, 0.75f, 0.75f), 0.19f, 0f, true),
            Prop(3, "KenneyFurniture/bookcaseOpen", new Vector3(-3.45f, 0f, 3.45f), new Vector3(0.9f, 1.2f, 0.45f), 0.19f),
        };

        private void BuildShopIdentity(ShopRuntime shop)
        {
            Transform parent = shop.building.transform;
            foreach (ShopProp prop in ShopProps)
                if (prop.shop == shop.index)
                    PlaceSizedModel(prop.model, "Workshop identity prop", shop.center + prop.offset, prop.size, prop.yaw, parent, prop.uniform, prop.bottomY);
            if (shop.index == 1)
                for (int i = 0; i < 2; i++)
                    DisplayPhoneAt(shop.center + new Vector3(2.95f + i * 0.6f, 1.23f, -1.45f), i == 1, 1.2f, parent);
        }

        // Standing board on a locked lot: shop name and unlock price, turned towards the camera.
        private void BuildForSaleSign(ShopRuntime shop, Transform lot)
        {
            Transform sign = new GameObject("For sale sign").transform;
            sign.SetParent(lot, false);
            sign.position = shop.center + new Vector3(0f, 0f, -0.9f);
            Vector3 p = sign.position;
            for (int side = 0; side < 2; side++)
                Cylinder("Sale sign post", p + new Vector3(side == 0 ? -1.45f : 1.45f, 1.1f, 0.05f), new Vector3(0.08f, 1.0f, 0.08f), Navy, sign);
            SoftCube("Sale sign board", p + new Vector3(0f, 1.55f, 0f), new Vector3(3.6f, 1.3f, 0.12f), Cream, sign);
            SoftCube("Sale sign stripe", p + new Vector3(0f, 2.1f, -0.01f), new Vector3(3.6f, 0.22f, 0.14f), shop.color, sign);
            SignText(sign, p + new Vector3(0f, 1.72f, -0.08f), ShopSignText(shop.index), 0.075f, Navy);
            SignText(sign, p + new Vector3(0f, 1.22f, -0.08f), shop.unlockCost.ToString("N0") + " " + T("coins"), 0.06f, new Color(0.80f, 0.33f, 0.24f));
            sign.rotation = Quaternion.Euler(0f, CameraController.Yaw, 0f);
        }

        private void SignText(Transform parent, Vector3 position, string text, float characterSize, Color color)
        {
            GameObject label = new GameObject("Sale sign text", typeof(TextMesh));
            label.transform.SetParent(parent, false);
            label.transform.position = position;
            TextMesh mesh = label.GetComponent<TextMesh>();
            mesh.font = symbolFont;
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = characterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
        }

        // Fills the park behind the workshops and the verge in front of the street, and starts light traffic.
        private void BuildNeighbourhoodDressing()
        {
            Transform root = new GameObject("Neighbourhood dressing").transform;
            for (int k = -4; k <= 16; k++)
            {
                Vector3 p = new Vector3(-13.75f + 5.5f * k, 0f, 12.2f);
                PlaceSizedModel(BackTrees[Variant(p, BackTrees.Length)], "Back park tree", p, new Vector3(2.3f, 3.0f, 2.3f), k * 37f, root, true, 0.02f);
            }
            for (int k = -10; k <= 41; k++)
            {
                Vector3 p = new Vector3(-14f + 2.2f * k, 0f, 10.6f);
                PlaceSizedModel(Bushes[Variant(p, Bushes.Length)], "Park shrub", p, new Vector3(1.1f, 0.8f, 0.9f), k * 53f, root, true, 0.02f);
            }
            for (int k = -4; k <= 15; k++)
            {
                Vector3 p = new Vector3(-11f + 5.5f * k, 0f, 19.5f);
                PlaceSizedModel(BackTrees[Variant(p, BackTrees.Length)], "Deep park tree", p, new Vector3(2.6f, 3.4f, 2.6f), k * 29f, root, true, 0.02f);
            }
            for (int k = 0; k <= 17; k++)
            {
                Vector3 p = new Vector3(-40f + 6.5f * k, 0f, -15.5f);
                PlaceSizedModel(BackTrees[Variant(p, BackTrees.Length)], "Street-side tree", p, new Vector3(2.2f, 2.8f, 2.2f), k * 47f, root, true, 0.02f);
            }
            float[] rockX = { -8f, 6f, 19f, 31f, 45f };
            foreach (float x in rockX)
            {
                Vector3 p = new Vector3(x, 0f, 11.6f);
                PlaceSizedModel(Rocks[Variant(p, Rocks.Length)], "Park rock", p, new Vector3(0.6f, 0.4f, 0.6f), x * 9f, root, true, 0.02f);
            }
            for (int k = -7; k <= 56; k++)
            {
                Vector3 p = new Vector3(-24f + 1.8f * k, 0f, -11.0f);
                PlaceSizedModel(Bushes[Variant(p, Bushes.Length)], "Verge hedge", p, new Vector3(1.4f, 0.9f, 1.0f), k * 41f, root, true, 0.03f);
            }
            if (smokeMode) return;
            TrafficLoop traffic = root.gameObject.AddComponent<TrafficLoop>();
            for (int i = 0; i < 5; i++)
            {
                bool eastbound = i % 2 == 0;
                Vector3 p = new Vector3(-20f + i * 17f, 0f, eastbound ? -8.75f : -7.25f);
                // Kenney cars face +z; yaw 90 drives them towards +x.
                GameObject car = PlaceSizedModel(Cars[i % Cars.Length], "Passing car", p, new Vector3(1.4f, 1.3f, 2.5f), eastbound ? 90f : -90f, root, true, 0.05f);
                if (car != null) traffic.Add(car.transform, eastbound ? 3.2f : -2.6f);
            }
        }

        // White rounded button with a darker bottom lip; the Image colour tints both.
        private static Sprite CandyButtonSprite()
        {
            if (candyButtonSprite != null) return candyButtonSprite;
            const int size = 64;
            const float radius = 16f;
            const int lip = 6;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x - 0.5f, 0f, x - (size - radius) + 0.5f);
                float dy = Mathf.Max(radius - y - 0.5f, 0f, y - (size - radius) + 0.5f);
                float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                byte shade = (byte)(y < lip ? 178 : y > size - 4 ? 255 : 244);
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            candyButtonSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(18, 22, 18, 18));
            return candyButtonSprite;
        }
    }
}
