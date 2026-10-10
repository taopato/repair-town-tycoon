using UnityEditor;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // Keep the source FBX colours when importing both licensed and original props.
    public sealed class RepairTownModelImporter : AssetPostprocessor
    {
        private bool IsGameModel => assetPath.StartsWith("Assets/_Game/Resources/KenneyFurniture/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/KenneyBuilding/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/OriginalModels/") ||
                                    assetPath.StartsWith("Assets/_Game/Resources/MiniCharacters/");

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
