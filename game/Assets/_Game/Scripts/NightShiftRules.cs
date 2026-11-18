namespace RepairTown
{
    // Night shift: a one-off upgrade per workshop. After dusk the shop keeps its neon sign on and every repair
    // pays 25% more. Price is four times the shop's second-bench price, so it scales with the city like decor.
    public static class NightShiftRules
    {
        public const double NightBonus = 1.25;

        public static long Cost(int[] stationCosts)
        {
            return stationCosts == null || stationCosts.Length == 0 ? 0 : (long)stationCosts[0] * 4;
        }

        public static bool IsNight(double daylight)
        {
            return daylight < 0.35;
        }

        public static double IncomeFactor(bool owned, double daylight)
        {
            return owned && IsNight(daylight) ? NightBonus : 1.0;
        }
    }
}
