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

        // Costs grow x3 per city; rewards grow x3 and carry a +50% bonus per city already finished,
        // so every new city plays faster than the one before.
        public static double CostMultiplier(int cityIndex) { return Math.Pow(3d, Math.Max(cityIndex, 0)); }

        public static double RewardMultiplier(int cityIndex)
        {
            int city = Math.Max(cityIndex, 0);
            return Math.Pow(3d, city) * (1d + 0.5d * city);
        }

        public static long ScaleCost(long cost, int cityIndex) { return (long)Math.Round(cost * CostMultiplier(cityIndex)); }

        public static long ScaleReward(long reward, int cityIndex) { return (long)Math.Round(reward * RewardMultiplier(cityIndex)); }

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
        // mission history. Reset: shops, renovation, resale stores, city goals, coins, campaigns.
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
            save.contractStartJobs = (long)save.applianceJobs + save.phoneJobs + save.computerJobs + save.bicycleJobs;
        }
    }
}
