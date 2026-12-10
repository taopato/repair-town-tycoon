using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // V43-C Açık Çarşı props, built once in the Editor from CC0 Kenney models; the player only instantiates them.
    // Every prefab stands on y = 0 with its footprint centred on the pivot; the front faces -Z (the park path).
    public static class BazaarArtBuilder
    {
        private const string ArtFolder = "Assets/_Game/Resources/BazaarArt";
        private const string MaterialFolder = ArtFolder + "/Materials";

        [MenuItem("Repair Town/Build Bazaar Art")]
        public static void Build()
        {
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            Material awningRed = Lit("Awning red", new Color(0.86f, 0.33f, 0.27f));
            Material awningCream = Lit("Awning cream", new Color(0.97f, 0.91f, 0.78f));
            Material post = Lit("Stall post", new Color(0.42f, 0.27f, 0.19f));
            Material counterTop = Lit("Counter top", new Color(0.93f, 0.70f, 0.30f));
            Material paving = Lit("Bazaar paving", new Color(0.86f, 0.76f, 0.60f));
            Material pavingEdge = Lit("Bazaar paving edge", new Color(0.74f, 0.63f, 0.49f));
            Material signGold = Lit("Sale sign", new Color(0.98f, 0.76f, 0.22f));
            Ghost("Ghost", new Color(1f, 1f, 1f, 0.55f));
            Ghost("Grid cell", new Color(1f, 0.98f, 0.9f, 0.45f));

            // Tea stall, 3 x 2 cells: bar counter with tea glasses and pastries under a striped awning.
            GameObject stall = new GameObject("Bazaar tea stall");
            Model(stall.transform, "KenneyFurniture/kitchenBar", "Counter middle", new Vector3(0f, 0.5f, -0.25f), new Vector3(1.1f, 1.0f, 0.62f), 180f);
            Model(stall.transform, "KenneyFurniture/kitchenBarEnd", "Counter west end", new Vector3(-1.05f, 0.5f, -0.25f), new Vector3(1.0f, 1.0f, 0.62f), 180f);
            Model(stall.transform, "KenneyFurniture/kitchenBarEnd", "Counter east end", new Vector3(1.05f, 0.5f, -0.25f), new Vector3(1.0f, 1.0f, 0.62f), 0f);
            Box(stall.transform, "Counter brass top", new Vector3(0f, 1.02f, -0.25f), new Vector3(3.0f, 0.05f, 0.66f), counterTop);
            Model(stall.transform, "KenneyFurniture/kitchenCoffeeMachine", "Tea urn", new Vector3(-0.85f, 1.27f, 0.05f), new Vector3(0.42f, 0.46f, 0.36f), 180f);
            for (int i = 0; i < 3; i++)
                Model(stall.transform, "KenneyFood/cupTea", "Tea glass " + i, new Vector3(-0.2f + i * 0.28f, 1.12f, -0.42f), new Vector3(0.16f, 0.17f, 0.16f), 0f);
            Model(stall.transform, "KenneyFood/plate", "Pastry plate", new Vector3(0.95f, 1.06f, -0.3f), new Vector3(0.42f, 0.04f, 0.42f), 0f);
            Model(stall.transform, "KenneyFood/donut", "Pastry ring", new Vector3(0.88f, 1.11f, -0.32f), new Vector3(0.2f, 0.08f, 0.2f), 20f);
            Model(stall.transform, "KenneyFood/croissant", "Pastry crescent", new Vector3(1.05f, 1.11f, -0.24f), new Vector3(0.22f, 0.09f, 0.14f), -30f);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(stall.transform, "Awning post front " + side, new Vector3(side * 1.42f, 1.15f, -0.86f), new Vector3(0.09f, 2.3f, 0.09f), post);
                Box(stall.transform, "Awning post back " + side, new Vector3(side * 1.42f, 1.15f, 0.82f), new Vector3(0.09f, 2.3f, 0.09f), post);
            }
            for (int stripe = 0; stripe < 6; stripe++)
            {
                GameObject panel = Box(stall.transform, "Awning stripe " + stripe, new Vector3(-1.25f + stripe * 0.5f, 2.36f, -0.05f),
                    new Vector3(0.5f, 0.07f, 1.95f), stripe % 2 == 0 ? awningRed : awningCream);
                panel.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }
            for (int flap = 0; flap < 6; flap++)
                Box(stall.transform, "Awning flap " + flap, new Vector3(-1.25f + flap * 0.5f, 2.08f, -1.0f), new Vector3(0.48f, 0.22f, 0.04f), flap % 2 == 0 ? awningRed : awningCream);
            Box(stall.transform, "Sign board", new Vector3(0f, 2.72f, -0.85f), new Vector3(1.3f, 0.36f, 0.06f), signGold);
            Model(stall.transform, "KenneyFood/cupTea", "Sign glass", new Vector3(0f, 2.72f, -0.92f), new Vector3(0.22f, 0.26f, 0.08f), 0f);
            Save(stall, "TeaStall");

            // Table, 2 x 2 cells: round table, two chairs and a tea glass.
            GameObject table = new GameObject("Bazaar table");
            Model(table.transform, "KenneyFurniture/tableRound", "Round table", new Vector3(0f, 0.38f, 0f), new Vector3(0.9f, 0.76f, 0.9f), 0f);
            Model(table.transform, "KenneyFurniture/chair", "Chair west", new Vector3(-0.68f, 0.46f, 0f), new Vector3(0.5f, 0.92f, 0.5f), 90f);
            Model(table.transform, "KenneyFurniture/chair", "Chair east", new Vector3(0.68f, 0.46f, 0f), new Vector3(0.5f, 0.92f, 0.5f), -90f);
            Model(table.transform, "KenneyFood/cupTea", "Table tea", new Vector3(0.1f, 0.84f, 0.05f), new Vector3(0.13f, 0.15f, 0.13f), 0f);
            Model(table.transform, "KenneyFood/cookie", "Table cookie", new Vector3(-0.15f, 0.78f, -0.1f), new Vector3(0.12f, 0.03f, 0.12f), 0f);
            Save(table, "TableSet");

            Single("KenneyFurniture/bench", "Bench", new Vector3(1.8f, 0.8f, 0.7f), 180f);
            Single("KenneyNature/tree_oak", "Tree", new Vector3(1.4f, 2.6f, 1.4f), 0f);
            GameObject flowers = new GameObject("Bazaar flower bed");
            Box(flowers.transform, "Bed soil", new Vector3(0f, 0.05f, 0f), new Vector3(0.9f, 0.1f, 0.9f), pavingEdge);
            Model(flowers.transform, "KenneyNature/flower_redA", "Red flowers", new Vector3(-0.2f, 0.3f, -0.15f), new Vector3(0.42f, 0.42f, 0.42f), 0f);
            Model(flowers.transform, "KenneyNature/flower_yellowA", "Yellow flowers", new Vector3(0.2f, 0.3f, 0.15f), new Vector3(0.42f, 0.42f, 0.42f), 40f);
            Model(flowers.transform, "KenneyNature/flower_purpleA", "Purple flowers", new Vector3(0.18f, 0.28f, -0.2f), new Vector3(0.34f, 0.36f, 0.34f), 80f);
            Save(flowers, "Flowers");
            Single("KenneyFurniture/pottedPlant", "Planter", new Vector3(0.7f, 1.1f, 0.7f), 0f);
            GameObject lamp = new GameObject("Bazaar lamp");
            Box(lamp.transform, "Lamp base", new Vector3(0f, 0.08f, 0f), new Vector3(0.4f, 0.16f, 0.4f), post);
            Box(lamp.transform, "Lamp post", new Vector3(0f, 1.1f, 0f), new Vector3(0.1f, 2.0f, 0.1f), post);
            Model(lamp.transform, "KenneyFurniture/lampRoundFloor", "Lamp shade", new Vector3(0f, 2.15f, 0f), new Vector3(0.5f, 0.42f, 0.5f), 0f);
            Box(lamp.transform, "Lamp bracket", new Vector3(0f, 1.9f, 0f), new Vector3(0.36f, 0.06f, 0.06f), signGold);
            Save(lamp, "Lamp");

            GameObject tile = new GameObject("Bazaar path tile");
            Box(tile.transform, "Paving", new Vector3(0f, 0.03f, 0f), new Vector3(0.98f, 0.05f, 0.98f), paving);
            Box(tile.transform, "Paving joint", new Vector3(0f, 0.058f, 0f), new Vector3(0.06f, 0.006f, 0.9f), pavingEdge);
            Save(tile, "PathTile");

            GameObject cell = new GameObject("Bazaar grid cell");
            Box(cell.transform, "Cell", new Vector3(0f, 0.075f, 0f), new Vector3(0.86f, 0.01f, 0.86f), AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Grid cell.mat"));
            Save(cell, "GridCell");

            GameObject sign = new GameObject("Bazaar for-sale sign");
            Box(sign.transform, "Sign post", new Vector3(0f, 0.6f, 0f), new Vector3(0.1f, 1.2f, 0.1f), post);
            Box(sign.transform, "Sign board", new Vector3(0f, 1.25f, -0.06f), new Vector3(1.2f, 0.6f, 0.06f), signGold);
            Model(sign.transform, "KenneyNature/flower_yellowA", "Sign flowers", new Vector3(0.3f, 0.15f, 0f), new Vector3(0.3f, 0.3f, 0.3f), 0f);
            Save(sign, "ForSaleSign");
            AssetDatabase.SaveAssets();
            Debug.Log("Bazaar art built.");
        }

        private static void Single(string path, string name, Vector3 size, float yaw)
        {
            GameObject root = new GameObject("Bazaar " + name.ToLowerInvariant());
            Model(root.transform, path, name, new Vector3(0f, size.y * 0.5f, 0f), size, yaw);
            Save(root, name);
        }

        private static Material Lit(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Unlit see-through material for the placement ghost and the edit grid; the game tints it per renderer.
        private static Material Ghost(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static void Model(Transform parent, string path, string name, Vector3 position, Vector3 size, float yaw)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/" + path + ".fbx");
            if (source == null) throw new InvalidOperationException("Missing art model: " + path);
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, pivot.transform);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("No renderer in " + path);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            pivot.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, bounds.size.x), size.y / Mathf.Max(0.01f, bounds.size.y), size.z / Mathf.Max(0.01f, bounds.size.z));
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.position -= bounds.center - pivot.transform.position;
            pivot.transform.localPosition = position;
        }

        private static void Save(GameObject root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root, ArtFolder + "/" + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
