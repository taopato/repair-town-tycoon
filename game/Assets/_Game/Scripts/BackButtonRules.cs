using System;

namespace RepairTown
{
    // Which buttons the Android back button may press for the player: only ones that close a window without
    // buying, claiming or deleting anything.
    public static class BackButtonRules
    {
        private static readonly string[] ExtraDismissKeys =
        {
            "exitStay", "rateLater", "offlineCollect", "companyCancel", "moveLater", "layoutCancel", "chestCollect"
        };

        public static bool Dismisses(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return key.EndsWith("Close", StringComparison.Ordinal) || key.EndsWith("X", StringComparison.Ordinal)
                || Array.IndexOf(ExtraDismissKeys, key) >= 0;
        }
    }
}
