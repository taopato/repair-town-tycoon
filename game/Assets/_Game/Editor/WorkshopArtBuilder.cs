using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // Generates authored assets once in the Editor. The player only instantiates prefabs.
    public static class WorkshopArtBuilder
    {
        private const string ArtFolder = "Assets/_Game/Resources/WorkshopArt";
        private const string MaterialFolder = ArtFolder + "/Materials";

        [MenuItem("Repair Town/Build Starter Workshop Dressing")]
        public static void BuildStarterDressing()
        {
            // Keep the central customer and worker lanes empty. This set belongs to
            // the starter interior only and disappears when the level-two art opens.
            GameObject dressing = new GameObject("Appliance workshop - starter dressing");
            Model(dressing.transform, "KenneyFurniture/bookcaseOpenLow", "Ready-to-repair parts shelf",
                new Vector3(3.4f, 0.9f, 3.35f), new Vector3(1.35f, 1.25f, 0.55f), 0f);
            Model(dressing.transform, "KenneyFurniture/radio", "Radio awaiting service",
                new Vector3(3.12f, 1.65f, 3.3f), new Vector3(0.43f, 0.3f, 0.36f), 0f);
            Model(dressing.transform, "KenneyFurniture/televisionVintage", "Television awaiting service",
                new Vector3(3.68f, 1.68f, 3.3f), new Vector3(0.5f, 0.44f, 0.4f), 0f);
            Model(dressing.transform, "KenneyFurniture/rugRounded", "Waiting nook rug",
                new Vector3(2.85f, 0.235f, -0.62f), new Vector3(1.55f, 0.025f, 1.55f), 0f);
            Model(dressing.transform, "KenneyFurniture/chairDesk", "Customer waiting chair",
                new Vector3(3.15f, 0.69f, -0.67f), new Vector3(0.7f, 0.92f, 0.7f), -25f);
            Model(dressing.transform, "KenneyFurniture/plantSmall1", "Waiting nook plant",
                new Vector3(3.8f, 0.56f, -1.65f), new Vector3(0.48f, 0.78f, 0.48f), 0f);
            Save(dressing, "ApplianceStarterDressing");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Repair Town/Build Appliance Workshop Art")]
        public static void Build()
        {
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            Material cream = Material("Porcelain", new Color(0.91f, 0.86f, 0.71f));
            Material teal = Material("Sea glass", new Color(0.20f, 0.64f, 0.62f));
            Material coral = Material("Coral enamel", new Color(0.82f, 0.57f, 0.45f));
            Material wood = Material("Warm walnut", new Color(0.46f, 0.29f, 0.20f));
            Material charcoal = Material("Charcoal", new Color(0.12f, 0.23f, 0.27f));
            Material gold = Material("Brass", new Color(0.91f, 0.68f, 0.27f));
            Material stone = Material("Foundation stone", new Color(0.70f, 0.65f, 0.57f));
            Material sage = Material("Workshop sage floor", new Color(0.68f, 0.75f, 0.71f));

            GameObject shell = new GameObject("Appliance workshop - modular shell");
            Box(shell.transform, "Raised foundation", new Vector3(0f, 0.01f, 0.9f), new Vector3(9.5f, 0.26f, 7.3f), stone);
            Box(shell.transform, "Starter floor", new Vector3(0f, 0.15f, 0.9f), new Vector3(9.2f, 0.08f, 7f), sage);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -2.3f : 2.3f;
                Model(shell.transform, "KenneyBuilding/wall-window-wide-square-detailed", "Modular window facade " + side,
                    new Vector3(x, 1.6f, 4.4f), new Vector3(0.32f, 3.2f, 4.6f), 90f);
                float edgeX = side == 0 ? -4.5f : 4.5f;
                Model(shell.transform, "KenneyBuilding/column", "Facade corner column " + side,
                    new Vector3(edgeX, 1.6f, 4.36f), new Vector3(0.42f, 3.2f, 0.42f), 0f);
                for (int segment = 0; segment < 3; segment++)
                    Model(shell.transform, "KenneyBuilding/wall-low", "Cutaway side wall " + side + "-" + segment,
                        new Vector3(side == 0 ? -4.45f : 4.45f, 0.75f, -0.3f + segment * 1.9f),
                        new Vector3(1.9f, 1.5f, 0.3f), 90f);
                Model(shell.transform, "KenneyBuilding/column", "Entry column " + side,
                    new Vector3(side == 0 ? -4.45f : 4.45f, 0.75f, -1.23f), new Vector3(0.4f, 1.5f, 0.4f), 0f);
            }
            Save(shell, "ApplianceShell");

            GameObject starter = new GameObject("Appliance workshop - starter fittings");
            Model(starter.transform, "KenneyFurniture/cardboardBoxOpen", "Unsorted parts crate", new Vector3(-3.4f, 0.46f, 2.0f), new Vector3(0.76f, 0.68f, 0.72f), 15f);
            Model(starter.transform, "KenneyFurniture/trashcan", "Old recycling bin", new Vector3(-3.7f, 0.46f, 2.8f), new Vector3(0.48f, 0.58f, 0.48f), 0f);
            Model(starter.transform, "KenneyFurniture/bookcaseOpenLow", "Second-hand parts rack", new Vector3(-3.5f, 0.89f, 3.45f), new Vector3(1.42f, 1.38f, 0.56f), 0f);
            Model(starter.transform, "KenneyFurniture/cardboardBoxClosed", "Incoming repairs", new Vector3(-3.12f, 0.43f, 2.70f), new Vector3(0.60f, 0.48f, 0.54f), -12f);
            Save(starter, "ApplianceLevel1");

            GameObject upgraded = new GameObject("Appliance workshop - restored interior");
            Box(upgraded.transform, "New porcelain floor", new Vector3(0f, 0.209f, 0.9f), new Vector3(8.85f, 0.025f, 6.58f), cream);
            for (int line = 0; line < 5; line++)
                Box(upgraded.transform, "Floor inlay " + line, new Vector3(-3.5f + line * 1.75f, 0.224f, 0.9f), new Vector3(0.065f, 0.008f, 6.48f), teal);
            Model(upgraded.transform, "KenneyFurniture/rugRounded", "Customer waiting rug", new Vector3(0f, 0.24f, -0.50f), new Vector3(2.10f, 0.03f, 2.55f), 0f);

            Box(upgraded.transform, "Restored facade crown", new Vector3(0f, 3.67f, 4.16f), new Vector3(9.1f, 0.22f, 0.42f), teal);
            Box(upgraded.transform, "Brass crown edge", new Vector3(0f, 3.80f, 4.14f), new Vector3(9.2f, 0.06f, 0.45f), gold);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -3.94f : 3.94f;
                Box(upgraded.transform, "Facade pilaster " + side, new Vector3(x, 2.43f, 4.08f), new Vector3(0.26f, 1.72f, 0.30f), cream);
                Box(upgraded.transform, "Pilaster capital " + side, new Vector3(x, 3.32f, 4.04f), new Vector3(0.45f, 0.16f, 0.45f), gold);
                Model(upgraded.transform, "KenneyFurniture/pottedPlant", "Ceramic entrance planter " + side,
                    new Vector3(side == 0 ? -3.8f : 3.8f, 0.62f, -1.62f), new Vector3(0.69f, 1.10f, 0.69f), 0f);
            }
            Model(upgraded.transform, "KenneyFurniture/bookcaseOpen", "Service shelving", new Vector3(-3.48f, 1.04f, 2.46f), new Vector3(1.12f, 1.70f, 0.55f), 0f);
            Model(upgraded.transform, "KenneyFurniture/televisionModern", "Restored display television", new Vector3(-3.45f, 2.05f, 2.45f), new Vector3(0.76f, 0.63f, 0.46f), 0f);
            Model(upgraded.transform, "KenneyFurniture/kitchenBlender", "Restored display blender", new Vector3(3.30f, 1.69f, 3.37f), new Vector3(0.42f, 0.54f, 0.42f), 0f);
            Model(upgraded.transform, "KenneyFurniture/loungeChair", "Customer waiting chair", new Vector3(3.28f, 0.72f, -0.98f), new Vector3(0.88f, 1.00f, 0.88f), -18f);
            Model(upgraded.transform, "KenneyFurniture/lampRoundFloor", "Waiting area standing lamp", new Vector3(3.94f, 1.08f, -0.48f), new Vector3(0.37f, 1.72f, 0.37f), 0f);
            Save(upgraded, "ApplianceLevel2");

            GameObject workbench = new GameObject("Appliance repair workbench");
            Model(workbench.transform, "KenneyFurniture/desk", "Joinery desk", new Vector3(0f, 0.43f, 0f), new Vector3(2.15f, 0.86f, 1.16f), 0f);
            Box(workbench.transform, "Coral work surface", new Vector3(0f, 0.87f, 0f), new Vector3(2.12f, 0.13f, 1.17f), coral);
            Model(workbench.transform, "KenneyFurniture/lampRoundTable", "Inspection lamp", new Vector3(-0.73f, 1.16f, 0.23f), new Vector3(0.37f, 0.56f, 0.37f), 0f);
            Save(workbench, "ApplianceDesk");

            GameObject reception = new GameObject("Appliance workshop - reception counter");
            Model(reception.transform, "KenneyFurniture/sideTableDrawers", "Reception cabinet",
                new Vector3(-3.7f, 0.69f, -1.1f), new Vector3(0.88f, 1.18f, 1.22f), 0f);
            Box(reception.transform, "Walnut counter top", new Vector3(-3.7f, 1.31f, -1.1f), new Vector3(0.98f, 0.10f, 1.30f), wood);
            Model(reception.transform, "KenneyFurniture/lampRoundTable", "Customer counter light",
                new Vector3(-3.68f, 1.62f, -1.10f), new Vector3(0.36f, 0.56f, 0.36f), 0f);
            Save(reception, "ApplianceReception");
            AssetDatabase.SaveAssets();
            Debug.Log("Appliance workshop art prefabs generated");
        }

        private static Material Material(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader missing");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.23f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Model(Transform parent, string path, string name, Vector3 position, Vector3 size, float yaw)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/" + path + ".fbx");
            if (source == null) throw new InvalidOperationException("Missing art model: " + path);
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, pivot.transform);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("No renderer in " + path);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            pivot.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, bounds.size.x), size.y / Mathf.Max(0.01f, bounds.size.y), size.z / Mathf.Max(0.01f, bounds.size.z));
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.position -= bounds.center;
            pivot.transform.localPosition = position;
            pivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void Save(GameObject root, string name)
        {
            string path = ArtFolder + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
