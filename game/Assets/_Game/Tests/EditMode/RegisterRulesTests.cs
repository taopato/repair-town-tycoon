using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class RegisterRulesTests
    {
        private static readonly ShopTuning Phones = new ShopTuning { arrivalSeconds = 4f, repairSeconds = 6f, reward = 12 };

        [Test]
        public void IncomePerSecond_RequiresAnOpenShop()
        {
            ShopSave shop = new ShopSave { unlocked = true, stations = 2, workers = 2 };
            double perSecond = RegisterRules.IncomePerSecond(1, shop, Phones);
            Assert.Greater(perSecond, 0d);
            Assert.AreEqual(0d, RegisterRules.IncomePerSecond(1, new ShopSave(), Phones));
        }

        [Test]
        public void OfflineIncome_PaysAllOpenShopsAndManagersIncreaseTimeAndRate()
        {
            ShopSave shop = new ShopSave { unlocked = true, stations = 1, workers = 1 };
            long twoHours = RegisterRules.OfflineIncome(1, shop, Phones, 2 * 3600d, 0);
            Assert.Greater(twoHours, 0L);
            Assert.AreEqual(twoHours, RegisterRules.OfflineIncome(1, shop, Phones, 10 * 3600d, 0));
            Assert.AreEqual(0, RegisterRules.OfflineIncome(1, shop, Phones, 0d, 0));
            Assert.That(RegisterRules.OfflineCapHours(false), Is.EqualTo(2));
            Assert.That(RegisterRules.OfflineCapHours(true), Is.EqualTo(8));
            Assert.That(RegisterRules.OfflineFactor(true), Is.EqualTo(1.5d));
            long eightHoursManaged = RegisterRules.OfflineIncome(1, shop, Phones, 8 * 3600d, 0, true);
            Assert.That(eightHoursManaged, Is.EqualTo(twoHours * 6).Within(6));
            Assert.That(RegisterRules.OfflineIncome(1, shop, Phones, 10 * 3600d, 0, true), Is.EqualTo(eightHoursManaged));
        }

        [Test]
        public void NewPacks_GrantOnceAndWaitForTheGameToPayOut()
        {
            GameSave save = new GameSave { diamonds = 0 };
            Assert.IsTrue(MonetizationRules.GrantPurchase(save, MonetizationRules.Gems1000, "g"));
            Assert.AreEqual(1000, save.diamonds);
            Assert.IsTrue(MonetizationRules.GrantPurchase(save, MonetizationRules.GoldSmall, "s"));
            Assert.AreEqual(4 * 3600, save.pendingPackSeconds);
            Assert.IsTrue(MonetizationRules.GrantPurchase(save, MonetizationRules.ChestBundle, "c"));
            Assert.AreEqual(MonetizationRules.BundleChests, save.pendingGoldChests);
            Assert.IsFalse(MonetizationRules.GrantPurchase(save, MonetizationRules.ChestBundle, "c"));
            Assert.IsFalse(MonetizationRules.IsNonConsumable(MonetizationRules.GoldBig));
            Assert.AreEqual(30000, MonetizationRules.PackFloor(MonetizationRules.GoldBig));
        }
    }
}
