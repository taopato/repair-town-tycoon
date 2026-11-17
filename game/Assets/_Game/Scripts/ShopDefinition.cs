using UnityEngine;

namespace RepairTown
{
    [CreateAssetMenu(fileName = "ShopDefinition", menuName = "Repair Town/Shop Definition")]
    public sealed class ShopDefinition : ScriptableObject
    {
        public string titleKey;
        public Color color;
        public float arrivalInterval;
        public float baseRepairSeconds;
        public int reward;
        public int baseQueueLimit;
        public int unlockCost;
        public int[] queueCosts;
        public int[] stationCosts;
        public int[] speedCosts;

        public ShopTuning ToTuning()
        {
            return new ShopTuning
            {
                arrivalSeconds = arrivalInterval, repairSeconds = baseRepairSeconds, reward = reward, unlockCost = unlockCost,
                stationCosts = stationCosts, speedCosts = speedCosts, queueCosts = queueCosts
            };
        }

        public bool IsValid(string expectedTitleKey)
        {
            return titleKey == expectedTitleKey && arrivalInterval > 0f && baseRepairSeconds > 0f && reward > 0 &&
                   baseQueueLimit > 0 && unlockCost >= 0 && queueCosts != null && queueCosts.Length == 2 &&
                   stationCosts != null && stationCosts.Length == 2 && speedCosts != null && speedCosts.Length == 3;
        }
    }
}
