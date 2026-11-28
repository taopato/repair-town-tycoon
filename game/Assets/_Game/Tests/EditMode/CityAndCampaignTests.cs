using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class CityAndCampaignTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void City_EachNewCityPaysFasterThanItCosts()
        {
            Assert.AreEqual(1d, CityRules.RewardMultiplier(0), 1e-9);
            Assert.AreEqual(1d, CityRules.CostMultiplier(0), 1e-9);
            for (int city = 1; city < 5; city++)
            {
                Assert.Greater(CityRules.RewardMultiplier(city), CityRules.CostMultiplier(city));
                Assert.Greater(CityRules.RewardMultiplier(city) / CityRules.CostMultiplier(city), CityRules.RewardMultiplier(city - 1) / CityRules.CostMultiplier(city - 1));
            }
            Assert.AreEqual(2, CityRules.Tier(7));
            CollectionAssert.AreEqual(new[] { 30, 60 }, CityRules.ScaleCosts(new[] { 10, 20 }, 1));
        }

        [Test]
        public void City_MovingKeepsTheCompanyAndResetsTheShops()
        {
            GameSave save = new GameSave { coins = 999999, diamonds = 77, companyName = "Çetintürk", logoColor = 3, removeAds = true };
            save.phones.unlocked = true;
            save.appliances.stations = 3;
            save.computers.unlocked = true;
            save.bicycles.unlocked = true;
            save.city.electronics.unlocked = true;
            Assert.IsFalse(CityRules.CanMove(save));
            save.city.furnishings.unlocked = true;
            save.workerNames.Add("Usta Ali");
            Assert.IsTrue(CityRules.CanMove(save));
            CityRules.MoveToNextCity(save);
            Assert.AreEqual(1, save.cityIndex);
            Assert.AreEqual("Çetintürk", save.companyName);
            Assert.AreEqual(3, save.logoColor);
            Assert.AreEqual(77, save.diamonds);
            Assert.IsTrue(save.removeAds);
            Assert.AreEqual("Usta Ali", save.workerNames[0]);
            Assert.IsTrue(save.appliances.unlocked);
            Assert.AreEqual(1, save.appliances.stations);
            Assert.IsFalse(save.phones.unlocked);
            Assert.IsFalse(CityRules.CanMove(save));
            Assert.AreEqual(CityRules.ScaleCost(CityRules.StartCoins, 1), save.coins);
        }

        [Test]
        public void Campaigns_StackWithinCapsAndExpire()
        {
            GameSave save = new GameSave();
            Assert.AreEqual(1d, CampaignRules.IncomeMultiplier(save, Now), 1e-9);
            CampaignRules.Start(save, CampaignKind.RoadBillboards, Now);
            CampaignRules.Start(save, CampaignKind.Newspaper, Now);
            Assert.AreEqual(1.5 * 1.5, CampaignRules.IncomeMultiplier(save, Now), 1e-9);
            Assert.AreEqual(1d + 0.5 + 0.25, CampaignRules.DemandMultiplier(save, Now), 1e-9);
            Assert.IsFalse(CampaignRules.CanStart(save, CampaignKind.Newspaper, Now));
            foreach (CampaignRules.Campaign c in CampaignRules.All) CampaignRules.Start(save, c.kind, Now);
            Assert.AreEqual(CampaignRules.MaxIncomeMultiplier, CampaignRules.IncomeMultiplier(save, Now), 1e-9);
            Assert.AreEqual(CampaignRules.MaxDemandMultiplier, CampaignRules.DemandMultiplier(save, Now), 1e-9);
            Assert.AreEqual(1d, CampaignRules.IncomeMultiplier(save, Now.AddHours(2)), 1e-9);
        }

        [Test]
        public void Campaigns_RadioIsTheRewardedBoostAndBigScreensNeedTheMetropolis()
        {
            GameSave save = new GameSave();
            CampaignRules.Start(save, CampaignKind.Radio, Now);
            Assert.IsTrue(MonetizationRules.BoostActive(save, Now));
            Assert.AreEqual(2d, CampaignRules.IncomeMultiplier(save, Now), 1e-9);
            Assert.IsFalse(CampaignRules.Available(CampaignKind.Television, 0));
            Assert.IsTrue(CampaignRules.Available(CampaignKind.Television, 1));
            Assert.IsFalse(CampaignRules.Available(CampaignKind.CityScreens, 1));
            Assert.IsTrue(CampaignRules.Available(CampaignKind.CityScreens, 2));
        }

        [Test]
        public void Campaigns_OldSavesGetATimerSlotPerCampaign()
        {
            GameSave save = new GameSave { campaignUntilUtcTicks = new long[] { 5 } };
            CampaignRules.Normalize(save);
            Assert.AreEqual(CampaignRules.KindCount, save.campaignUntilUtcTicks.Length);
            Assert.AreEqual(5, save.campaignUntilUtcTicks[0]);
        }
    }
}
