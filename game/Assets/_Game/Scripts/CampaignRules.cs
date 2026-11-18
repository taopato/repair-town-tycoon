using System;

namespace RepairTown
{
    public enum CampaignKind { Flyers, RoadBillboards, Radio, Newspaper, Television, CityScreens }

    // Marketing campaigns. Each one raises income per repair and/or how often customers arrive, for a
    // fixed time, and shows the company's logo on matching places in the city. Coin prices are
    // "minutes of current income" so they stay meaningful in every city; the radio spot is a rewarded video.
    public static class CampaignRules
    {
        public const int KindCount = 6;
        public const double MaxIncomeMultiplier = 6d;
        public const double MaxDemandMultiplier = 3d;

        public struct Campaign
        {
            public CampaignKind kind;
            public int minTier;
            public int seconds;
            public double income;
            public double demand;
            // Price in minutes of current live income (0 = not paid with coins).
            public double coinMinutes;
            public int diamonds;
            public bool rewardedVideo;
        }

        // Each paid campaign is worth roughly two to three times its price when the shop is busy.
        public static readonly Campaign[] All =
        {
            new Campaign { kind = CampaignKind.Flyers, minTier = 0, seconds = 180, income = 1.3, demand = 1.4, coinMinutes = 1 },
            new Campaign { kind = CampaignKind.RoadBillboards, minTier = 0, seconds = 300, income = 1.5, demand = 1.5, coinMinutes = 2.5 },
            new Campaign { kind = CampaignKind.Radio, minTier = 0, seconds = 300, income = 2.0, demand = 1.0, rewardedVideo = true },
            new Campaign { kind = CampaignKind.Newspaper, minTier = 0, seconds = 600, income = 1.5, demand = 1.25, coinMinutes = 4 },
            new Campaign { kind = CampaignKind.Television, minTier = 1, seconds = 900, income = 2.0, demand = 1.6, diamonds = 25 },
            new Campaign { kind = CampaignKind.CityScreens, minTier = 2, seconds = 900, income = 3.0, demand = 2.0, diamonds = 40 },
        };

        public static Campaign Get(CampaignKind kind) { return All[(int)kind]; }

        public static bool Available(CampaignKind kind, int cityIndex) { return CityRules.Tier(cityIndex) >= Get(kind).minTier; }

        public static void Normalize(GameSave save)
        {
            if (save.campaignUntilUtcTicks == null || save.campaignUntilUtcTicks.Length != KindCount)
            {
                long[] fixedTicks = new long[KindCount];
                if (save.campaignUntilUtcTicks != null)
                    Array.Copy(save.campaignUntilUtcTicks, fixedTicks, Math.Min(KindCount, save.campaignUntilUtcTicks.Length));
                save.campaignUntilUtcTicks = fixedTicks;
            }
        }

        // The radio spot is the old "2x income" rewarded boost and keeps its own timer.
        public static long UntilTicks(GameSave save, CampaignKind kind)
        {
            if (kind == CampaignKind.Radio) return save.boostUntilUtcTicks;
            Normalize(save);
            return save.campaignUntilUtcTicks[(int)kind];
        }

        public static bool Active(GameSave save, CampaignKind kind, DateTime utcNow) { return UntilTicks(save, kind) > utcNow.Ticks; }

        public static TimeSpan Remaining(GameSave save, CampaignKind kind, DateTime utcNow)
        {
            long left = UntilTicks(save, kind) - utcNow.Ticks;
            return left > 0 ? TimeSpan.FromTicks(left) : TimeSpan.Zero;
        }

        public static void Start(GameSave save, CampaignKind kind, DateTime utcNow)
        {
            if (kind == CampaignKind.Radio) { MonetizationRules.ExtendBoost(save, utcNow); return; }
            Normalize(save);
            long start = Math.Max(utcNow.Ticks, save.campaignUntilUtcTicks[(int)kind]);
            save.campaignUntilUtcTicks[(int)kind] = start + TimeSpan.FromSeconds(Get(kind).seconds).Ticks;
        }

        // Paid campaigns cannot be bought again while running; the radio follows the boost cap.
        public static bool CanStart(GameSave save, CampaignKind kind, DateTime utcNow)
        {
            if (kind == CampaignKind.Radio) return MonetizationRules.CanExtendBoost(save, utcNow);
            return !Active(save, kind, utcNow);
        }

        public static double IncomeMultiplier(GameSave save, DateTime utcNow)
        {
            double multiplier = 1d;
            foreach (Campaign campaign in All)
                if (Active(save, campaign.kind, utcNow)) multiplier *= campaign.income;
            return Math.Min(multiplier, MaxIncomeMultiplier);
        }

        public static double DemandMultiplier(GameSave save, DateTime utcNow)
        {
            double multiplier = 1d;
            foreach (Campaign campaign in All)
                if (Active(save, campaign.kind, utcNow)) multiplier += campaign.demand - 1d;
            return Math.Min(multiplier, MaxDemandMultiplier);
        }

        public static int ActiveCount(GameSave save, DateTime utcNow)
        {
            int count = 0;
            foreach (Campaign campaign in All) if (Active(save, campaign.kind, utcNow)) count++;
            return count;
        }
    }
}
