using System;

namespace RepairTown
{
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
