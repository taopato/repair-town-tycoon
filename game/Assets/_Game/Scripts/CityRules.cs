using System;

namespace RepairTown
{
    // City progression ("move to a new city"): the company keeps its name, logo, crew names, diamonds
    // and purchases; the shops start over in a bigger city where rewards grow faster than costs.
    public static class CityRules
    {
        // Visual and content tiers: 0 = country town, 1 = harbour town, 2 = metropolis. Later cities reuse tier 2.
        public const int TierCount = 3;
        public const long StartCoins = 80;

        public static int Tier(int cityIndex) { return Math.Min(Math.Max(cityIndex, 0), TierCount - 1); }

        // After the metropolis the map is reused, so every later city is a named district with its own
        // featured trade (that shop pays more and draws more customers) and its own weather. The best
        // plan changes from city to city instead of repeating the last one.
        public const int DistrictCount = 6;
        public const double FeaturedRewardFactor = 1.5d;
        public const float FeaturedArrivalFactor = 1.25f;
        private static readonly int[] FeaturedByDistrict = { 1, 3, 2, 0, 1, 0 };
        // 0 clear sky, 1 light rain, 2 snow.
        private static readonly int[] WeatherByDistrict = { 0, 1, 0, 2, 0, 1 };

        public static int District(int cityIndex) { return cityIndex < TierCount ? -1 : (cityIndex - TierCount) % DistrictCount; }

        // 0 for the first visit of a district, 1 for the second round, ...
        public static int DistrictRound(int cityIndex) { return cityIndex < TierCount ? 0 : (cityIndex - TierCount) / DistrictCount; }

        public static int FeaturedShop(int cityIndex)
        {
            if (cityIndex == 1) return 0; // The harbour specialises in appliance repairs.
            if (cityIndex == 2) return 2; // The metropolis has more computer jobs.
            int district = District(cityIndex);
            return district < 0 ? -1 : FeaturedByDistrict[district];
        }

        public static int DistrictWeather(int cityIndex) { int d = District(cityIndex); return d < 0 ? 0 : WeatherByDistrict[d]; }

        public static double ShopRewardFactor(int cityIndex, int shopIndex) { return FeaturedShop(cityIndex) == shopIndex ? FeaturedRewardFactor : 1d; }

        // Costs grow x3 per city; rewards grow x3 and carry a +50% bonus per city already finished,
        // so every new city plays faster than the one before.
        // From this city on the scale stops growing: prices still fit the int shop tables and no
        // amount can overflow, while every later city plays at the same (already fast) pace.
        public const int MaxScaledCity = 12;

        private static int ScaledCity(int cityIndex) { return Math.Min(Math.Max(cityIndex, 0), MaxScaledCity); }

        public static double CostMultiplier(int cityIndex) { return Math.Pow(3d, ScaledCity(cityIndex)); }

        public static double RewardMultiplier(int cityIndex)
        {
            int city = ScaledCity(cityIndex);
            return Math.Pow(3d, city) * (1d + 0.5d * city);
        }

        public static long ScaleCost(long cost, int cityIndex) { return ToLong(cost * CostMultiplier(cityIndex)); }

        public static long ScaleReward(long reward, int cityIndex) { return ToLong(reward * RewardMultiplier(cityIndex)); }

        // Saturating double -> long: a cast of an out-of-range double is undefined and gave long.MinValue.
        public static long ToLong(double value)
        {
            if (double.IsNaN(value)) return 0;
            if (value >= 9.2e18) return long.MaxValue;
            if (value <= -9.2e18) return long.MinValue;
            return (long)Math.Round(value);
        }

        // HUD amounts: exact up to 99,999, then at most four digits and a suffix (123K, 4,56M, 12,3B).
        public static string Compact(long value, System.IFormatProvider culture = null)
        {
            if (value > -100000 && value < 100000) return value.ToString("N0", culture);
            double v = Math.Abs((double)value);
            string[] suffix = { "K", "M", "B", "T", "Q" };
            int unit = -1;
            while (v >= 1000d && unit < suffix.Length - 1) { v /= 1000d; unit++; }
            string digits = v >= 100d ? Math.Floor(v).ToString("0", culture) : v >= 10d ? (Math.Floor(v * 10d) / 10d).ToString("0.#", culture) : (Math.Floor(v * 100d) / 100d).ToString("0.##", culture);
            return (value < 0 ? "-" : "") + digits + suffix[unit];
        }

        public static int[] ScaleCosts(int[] costs, int cityIndex)
        {
            if (costs == null) return null;
            int[] scaled = new int[costs.Length];
            for (int i = 0; i < costs.Length; i++) scaled[i] = (int)Math.Min(int.MaxValue, ScaleCost(costs[i], cityIndex));
            return scaled;
        }

        // The next map opens after the district's businesses are established. Optional city goals
        // may still be completed by players who choose to stay.
        public static bool CanMove(GameSave save)
        {
            if (save == null || save.city == null) return false;
            if (save.shiftReputation >= 50L * (save.cityIndex + 1L)) return true;
            return save.appliances.unlocked && save.phones.unlocked && save.computers.unlocked && save.bicycles.unlocked
                && save.city.electronics != null && save.city.electronics.unlocked
                && save.city.furnishings != null && save.city.furnishings.unlocked;
        }

        // Starts the next city. Kept: company, logo, crew names, diamonds, purchases, ads, mini-game and
        // mission history. Reset: shops, renovation, resale stores, city goals, coins, campaigns,
        // tills, managers and building timers (each city is a fresh start, nothing old leaks in).
        public static void MoveToNextCity(GameSave save)
        {
            save.cityIndex = Math.Max(save.cityIndex, 0) + 1;
            save.appliances = new ShopSave { unlocked = true };
            save.phones = new ShopSave();
            save.computers = new ShopSave();
            save.bicycles = new ShopSave();
            save.city = new CitySave();
            save.applianceRenovation = new BuildingRenovationSave();
            save.coins = ScaleCost(StartCoins, save.cityIndex);
            save.campaignUntilUtcTicks = new long[CampaignRules.KindCount];
            save.boostUntilUtcTicks = 0;
            save.tills = new long[4];
            save.managers = new bool[4];
            save.buildUntilUtcTicks = new long[4];
            save.buildKind = new int[4];
            save.buildAdUsed = new int[4];
            save.contractStartJobs = (long)save.applianceJobs + save.phoneJobs + save.computerJobs + save.bicycleJobs;
        }
    }
}
