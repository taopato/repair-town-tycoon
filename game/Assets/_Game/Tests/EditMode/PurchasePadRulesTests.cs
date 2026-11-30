using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class PurchasePadRulesTests
    {
        [Test]
        public void PartialPaymentSurvivesNormalization()
        {
            ShopSave shop = new ShopSave { padPaid = new long[] { 45 } };
            PurchasePadRules.Normalize(shop);
            Assert.AreEqual(45, shop.padPaid[0]);
            Assert.AreEqual(0, shop.padPaid[1]);
            Assert.AreEqual(0, shop.padPaid[2]);
        }

        [Test]
        public void StationMenuOnlyChargesRemainder()
        {
            GameSave save = new GameSave { coins = 55 };
            ShopSave shop = new ShopSave { unlocked = true, padPaid = new long[] { 45, 0 } };
            Assert.AreEqual(ShopController.Result.Success, ShopController.AddStation(save, shop, new[] { 100, 200 }, 3));
            Assert.AreEqual(0, save.coins);
            Assert.AreEqual(2, shop.stations);
            Assert.AreEqual(0, shop.padPaid[0]);
        }

        [Test]
        public void TickNeverChargesMoreThanBalanceOrRemainder()
        {
            Assert.AreEqual(5, PurchasePadRules.TickCharge(100, 95, 100, 1f));
            Assert.AreEqual(3, PurchasePadRules.TickCharge(100, 0, 3, 1f));
            Assert.AreEqual(0, PurchasePadRules.TickCharge(100, 100, 3, 1f));
        }

        [Test]
        public void RackPriceGrowsAndLevelIsClamped()
        {
            Assert.AreEqual(50, PurchasePadRules.RackPrice(80, 0));
            Assert.AreEqual(120, PurchasePadRules.RackPrice(120, 1));
            ShopSave shop = new ShopSave { rackLevel = 99 };
            PurchasePadRules.Normalize(shop);
            Assert.AreEqual(3, shop.rackLevel);
        }
    }
}
