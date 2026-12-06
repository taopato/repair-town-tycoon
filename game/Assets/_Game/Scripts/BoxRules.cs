using System;

namespace RepairTown
{
    // Treasure chests sold in the shop. Odds are shown in the row before buying (App Store rule for paid random rewards).
    public static class BoxRules
    {
        // Kind ids stay stable for saves; value order is Free (wood) < Iron < Silver < Gold < Diamond.
        public const int Free = 0, Silver = 1, Gold = 2, Iron = 3, Diamond = 4;
        public static readonly int[] DiamondCost = { 0, 30, 90, 12, 240 };
        // Chests in play since v22 (silver stays only for old saves): wood, iron, gold, diamond.
        public static readonly int[] DisplayOrder = { Free, Iron, Gold, Diamond };
        public const int FreeBoxHours = 4;
        public const int FreeBoxAdsPerDay = 2;
        public const int GoldChestGoldMinutes = 120;
        public const int GoldChestSpeedMinutes = 15;
        public const int GoldChestDiamonds = 30;
        public const int GoldChestDiamondChancePercent = 25;
        public const int SkipHourDiamonds = 20;
        public const int SkipAdsPerDay = 3;

        public struct Reward
        {
            public int goldMinutes;   // paid as that many minutes of current income
            public int speedMinutes;  // repairs 20% faster
            public int diamonds;
        }

        // roll: a uniform value in [0, 1).
        public static Reward Open(int kind, double roll)
        {
            switch (kind)
            {
                case Diamond:
                    return new Reward { goldMinutes = 240, speedMinutes = 30, diamonds = 25 + (roll < 0.30 ? 25 : 0) };
                case Gold:
                    return new Reward
                    {
                        goldMinutes = GoldChestGoldMinutes,
                        speedMinutes = GoldChestSpeedMinutes,
                        diamonds = roll < GoldChestDiamondChancePercent / 100d ? GoldChestDiamonds : 0
                    };
                case Iron:
                    return new Reward { goldMinutes = 15, speedMinutes = roll < 0.25 ? 5 : 0, diamonds = roll >= 0.85 ? 3 : 0 };
                case Silver:
                    return new Reward { goldMinutes = 30, speedMinutes = roll < 0.50 ? 10 : 0, diamonds = roll >= 0.85 ? 8 : 0 };
                default:
                    return new Reward { goldMinutes = 6, diamonds = roll < 0.20 ? 2 : 0 };
            }
        }

        public static bool FreeBoxReady(long readyUtcTicks, DateTime now) { return now.Ticks >= readyUtcTicks; }

        public static long NextFreeBox(DateTime now) { return now.AddHours(FreeBoxHours).Ticks; }

        // Daily counters reset at 00:00 UTC.
        public static bool SameUtcDay(long ticks, DateTime now) { return ticks > 0 && new DateTime(ticks, DateTimeKind.Utc).Date == now.Date; }
    }
}
