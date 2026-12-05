using System;

namespace RepairTown
{
    // Plain tuning numbers for one workshop; ShopDefinition assets convert to this so rules stay Unity-free.
    public struct ShopTuning
    {
        public float arrivalSeconds;
        public float repairSeconds;
        public int reward;
        public int unlockCost;
        public int[] stationCosts;
        public int[] speedCosts;
        public int[] queueCosts;
        public float averageItemBonus;
    }

    // One source of truth for live play, offline earnings and the balance simulator.
    public static class EconomyRules
    {
        public const int MaxSpeedLevel = 10;
        public const int MaxOfflineSeconds = 7200;
        public const double OfflineEfficiency = 0.25d;
        public const double SpeedCostGrowth = 1.6d;
        public const float DemandPerExtraStation = 0.35f;
        public const float DemandPerSpeedLevel = 0.12f;
        public const float DemandPerMasteryLevel = 0.05f;
        public const int DemandMasteryCap = 12;
        public static readonly int[] MissionRewards = { 30, 40, 60, 80, 100, 150, 200 };

        public static long ContractGoal(int tier) { return 10L + 5L * tier; }

        public static int ContractReward(int tier) { return 150 + 60 * tier; }

        // Speed levels past the asset's three hand-set prices continue on a steady curve.
        public static long SpeedCost(int[] costs, int level)
        {
            if (costs == null || costs.Length == 0) return long.MaxValue;
            if (level < costs.Length) return costs[level];
            return (long)Math.Round(costs[costs.Length - 1] * Math.Pow(SpeedCostGrowth, level - costs.Length + 1));
        }

        // A bigger, faster and better-known shop draws more customers, so capacity upgrades keep paying off.
        public static float DemandFactor(ShopSave shop)
        {
            return 1f + DemandPerExtraStation * (Math.Max(1, shop.stations) - 1) + DemandPerSpeedLevel * shop.speedLevel +
                   DemandPerMasteryLevel * Math.Min(shop.masteryLevel, DemandMasteryCap);
        }

        // Each extra crew member beyond the benches (they visibly work beside a busy bench).
        public const float HelperSpeedBonus = 0.25f;

        public static float RepairSpeedFactor(ShopSave shop, int workerSkill)
        {
            int helpers = Math.Max(0, shop.workers - shop.stations);
            return 1f + shop.speedLevel * 0.2f + workerSkill * 0.12f + helpers * HelperSpeedBonus;
        }

        public static long MasteryRewardBonus(int shopIndex, int masteryLevel)
        {
            return (long)masteryLevel * (shopIndex + 1) * 3L;
        }

        // Completed jobs per second when customers, staffed benches and repair speed are all accounted for.
        public static double JobsPerSecond(ShopSave shop, float arrivalSeconds, float repairSeconds)
        {
            if (shop == null || !shop.unlocked || arrivalSeconds <= 0f || repairSeconds <= 0f) return 0d;
            int staffed = Math.Min(shop.stations, shop.workers);
            double capacity = 0d;
            for (int i = 0; i < staffed; i++)
            {
                int skill = shop.workerSkills != null && i < shop.workerSkills.Length ? shop.workerSkills[i] : 0;
                capacity += RepairSpeedFactor(shop, skill) / repairSeconds;
            }
            return Math.Min(DemandFactor(shop) / arrivalSeconds, capacity);
        }

        public static long OfflineReward(ShopSave[] shops, ShopTuning[] tuning, double secondsAway)
        {
            if (secondsAway <= 0d || shops == null || tuning == null) return 0;
            double seconds = Math.Min(MaxOfflineSeconds, secondsAway);
            double perSecond = 0d;
            for (int i = 0; i < shops.Length && i < tuning.Length; i++)
            {
                ShopSave shop = shops[i];
                if (shop == null || !shop.unlocked) continue;
                perSecond += JobsPerSecond(shop, tuning[i].arrivalSeconds, tuning[i].repairSeconds) * (tuning[i].reward + MasteryRewardBonus(i, shop.masteryLevel));
            }
            return (long)Math.Floor(seconds * perSecond * OfflineEfficiency);
        }
    }
}
