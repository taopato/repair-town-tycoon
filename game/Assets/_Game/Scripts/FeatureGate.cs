namespace RepairTown
{
    public enum Feature { Goals, Rewards, Campaigns, TimeSkip, Shifts, Arcade, Friends, Company, Offers, Bazaar }

    public static class FeatureGate
    {
        public static bool Unlocked(Feature feature, GameSave save)
        {
            if (save.legacyFeatureAccess || save.version < 14) return true;
            int step = NextStepRules.Index(save);
            switch (feature)
            {
                case Feature.Goals: return step >= 4;
                case Feature.Rewards: return step >= 5;
                case Feature.Campaigns:
                case Feature.Bazaar: return WorkshopOpen(save, 1, save.phones);
                case Feature.TimeSkip: return step >= 7;
                case Feature.Shifts: return step >= 9;
                case Feature.Arcade: return WorkshopOpen(save, 2, save.computers);
                case Feature.Friends: return save.playSeconds >= 15 * 60;
                case Feature.Company:
                case Feature.Offers: return step >= 6;
                default: return false;
            }
        }

        public static bool MarkSeen(Feature feature, GameSave save)
        {
            int bit = 1 << (int)feature;
            if ((save.featureSeen & bit) != 0 || !Unlocked(feature, save)) return false;
            save.featureSeen |= bit;
            return true;
        }

        private static bool WorkshopOpen(GameSave save, int index, ShopSave shop)
        {
            return shop.unlocked && (save.buildKind == null || index >= save.buildKind.Length
                || save.buildKind[index] != BuildRules.Opening);
        }
    }
}
