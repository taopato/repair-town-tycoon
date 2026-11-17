using System;
using System.IO;
using RepairTown;
using UnityEditor;
using UnityEngine;

namespace RepairTown.EditorTools
{
    public static class ShopDefinitionBuilder
    {
        private const string Folder = "Assets/_Game/Resources/ShopDefinitions";

        [MenuItem("Repair Town/Create Missing Shop Definitions")]
        public static void CreateMissing()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            Ensure("appliances", new Color(0.93f, 0.44f, 0.33f), 9.5f, 12f, 15, 5, 0,
                new[] { 90, 220 }, new[] { 60, 140 }, new[] { 50, 100, 180 });
            Ensure("phones", new Color(0.22f, 0.69f, 0.67f), 11f, 18f, 30, 4, 250,
                new[] { 150, 300 }, new[] { 120, 240 }, new[] { 80, 160, 280 });
            Ensure("computers", new Color(0.52f, 0.48f, 0.77f), 15f, 24f, 55, 4, 650,
                new[] { 240, 480 }, new[] { 200, 380 }, new[] { 120, 240, 400 });
            Ensure("bicycles", new Color(0.38f, 0.62f, 0.42f), 19f, 30f, 85, 3, 5000,
                new[] { 420, 800 }, new[] { 380, 720 }, new[] { 220, 420, 700 });
            AssetDatabase.SaveAssets();
            Debug.Log("Shop definitions ready in " + Folder);
        }

        private static void Ensure(string key, Color color, float arrival, float repair, int reward,
            int queueLimit, int unlockCost, int[] queueCosts, int[] stationCosts, int[] speedCosts)
        {
            string path = Folder + "/" + key + ".asset";
            ShopDefinition existing = AssetDatabase.LoadAssetAtPath<ShopDefinition>(path);
            if (existing != null) return;
            if (File.Exists(path)) throw new InvalidOperationException("Shop definition path is occupied: " + path);
            ShopDefinition definition = ScriptableObject.CreateInstance<ShopDefinition>();
            definition.titleKey = key;
            definition.color = color;
            definition.arrivalInterval = arrival;
            definition.baseRepairSeconds = repair;
            definition.reward = reward;
            definition.baseQueueLimit = queueLimit;
            definition.unlockCost = unlockCost;
            definition.queueCosts = queueCosts;
            definition.stationCosts = stationCosts;
            definition.speedCosts = speedCosts;
            AssetDatabase.CreateAsset(definition, path);
        }
    }
}
