using System;

namespace RepairTown
{
    // Each workshop pays into its own till. The till holds a few seconds of the shop's income; when it is full the
    // shop earns nothing more until the player taps it. A manager empties the till automatically (also offline).
    // Free of Unity calls so EditMode tests can cover it.
    public static class RegisterRules
    {
        // Seconds of income a till holds, per workshop (appliances, phones, computers, bicycles).
        public static readonly int[] FillSeconds = { 12, 15, 20, 25 };
        public static readonly long[] ManagerCost = { 400, 2500, 9000, 30000 };
        public const long MinCapacity = 20;

        public static double IncomePerSecond(int shopIndex, ShopSave shop, ShopTuning tuning)
        {
            if (shop == null || !shop.unlocked) return 0d;
            return EconomyRules.JobsPerSecond(shop, tuning.arrivalSeconds, tuning.repairSeconds)
                * (tuning.reward + EconomyRules.MasteryRewardBonus(shopIndex, shop.masteryLevel));
        }

        // How much the till holds; never less than two of the largest single payments seen.
        public static long Capacity(int shopIndex, double incomePerSecond, int cityIndex, long largestPayment)
        {
            int seconds = FillSeconds[Math.Max(0, Math.Min(FillSeconds.Length - 1, shopIndex))];
            long raw = CityRules.ScaleReward((long)Math.Ceiling(Math.Max(0d, incomePerSecond) * seconds), cityIndex);
            return Math.Max(Math.Max(MinCapacity, raw), largestPayment * 2);
        }

        // Puts a payment into the till; returns what fitted (the rest is lost while the till is full).
        public static long Deposit(ref long till, long capacity, long amount)
        {
            if (amount <= 0 || capacity <= 0) return 0;
            till = Math.Max(0, till);
            long room = Math.Max(0, capacity - till);
            long taken = Math.Min(room, amount);
            till += taken;
            return taken;
        }

        public static float Fill(long till, long capacity)
        {
            return capacity <= 0 ? 0f : (float)Math.Min(1d, Math.Max(0d, till / (double)capacity));
        }

        public static bool Full(long till, long capacity) { return capacity > 0 && till >= capacity; }

        // Income while away for one shop, the same way the old offline reward counted it.
        public static long OfflineIncome(int shopIndex, ShopSave shop, ShopTuning tuning, double secondsAway, int cityIndex)
        {
            if (secondsAway <= 0d) return 0;
            double seconds = Math.Min(EconomyRules.MaxOfflineSeconds, secondsAway);
            long raw = (long)Math.Floor(seconds * IncomePerSecond(shopIndex, shop, tuning) * EconomyRules.OfflineEfficiency * CityRules.ShopRewardFactor(cityIndex, shopIndex));
            return CityRules.ScaleReward(raw, cityIndex);
        }

        public static long ManagerPrice(int shopIndex, int cityIndex)
        {
            long cost = ManagerCost[Math.Max(0, Math.Min(ManagerCost.Length - 1, shopIndex))];
            return CityRules.ScaleReward(cost, cityIndex);
        }
    }
}
