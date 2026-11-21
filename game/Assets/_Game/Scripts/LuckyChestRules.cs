using System;

namespace RepairTown
{
    // "Lucky Chests": each of three chests is filled on its own from the odds table; the player keeps the one picked.
    public static class LuckyChestRules
    {
        public const int ChestCount = 3;
        public const int FreePlaysPerDay = 1;
        public const int AdPlaysPerDay = 2;
        public const int SmallGold = 0, BigGold = 1, DiamondPrize = 2;
        // Odds in percent per prize, shown on the card before playing.
        public static readonly int[] OddsPercent = { 60, 30, 10 };
        private static readonly int[] GoldMinutes = { 10, 30, 0 };
        private static readonly int[] DiamondCount = { 0, 0, 2 };

        // roll: a uniform value in [0, 1).
        public static int Prize(double roll)
        {
            double edge = 0d;
            for (int prize = 0; prize < OddsPercent.Length - 1; prize++)
            {
                edge += OddsPercent[prize] / 100d;
                if (roll < edge) return prize;
            }
            return OddsPercent.Length - 1;
        }

        public static int[] Deal(double roll0, double roll1, double roll2) { return new[] { Prize(roll0), Prize(roll1), Prize(roll2) }; }

        public static int PrizeGoldMinutes(int prize) { return GoldMinutes[Math.Max(0, Math.Min(prize, GoldMinutes.Length - 1))]; }

        public static int PrizeDiamonds(int prize) { return DiamondCount[Math.Max(0, Math.Min(prize, DiamondCount.Length - 1))]; }

        public static int FreePlaysLeft(GameSave save, DateTime utcNow)
        {
            return Math.Max(0, FreePlaysPerDay - (SideGameDay.IsToday(save, utcNow) ? save.luckyFreeUsed : 0));
        }

        public static int AdPlaysLeft(GameSave save, DateTime utcNow)
        {
            return Math.Max(0, AdPlaysPerDay - (SideGameDay.IsToday(save, utcNow) ? save.luckyAdUsed : 0));
        }

        public static bool UsePlay(GameSave save, DateTime utcNow, bool fromAd)
        {
            if (fromAd ? AdPlaysLeft(save, utcNow) <= 0 : FreePlaysLeft(save, utcNow) <= 0) return false;
            SideGameDay.Ensure(save, utcNow);
            if (fromAd) save.luckyAdUsed++;
            else save.luckyFreeUsed++;
            return true;
        }
    }

    // Shared UTC day of the side games; all four counters reset together at 00:00 UTC.
    public static class SideGameDay
    {
        public static bool IsToday(GameSave save, DateTime utcNow) { return save.sideGamesDayUtcTicks == utcNow.Date.Ticks; }

        public static void Ensure(GameSave save, DateTime utcNow)
        {
            if (IsToday(save, utcNow)) return;
            save.sideGamesDayUtcTicks = utcNow.Date.Ticks;
            save.luckyFreeUsed = 0;
            save.luckyAdUsed = 0;
            save.matchFreeUsed = 0;
            save.matchAdUsed = 0;
        }
    }
}
