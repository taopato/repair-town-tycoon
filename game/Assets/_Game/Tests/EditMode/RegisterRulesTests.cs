using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class RegisterRulesTests
    {
        private static readonly ShopTuning Phones = new ShopTuning { arrivalSeconds = 4f, repairSeconds = 6f, reward = 12 };

        [Test]
        public void Till_FillsToCapacityAndRefusesTheRest()
        {
            long till = 0;
            Assert.AreEqual(30, RegisterRules.Deposit(ref till, 50, 30));
            Assert.AreEqual(20, RegisterRules.Deposit(ref till, 50, 30));
            Assert.AreEqual(50, till);
            Assert.IsTrue(RegisterRules.Full(till, 50));
            Assert.AreEqual(0, RegisterRules.Deposit(ref till, 50, 10));
            Assert.AreEqual(1f, RegisterRules.Fill(till, 50));
            Assert.AreEqual(0, RegisterRules.Deposit(ref till, 50, -5));
        }

        [Test]
        public void Capacity_IsSecondsOfIncomeButNeverBelowTwoPayments()
        {
            ShopSave shop = new ShopSave { unlocked = true, stations = 2, workers = 2 };
            double perSecond = RegisterRules.IncomePerSecond(1, shop, Phones);
            Assert.Greater(perSecond, 0d);
            long capacity = RegisterRules.Capacity(1, perSecond, 0, 0);
            Assert.GreaterOrEqual(capacity, RegisterRules.MinCapacity);
            Assert.AreEqual(500, RegisterRules.Capacity(1, perSecond, 0, 250));
            Assert.AreEqual(0d, RegisterRules.IncomePerSecond(1, new ShopSave(), Phones));
        }

        [Test]
        public void OfflineIncome_IsCappedLikeTheOldOfflineReward()
        {
            ShopSave shop = new ShopSave { unlocked = true, stations = 1, workers = 1 };
            long twoHours = RegisterRules.OfflineIncome(1, shop, Phones, 2 * 3600d, 0);
            Assert.AreEqual(twoHours, RegisterRules.OfflineIncome(1, shop, Phones, 10 * 3600d, 0));
            Assert.AreEqual(0, RegisterRules.OfflineIncome(1, shop, Phones, 0d, 0));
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
