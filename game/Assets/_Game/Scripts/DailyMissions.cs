using System;

namespace RepairTown
{
    [Serializable]
    public sealed class DailyMissionSave
    {
        public long utcDayTicks;
        public long repairsAtStart;
        public long earningsAtStart;
        public int claimedMask;
    }

    public static class DailyMissions
    {
        public const int Count = 3;
        public static readonly int[] CoinRewards = { 40, 80, 120 };

        public static bool EnsureCurrent(GameSave save, DateTime utcNow)
        {
            if (save.dailyMissions == null) save.dailyMissions = new DailyMissionSave();
            long day = utcNow.ToUniversalTime().Date.Ticks;
            if (save.dailyMissions.utcDayTicks >= day) return false;
            save.dailyMissions.utcDayTicks = day;
            save.dailyMissions.repairsAtStart = PlayerProfileStats.TotalRepairs(save);
            save.dailyMissions.earningsAtStart = Math.Max(0, save.totalEarned);
            save.dailyMissions.claimedMask = 0;
            return true;
        }

        public static long Goal(int index)
        {
            return index == 0 ? 5L : index == 1 ? 15L : 300L;
        }

        public static long Progress(GameSave save, int index)
        {
            if (save.dailyMissions == null) return 0;
            long value = index < 2
                ? PlayerProfileStats.TotalRepairs(save) - save.dailyMissions.repairsAtStart
                : save.totalEarned - save.dailyMissions.earningsAtStart;
            return Math.Max(0, Math.Min(Goal(index), value));
        }

        public static bool IsClaimed(GameSave save, int index)
        {
            return save.dailyMissions != null && (save.dailyMissions.claimedMask & (1 << index)) != 0;
        }

        public static bool TryClaim(GameSave save, int index, out bool allClaimed)
        {
            allClaimed = false;
            if (index < 0 || index >= Count || IsClaimed(save, index) || Progress(save, index) < Goal(index)) return false;
            save.dailyMissions.claimedMask |= 1 << index;
            PlayerProfileStats.CreditCoins(save, CoinRewards[index]);
            if (save.dailyMissions.claimedMask == (1 << Count) - 1)
            {
                save.diamonds++;
                allClaimed = true;
            }
            return true;
        }
    }
}
