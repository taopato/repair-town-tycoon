using System;
using UnityEngine;

namespace RepairTown
{
    // Building times: a new workshop is built before it opens, and each shop level-up closes it briefly for refitting.
    public static class BuildRules
    {
        public const int None = 0, Opening = 1, LevelUp = 2;
        private static readonly int[] OpeningSecondsByShop = { 0, 20, 45, 90 };

        public static int OpeningSeconds(int shopIndex) { return OpeningSecondsByShop[Math.Max(0, Math.Min(shopIndex, OpeningSecondsByShop.Length - 1))]; }

        // newLevel: the shop level being reached (2, 3, ...).
        public static int LevelUpSeconds(int newLevel) => (int)Math.Min(180L, 20L + 15L * Math.Max(0L, newLevel - 3L));

        // One diamond per started minute left.
        public static int SkipDiamonds(double secondsLeft) { return Math.Max(1, (int)Math.Ceiling(secondsLeft / 60d)); }

        // Seven spaces along the rear wall, beyond the benches and builders' work area.
        public static Vector3 RefitRestOffset(int slot)
        {
            const float spacing = 0.84f;
            return new Vector3((slot - 3) * spacing, 0.24f, 3.62f);
        }
    }
}
