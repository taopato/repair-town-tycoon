using UnityEditor;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // Keep the source FBX colours when importing both licensed and original props.
    public sealed class RepairTownModelImporter : AssetPostprocessor
    {
        [MenuItem("Repair Town/Reimport Nature And Rug Palette")]
        public static void ReimportNatureAndRugPalette()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Resources/KenneyNature" }))
            {
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                count++;
            }
            foreach (string name in new[] { "rugRounded", "rugDoormat" })
            {
                AssetDatabase.ImportAsset("Assets/_Game/Resources/KenneyFurniture/" + name + ".fbx", ImportAssetOptions.ForceUpdate);
                count++;
            }
            Debug.Log("Reimported nature and rug models: " + count);
        }

        private bool IsGameModel => assetPath.StartsWith("Assets/_Game/Resources/KenneyFurniture/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/KenneyBuilding/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/OriginalModels/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/MiniCharacters/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/KenneyNature/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/KenneyCars/");

        // Kenney emote balloons are loaded as sprites for the customers' speech bubbles.
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Game/Resources/Emotes/")) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        private void OnPreprocessModel()
        {
            if (!IsGameModel) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            bool character = assetPath.StartsWith("Assets/_Game/Resources/MiniCharacters/");
            // One shared skeleton supplies the three clips; the other meshes do not
            // need dozens of duplicate motion clips in every mobile build.
            importer.importAnimation = assetPath.EndsWith("character-male-a.fbx");
            if (character) importer.animationType = ModelImporterAnimationType.Generic;
            importer.addCollider = false;
            importer.importCameras = false;
            importer.importLights = false;
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (!IsGameModel) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            Color color = material.color;
            Texture texture = material.mainTexture;
            if (assetPath.StartsWith("Assets/_Game/Resources/KenneyFurniture/"))
            {
                switch (material.name.ToLowerInvariant())
                {
                    case "metaldark": color = new Color(0.11f, 0.17f, 0.22f); break;
                    case "metalmedium": color = new Color(0.39f, 0.48f, 0.52f); break;
                    case "metallight": color = new Color(0.83f, 0.86f, 0.84f); break;
                    case "metal": color = new Color(0.64f, 0.68f, 0.68f); break;
                    case "wood": color = new Color(0.55f, 0.34f, 0.23f); break;
                    case "glass": color = new Color(0.31f, 0.67f, 0.75f); break;
                    case "carpetwhite": color = new Color(0.94f, 0.91f, 0.80f); break;
                    case "carpet": color = new Color(0.79f, 0.69f, 0.55f); break;
                    case "carpetdarker": color = new Color(0.61f, 0.51f, 0.40f); break;
                }
            }
            else if (assetPath.StartsWith("Assets/_Game/Resources/KenneyNature/"))
            {
                switch (material.name.ToLowerInvariant())
                {
                    case "leafsgreen": color = new Color(0.30f, 0.61f, 0.42f); break;
                    case "grass": color = new Color(0.35f, 0.65f, 0.45f); break;
                }
            }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            if (assetPath.StartsWith("Assets/_Game/Resources/MiniCharacters/"))
            {
                Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/MiniCharacters/colormap.png");
                material.SetTexture("_BaseMap", texture != null ? texture : palette);
            }
            else if (assetPath.StartsWith("Assets/_Game/Resources/KenneyBuilding/") && material.name.ToLowerInvariant().Contains("colormap"))
            {
                Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/KenneyBuilding/colormap.png");
                material.SetTexture("_BaseMap", texture != null ? texture : palette);
            }
        }
    }
}
