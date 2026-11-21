using System;

namespace RepairTown
{
    // Arcade games added in v21 (Screw Rush, Wire Connect) and the 7-day login calendar.
    // Free of Unity calls so EditMode tests can cover them.
    public static class ArcadeRules
    {
        public const int Screw = 0, Wire = 1, Games = 2;
        public const int FreePerDay = 2, AdPerDay = 2;

        // Screw Rush: screws pop out of a panel; tap them before they sink back. Gold screws count 3.
        public const float ScrewSeconds = 20f;
        public const int GoldScrewPoints = 3;
        public const double GoldScrewChance = 0.12d;

        // Seconds a screw stays out; shorter as the round goes on.
        public static float ScrewUpSeconds(float elapsed) { return (float)Math.Max(0.6d, 1.35d - elapsed * 0.035d); }

        // Seconds between new screws.
        public static float ScrewSpawnSeconds(float elapsed) { return (float)Math.Max(0.32d, 0.62d - elapsed * 0.015d); }

        public static double ScrewRewardSeconds(int score) { return score >= 22 ? 900d : score >= 14 ? 480d : score >= 7 ? 240d : 90d; }
        public static int ScrewRewardDiamonds(int score) { return score >= 22 ? 2 : 0; }
        public static int ScrewStars(int score) { return score >= 22 ? 3 : score >= 14 ? 2 : score >= 7 ? 1 : 0; }

        // Wire Connect: four coloured plugs to their sockets, three boards in thirty seconds.
        public const int WireColors = 4, WireBoards = 3;
        public const float WireSeconds = 30f, WirePenaltySeconds = 2f;
        public static double WireRewardSeconds(int boards) { return boards >= 3 ? 900d : boards == 2 ? 480d : boards == 1 ? 240d : 90d; }
        public static int WireRewardDiamonds(int boards) { return boards >= 3 ? 2 : 0; }

        // A shuffled socket order for one board; never the same order as the plugs.
        public static int[] ShuffledSockets(Random random)
        {
            int[] order = { 0, 1, 2, 3 };
            do
            {
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int t = order[i]; order[i] = order[j]; order[j] = t;
                }
            } while (order[0] == 0 && order[1] == 1 && order[2] == 2 && order[3] == 3);
            return order;
        }

        // ---------- daily plays ----------

        private static void Roll(GameSave save, DateTime utcNow)
        {
            if (save.arcadeFree == null || save.arcadeFree.Length < Games) save.arcadeFree = new int[Games];
            if (save.arcadeAd == null || save.arcadeAd.Length < Games) save.arcadeAd = new int[Games];
            if (save.arcadeDayUtcTicks == utcNow.Date.Ticks) return;
            save.arcadeDayUtcTicks = utcNow.Date.Ticks;
            for (int i = 0; i < Games; i++) { save.arcadeFree[i] = 0; save.arcadeAd[i] = 0; }
        }

        public static int FreeLeft(GameSave save, int game, DateTime utcNow) { Roll(save, utcNow); return Math.Max(0, FreePerDay - save.arcadeFree[game]); }
        public static int AdLeft(GameSave save, int game, DateTime utcNow) { Roll(save, utcNow); return Math.Max(0, AdPerDay - save.arcadeAd[game]); }

        public static bool UsePlay(GameSave save, int game, DateTime utcNow, bool fromAd)
        {
            if (fromAd ? AdLeft(save, game, utcNow) <= 0 : FreeLeft(save, game, utcNow) <= 0) return false;
            if (fromAd) save.arcadeAd[game]++;
            else save.arcadeFree[game]++;
            return true;
        }
    }

    // Seven days of rewards for opening the game; a missed day starts again at day 1.
    public static class LoginCalendar
    {
        public const int Days = 7;
        public const int Gold = 0, Diamonds = 1, Chest = 2;
        public static readonly int[] Kind = { Gold, Diamonds, Chest, Gold, Chest, Diamonds, Chest };
        // Minutes of income for gold days, diamonds for diamond days, BoxRules kind for chest days.
        public static readonly int[] Amount = { 15, 3, BoxRules.Iron, 60, BoxRules.Gold, 10, BoxRules.Diamond };

        // Which day today's reward is (0..6), or -1 when today's reward was already taken.
        public static int TodayIndex(GameSave save, DateTime utcNow)
        {
            long today = utcNow.Date.Ticks;
            if (save.loginLastDayUtcTicks == today) return -1;
            bool yesterday = save.loginLastDayUtcTicks == utcNow.Date.AddDays(-1).Ticks;
            return yesterday ? save.loginStreak % Days : 0;
        }

        // Days already collected in the current week, for the calendar's ticks.
        public static int CollectedThisWeek(GameSave save, DateTime utcNow)
        {
            int index = TodayIndex(save, utcNow);
            if (index >= 0) return index;
            int streak = Math.Max(1, save.loginStreak);
            return (streak - 1) % Days + 1;
        }

        public static int Claim(GameSave save, DateTime utcNow)
        {
            int index = TodayIndex(save, utcNow);
            if (index < 0) return -1;
            save.loginStreak = index == 0 ? 1 : save.loginStreak + 1;
            save.loginLastDayUtcTicks = utcNow.Date.Ticks;
            return index;
        }
    }
}
