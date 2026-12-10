using System;

namespace RepairTown
{
    public static class RegisterRules
    {
        private static readonly long[] ManagerCost = { 400, 2500, 9000, 30000 };

        public static int OfflineCapHours(bool manager) => manager ? 8 : 2;
        public static double OfflineFactor(bool manager) => manager ? 1.5d : 1d;

        public static double IncomePerSecond(int shopIndex, ShopSave shop, ShopTuning tuning)
        {
            if (shop == null || !shop.unlocked) return 0d;
            return EconomyRules.JobsPerSecond(shop, tuning.arrivalSeconds, tuning.repairSeconds)
                * (tuning.reward + EconomyRules.MasteryRewardBonus(shopIndex, shop.masteryLevel));
        }

        public static long OfflineIncome(int shopIndex, ShopSave shop, ShopTuning tuning, double secondsAway, int cityIndex, bool manager = false)
        {
            if (secondsAway <= 0d) return 0;
            double seconds = Math.Min(OfflineCapHours(manager) * 3600d, secondsAway);
            long raw = (long)Math.Floor(seconds * IncomePerSecond(shopIndex, shop, tuning) * EconomyRules.OfflineEfficiency * OfflineFactor(manager) * CityRules.ShopRewardFactor(cityIndex, shopIndex));
            return CityRules.ScaleReward(raw, cityIndex);
        }

        public static long ManagerPrice(int shopIndex, int cityIndex)
        {
            long cost = ManagerCost[Math.Max(0, Math.Min(ManagerCost.Length - 1, shopIndex))];
            return CityRules.ScaleReward(cost, cityIndex);
        }
    }
}
