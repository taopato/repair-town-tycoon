using System;

namespace RepairTown
{
    // Ad and purchase rules, free of Unity calls so EditMode tests can cover them.
    public static class MonetizationRules
    {
        public const string RemoveAds = "remove_ads";
        public const string StarterPack = "starter_pack";
        public const string Gems50 = "gems_50";
        public const string Gems300 = "gems_300";
        public const string Gems1000 = "gems_1000";
        public const string GoldSmall = "gold_small";
        public const string GoldBig = "gold_big";
        public const string ChestBundle = "chest_bundle";
        public static readonly string[] Products = { RemoveAds, StarterPack, Gems50, Gems300, Gems1000, GoldSmall, GoldBig, ChestBundle };
        public const int BundleChests = 3;

        public static readonly TimeSpan BoostPerAd = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan MaxBoost = TimeSpan.FromMinutes(30);
        public const int DiamondsPerAd = 3;
        public const int DiamondAdsPerDay = 5;
        public const long MinOfflineForDouble = 100;
        // Automatic ads are rare: not in the first 15 minutes, then at most one every 10 minutes and 3 per session.
        public const double FirstInterstitialAfterSeconds = 900;
        public const double InterstitialGapSeconds = 600;
        public const int MaxInterstitialsPerSession = 3;
        public const double QuietAfterRewardedSeconds = 120;
        public const int StarterDiamonds = 100;
        public const long StarterCoins = 5000;
        private const int RememberedOrders = 50;

        public static bool IsNonConsumable(string productId)
        {
            return productId == RemoveAds || productId == StarterPack;
        }

        public static bool BoostActive(GameSave save, DateTime utcNow)
        {
            return save.boostUntilUtcTicks > utcNow.Ticks;
        }

        public static TimeSpan BoostRemaining(GameSave save, DateTime utcNow)
        {
            return BoostActive(save, utcNow) ? TimeSpan.FromTicks(save.boostUntilUtcTicks - utcNow.Ticks) : TimeSpan.Zero;
        }

        // Another ad is offered only while a full extra block still fits under the cap.
        public static bool CanExtendBoost(GameSave save, DateTime utcNow)
        {
            return BoostRemaining(save, utcNow) <= MaxBoost - BoostPerAd;
        }

        public static void ExtendBoost(GameSave save, DateTime utcNow)
        {
            long start = Math.Max(utcNow.Ticks, save.boostUntilUtcTicks);
            save.boostUntilUtcTicks = Math.Min(start + BoostPerAd.Ticks, utcNow.Ticks + MaxBoost.Ticks);
        }

        public static long BoostedReward(GameSave save, DateTime utcNow, long reward)
        {
            return BoostActive(save, utcNow) ? reward * 2 : reward;
        }

        public static int DiamondAdsLeft(GameSave save, DateTime utcNow)
        {
            if (save.adDiamondDayUtcTicks != utcNow.Date.Ticks) return DiamondAdsPerDay;
            return Math.Max(0, DiamondAdsPerDay - save.adDiamondsToday);
        }

        public static bool GrantAdDiamonds(GameSave save, DateTime utcNow)
        {
            if (DiamondAdsLeft(save, utcNow) <= 0) return false;
            if (save.adDiamondDayUtcTicks != utcNow.Date.Ticks)
            {
                save.adDiamondDayUtcTicks = utcNow.Date.Ticks;
                save.adDiamondsToday = 0;
            }
            save.adDiamondsToday++;
            save.diamonds += DiamondsPerAd;
            return true;
        }

        public static bool OfflineDoubleOffered(long offlineEarned)
        {
            return offlineEarned >= MinOfflineForDouble;
        }

        public static bool InterstitialAllowed(GameSave save, double sessionSeconds, double sinceInterstitial, double sinceRewarded)
        {
            return !save.removeAds
                && sessionSeconds >= FirstInterstitialAfterSeconds
                && sinceInterstitial >= InterstitialGapSeconds
                && sinceRewarded >= QuietAfterRewardedSeconds;
        }

        // A new purchase. The order id stops one store transaction from paying out twice.
        public static bool GrantPurchase(GameSave save, string productId, string orderId)
        {
            if (Array.IndexOf(Products, productId) < 0) return false;
            if (!string.IsNullOrEmpty(orderId))
            {
                if (save.grantedOrders.Contains(orderId)) return false;
                save.grantedOrders.Add(orderId);
                if (save.grantedOrders.Count > RememberedOrders) save.grantedOrders.RemoveAt(0);
            }
            switch (productId)
            {
                case RemoveAds:
                    save.removeAds = true;
                    break;
                case StarterPack:
                    if (save.starterPackClaimed) { save.removeAds = true; break; }
                    save.starterPackClaimed = true;
                    save.removeAds = true;
                    save.diamonds += StarterDiamonds;
                    save.coins += StarterCoins;
                    break;
                case Gems50:
                    save.diamonds += 50;
                    break;
                case Gems300:
                    save.diamonds += 300;
                    break;
                case Gems1000:
                    save.diamonds += 1000;
                    break;
                case GoldSmall:
                case GoldBig:
                    save.pendingPackSeconds += (long)PackSeconds(productId);
                    break;
                case ChestBundle:
                    save.pendingGoldChests += BundleChests;
                    break;
            }
            return true;
        }

        // Gold packs pay hours of the town's current income, never less than a floor.
        public static double PackSeconds(string productId)
        {
            return productId == GoldSmall ? 4 * 3600d : productId == GoldBig ? 24 * 3600d : 0d;
        }

        public static long PackFloor(string productId) { return FloorForSeconds(PackSeconds(productId)); }

        public static long FloorForSeconds(double seconds) { return (long)(seconds / 3600d * 1250d); }

        // A non-consumable found in the store's purchase history (reinstall, new phone): only the entitlement returns.
        public static bool RestoreEntitlement(GameSave save, string productId)
        {
            if (!IsNonConsumable(productId)) return false;
            bool changed = !save.removeAds || (productId == StarterPack && !save.starterPackClaimed);
            save.removeAds = true;
            if (productId == StarterPack) save.starterPackClaimed = true;
            return changed;
        }
    }
}
