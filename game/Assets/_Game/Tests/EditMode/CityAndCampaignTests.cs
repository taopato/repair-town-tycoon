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
        public void City_DistrictsAfterTheMetropolisChangeTheFeaturedTrade()
        {
            Assert.AreEqual(-1, CityRules.FeaturedShop(0));
            Assert.AreEqual(0, CityRules.FeaturedShop(1));
            Assert.AreEqual(2, CityRules.FeaturedShop(2));
            Assert.AreEqual(CityRules.FeaturedRewardFactor, CityRules.ShopRewardFactor(1, 0), 1e-9);
            Assert.AreEqual(CityRules.FeaturedRewardFactor, CityRules.ShopRewardFactor(2, 2), 1e-9);
            Assert.AreEqual(1d, CityRules.ShopRewardFactor(2, 0), 1e-9);
            var featured = new System.Collections.Generic.HashSet<int>();
            for (int city = CityRules.TierCount; city < CityRules.TierCount + CityRules.DistrictCount; city++)
                featured.Add(CityRules.FeaturedShop(city));
            Assert.AreEqual(4, featured.Count, "every trade gets a district");
            for (int city = CityRules.TierCount; city < 40; city++)
            {
                Assert.AreNotEqual(CityRules.FeaturedShop(city), CityRules.FeaturedShop(city + 1), "city " + city);
                int shop = CityRules.FeaturedShop(city);
                Assert.AreEqual(CityRules.FeaturedRewardFactor, CityRules.ShopRewardFactor(city, shop), 1e-9);
                Assert.AreEqual(1d, CityRules.ShopRewardFactor(city, (shop + 1) % 4), 1e-9);
            }
            Assert.AreEqual(0, CityRules.DistrictRound(CityRules.TierCount + CityRules.DistrictCount - 1));
            Assert.AreEqual(1, CityRules.DistrictRound(CityRules.TierCount + CityRules.DistrictCount));
        }

        [Test]
        public void City_LateCitiesNeverOverflowAndHudStaysShort()
        {
            for (int city = 0; city <= 60; city++)
            {
                Assert.Greater(CityRules.ScaleCost(7500, city), 0, "city " + city);
                Assert.Greater(CityRules.ScaleReward(2500, city), 0, "city " + city);
                Assert.Greater(RegisterRules.ManagerPrice(3, city), 0, "city " + city);
                foreach (int cost in CityRules.ScaleCosts(new[] { 120, 1200, 7500 }, city)) Assert.Greater(cost, 0, "city " + city);
            }
            Assert.AreEqual(CityRules.ScaleCost(100, CityRules.MaxScaledCity), CityRules.ScaleCost(100, CityRules.MaxScaledCity + 9));
            Assert.AreEqual(long.MaxValue, CityRules.ToLong(1e30));
            var en = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            Assert.AreEqual("99,999", CityRules.Compact(99999, en));
            Assert.AreEqual("123K", CityRules.Compact(123456, en));
            Assert.AreEqual("1.23M", CityRules.Compact(1234567, en));
            Assert.AreEqual("12.3B", CityRules.Compact(12345678901, en));
            Assert.LessOrEqual(CityRules.Compact(long.MaxValue, en).Length, 6);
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
            save.tills[1] = 300;
            save.managers[1] = true;
            save.buildUntilUtcTicks[0] = Now.AddMinutes(3).Ticks;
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
            Assert.AreEqual(0, save.tills[1]);
            Assert.IsFalse(save.managers[1]);
            Assert.AreEqual(0, save.buildUntilUtcTicks[0]);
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
