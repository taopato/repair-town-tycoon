using System;

namespace RepairTown
{
    public struct EconomyProjection
    {
        public long arrivingCustomers;
        public long repairedJobs;
        public long missedCustomers;
        public long earnedCoins;
    }

    public static class EconomyBalanceSimulator
    {
        // Deterministic first-workshop estimate. It is not a replay of NPC movement or queue timing.
        public static EconomyProjection ProjectFirstWorkshop(int seconds, int stations, float baseArrivalSeconds, float baseRepairSeconds, long averageJobValue, BuildingRenovationSave renovation)
        {
            if (seconds <= 0 || stations <= 0 || baseArrivalSeconds <= 0f || baseRepairSeconds <= 0f || averageJobValue < 0) return new EconomyProjection();
            double arrivals = seconds * BuildingInvestment.ArrivalFactor(renovation) / baseArrivalSeconds;
            double capacity = seconds * stations * BuildingInvestment.RepairFactor(renovation) / baseRepairSeconds;
            long arriving = SaturatedFloor(arrivals);
            long repaired = SaturatedFloor(Math.Min(arrivals, capacity));
            long value = SaturatedFloor(averageJobValue * BuildingInvestment.RevenueFactor(renovation));
            return new EconomyProjection
            {
                arrivingCustomers = arriving,
                repairedJobs = repaired,
                missedCustomers = Math.Max(0, arriving - repaired),
                earnedCoins = value > 0 && repaired > long.MaxValue / value ? long.MaxValue : repaired * value
            };
        }

        private static long SaturatedFloor(double value)
        {
            if (double.IsNaN(value) || value <= 0d) return 0;
            return value >= long.MaxValue ? long.MaxValue : (long)Math.Floor(value);
        }
    }
}
