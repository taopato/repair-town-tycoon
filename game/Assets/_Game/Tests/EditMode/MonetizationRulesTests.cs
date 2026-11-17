using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class MonetizationRulesTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Boost_StacksUpToTheCapAndDoublesRewards()
        {
            GameSave save = new GameSave();
            Assert.AreEqual(15, MonetizationRules.BoostedReward(save, Now, 15));
            MonetizationRules.ExtendBoost(save, Now);
            Assert.AreEqual(MonetizationRules.BoostPerAd, MonetizationRules.BoostRemaining(save, Now));
            Assert.AreEqual(30, MonetizationRules.BoostedReward(save, Now, 15));
            for (int i = 0; i < 10; i++) MonetizationRules.ExtendBoost(save, Now);
            Assert.AreEqual(MonetizationRules.MaxBoost, MonetizationRules.BoostRemaining(save, Now));
            Assert.IsFalse(MonetizationRules.CanExtendBoost(save, Now));
            Assert.IsFalse(MonetizationRules.BoostActive(save, Now + MonetizationRules.MaxBoost));
        }

        [Test]
        public void AdDiamonds_LimitedPerUtcDayAndResetNextDay()
        {
            GameSave save = new GameSave { diamonds = 0 };
            for (int i = 0; i < MonetizationRules.DiamondAdsPerDay; i++) Assert.IsTrue(MonetizationRules.GrantAdDiamonds(save, Now));
            Assert.IsFalse(MonetizationRules.GrantAdDiamonds(save, Now));
            Assert.AreEqual(MonetizationRules.DiamondsPerAd * MonetizationRules.DiamondAdsPerDay, save.diamonds);
            Assert.AreEqual(MonetizationRules.DiamondAdsPerDay, MonetizationRules.DiamondAdsLeft(save, Now.AddDays(1)));
            Assert.IsTrue(MonetizationRules.GrantAdDiamonds(save, Now.AddDays(1)));
        }

        [Test]
        public void Purchases_PayOncePerOrderAndRestoreOnlyTheEntitlement()
        {
            GameSave save = new GameSave { diamonds = 0, coins = 0 };
            Assert.IsTrue(MonetizationRules.GrantPurchase(save, MonetizationRules.Gems300, "a"));
            Assert.IsFalse(MonetizationRules.GrantPurchase(save, MonetizationRules.Gems300, "a"));
            Assert.AreEqual(300, save.diamonds);
            Assert.IsTrue(MonetizationRules.GrantPurchase(save, MonetizationRules.StarterPack, "b"));
            Assert.IsTrue(save.removeAds);
            Assert.AreEqual(300 + MonetizationRules.StarterDiamonds, save.diamonds);
            Assert.AreEqual(MonetizationRules.StarterCoins, save.coins);
            Assert.IsFalse(MonetizationRules.GrantPurchase(save, "unknown_product", "c"));

            GameSave reinstalled = new GameSave { diamonds = 0, coins = 0 };
            Assert.IsTrue(MonetizationRules.RestoreEntitlement(reinstalled, MonetizationRules.StarterPack));
            Assert.IsTrue(reinstalled.removeAds && reinstalled.starterPackClaimed);
            Assert.AreEqual(0, reinstalled.diamonds);
            Assert.IsFalse(MonetizationRules.RestoreEntitlement(reinstalled, MonetizationRules.Gems50));
        }

        [Test]
        public void Interstitial_WaitsForSessionGapAndRespectsRemoveAds()
        {
            GameSave save = new GameSave();
            Assert.IsFalse(MonetizationRules.InterstitialAllowed(save, 100, 9999, 9999));
            Assert.IsFalse(MonetizationRules.InterstitialAllowed(save, 9999, 100, 9999));
            Assert.IsFalse(MonetizationRules.InterstitialAllowed(save, 9999, 9999, 60));
            Assert.IsTrue(MonetizationRules.InterstitialAllowed(save, 9999, 9999, 9999));
            save.removeAds = true;
            Assert.IsFalse(MonetizationRules.InterstitialAllowed(save, 9999, 9999, 9999));
        }

        [Test]
        public void Save_KeepsMonetizationFields()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "repair-town-monetization-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                GameSave original = new GameSave { removeAds = true, starterPackClaimed = true, boostUntilUtcTicks = 42, adDiamondsToday = 2 };
                original.grantedOrders.Add("order-1");
                SaveSystem.Save(path, original);
                GameSave loaded = SaveSystem.Load(path, 3, 5, 7);
                Assert.IsTrue(loaded.removeAds && loaded.starterPackClaimed);
                Assert.AreEqual(42, loaded.boostUntilUtcTicks);
                Assert.AreEqual(2, loaded.adDiamondsToday);
                CollectionAssert.Contains(loaded.grantedOrders, "order-1");
            }
            finally
            {
                foreach (string suffix in new[] { "", ".bak", ".tmp" })
                    if (System.IO.File.Exists(path + suffix)) System.IO.File.Delete(path + suffix);
            }
        }
    }
}
