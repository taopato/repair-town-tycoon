using System;

namespace RepairTown
{
    public static class PlayerProfileStats
    {
        public static long TotalRepairs(GameSave save)
        {
            return Math.Max(0L, (long)save.applianceJobs + save.phoneJobs + save.computerJobs + save.bicycleJobs);
        }

        public static long TownLevel(GameSave save)
        {
            return 1L + TotalRepairs(save) / 20L;
        }

        public static void CreditCoins(GameSave save, long amount)
        {
            if (amount <= 0) return;
            save.coins = amount > long.MaxValue - save.coins ? long.MaxValue : save.coins + amount;
            save.totalEarned = amount > long.MaxValue - save.totalEarned ? long.MaxValue : save.totalEarned + amount;
        }

        public static string PlayTime(long seconds, bool turkish)
        {
            seconds = Math.Max(0, seconds);
            return (seconds / 3600L) + (turkish ? " sa " : "h ") + ((seconds % 3600L) / 60L) + (turkish ? " dk" : "m");
        }
    }
}
