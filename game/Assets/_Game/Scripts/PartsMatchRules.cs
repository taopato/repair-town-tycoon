using System;

namespace RepairTown
{
    // "Parts Match": 12 face-down cards (6 pairs of tool emblems), 45 seconds; the reward depends on pairs found.
    public static class PartsMatchRules
    {
        public const int Pairs = 6;
        public const int Cards = Pairs * 2;
        public const int Columns = 4;
        public const float TimeLimit = 45f;
        public const int FreePlaysPerDay = 2;
        public const int AdPlaysPerDay = 2;

        // Six different emblems out of emblemCount, each twice, shuffled.
        public static int[] Deal(int seed, int emblemCount)
        {
            Random rng = new Random(seed);
            int[] emblems = new int[Math.Max(Pairs, emblemCount)];
            for (int i = 0; i < emblems.Length; i++) emblems[i] = i % Math.Max(1, emblemCount);
            Shuffle(emblems, rng);
            int[] deck = new int[Cards];
            for (int i = 0; i < Cards; i++) deck[i] = emblems[i / 2];
            Shuffle(deck, rng);
            return deck;
        }

        private static void Shuffle(int[] items, Random rng)
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int keep = items[i];
                items[i] = items[j];
                items[j] = keep;
            }
        }

        public static bool IsMatch(int[] deck, int first, int second) { return first != second && deck[first] == deck[second]; }

        public static double RewardSeconds(int pairs) { return pairs >= Pairs ? 1200d : pairs >= 4 ? 600d : 180d; }

        public static int RewardDiamonds(int pairs) { return pairs >= Pairs ? 1 : 0; }

        public static int FreePlaysLeft(GameSave save, DateTime utcNow)
        {
            return Math.Max(0, FreePlaysPerDay - (SideGameDay.IsToday(save, utcNow) ? save.matchFreeUsed : 0));
        }

        public static int AdPlaysLeft(GameSave save, DateTime utcNow)
        {
            return Math.Max(0, AdPlaysPerDay - (SideGameDay.IsToday(save, utcNow) ? save.matchAdUsed : 0));
        }

        public static bool UsePlay(GameSave save, DateTime utcNow, bool fromAd)
        {
            if (fromAd ? AdPlaysLeft(save, utcNow) <= 0 : FreePlaysLeft(save, utcNow) <= 0) return false;
            SideGameDay.Ensure(save, utcNow);
            if (fromAd) save.matchAdUsed++;
            else save.matchFreeUsed++;
            return true;
        }
    }
}
