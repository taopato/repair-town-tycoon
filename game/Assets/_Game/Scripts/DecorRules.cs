using System;

namespace RepairTown
{
    // Shop decoration: three visible levels (greenery, wooden floor, lights and logo). Each level adds
    // income per repair; prices follow the shop's own (city-scaled) bench price.
    public static class DecorRules
    {
        public const int MaxLevel = 3;
        public const double IncomeBonusPerLevel = 0.06;
        private static readonly double[] CostFactors = { 1.5, 6, 20 };

        public static long Cost(int[] stationCosts, int level)
        {
            if (level < 0 || level >= MaxLevel || stationCosts == null || stationCosts.Length == 0) return 0;
            return (long)Math.Round(stationCosts[0] * CostFactors[level]);
        }

        public static double IncomeFactor(int level)
        {
            return 1d + IncomeBonusPerLevel * Math.Min(Math.Max(level, 0), MaxLevel);
        }
    }
}
