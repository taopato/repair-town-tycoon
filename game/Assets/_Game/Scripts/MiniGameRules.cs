using System;

namespace RepairTown
{
    // "Quick Fix" mini-game rules: a marker sweeps a bar, the player taps while it is inside the green zone.
    // Rewards are time skips: coins equal to a few minutes of the player's current live income.
    public static class MiniGameRules
    {
        public const int Rounds = 3;
        public const int FreePlaysPerDay = 3;
        public const int AdPlaysPerDay = 1;
        public const float SecondsPerRound = 12f;

        public static float ZoneWidth(int round) { return 0.22f - round * 0.04f; }

        // Full sweeps (0 -> 1) per second; each round is faster.
        public static float Speed(int round) { return 0.72f + round * 0.30f; }

        public static bool Hit(float marker, float zoneStart, int round)
        {
            return marker >= zoneStart && marker <= zoneStart + ZoneWidth(round);
        }

        public static double RewardSeconds(int hits)
        {
            return hits >= 3 ? 900d : hits == 2 ? 480d : hits == 1 ? 240d : 90d;
        }

        public static int RewardDiamonds(int hits) { return hits >= 3 ? 2 : 0; }

        public static int FreePlaysLeft(GameSave save, DateTime utcNow)
        {
            return save.miniGameDayUtcTicks != utcNow.Date.Ticks ? FreePlaysPerDay : Math.Max(0, FreePlaysPerDay - save.miniGameFreeUsed);
        }

        public static int AdPlaysLeft(GameSave save, DateTime utcNow)
        {
            return save.miniGameDayUtcTicks != utcNow.Date.Ticks ? AdPlaysPerDay : Math.Max(0, AdPlaysPerDay - save.miniGameAdUsed);
        }

        public static bool UsePlay(GameSave save, DateTime utcNow, bool fromAd)
        {
            if (fromAd ? AdPlaysLeft(save, utcNow) <= 0 : FreePlaysLeft(save, utcNow) <= 0) return false;
            if (save.miniGameDayUtcTicks != utcNow.Date.Ticks)
            {
                save.miniGameDayUtcTicks = utcNow.Date.Ticks;
                save.miniGameFreeUsed = 0;
                save.miniGameAdUsed = 0;
            }
            if (fromAd) save.miniGameAdUsed++;
            else save.miniGameFreeUsed++;
            return true;
        }
    }
}
