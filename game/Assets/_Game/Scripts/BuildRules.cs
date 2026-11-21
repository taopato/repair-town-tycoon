using System;

namespace RepairTown
{
    // Building times: a new workshop is built before it opens, and each shop level-up closes it briefly for refitting.
    public static class BuildRules
    {
        public const int None = 0, Opening = 1, LevelUp = 2;
        private static readonly int[] OpeningSecondsByShop = { 0, 45, 90, 180 };

        public static int OpeningSeconds(int shopIndex) { return OpeningSecondsByShop[Math.Max(0, Math.Min(shopIndex, OpeningSecondsByShop.Length - 1))]; }

        // newLevel: the shop level being reached (2, 3, ...).
        public static int LevelUpSeconds(int newLevel) { return Math.Min(180, 20 + 15 * Math.Max(0, newLevel - 2)); }

        // One diamond per started minute left.
        public static int SkipDiamonds(double secondsLeft) { return Math.Max(1, (int)Math.Ceiling(secondsLeft / 60d)); }
    }
}
