using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class ArcadeRulesTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 22, 10, 0, 0, DateTimeKind.Utc);

        [Test]
        public void WorkshopCorner_TracksSeparateDailyPlayLimits()
        {
            GameSave save = new GameSave();
            for (int i = 0; i < MiniGameRules.FreePlaysPerDay; i++)
                Assert.IsTrue(MiniGameRules.UsePlay(save, Now, false));

            Assert.IsFalse(MiniGameRules.UsePlay(save, Now, false));
            Assert.AreEqual(MiniGameRules.AdPlaysPerDay, MiniGameRules.AdPlaysLeft(save, Now));
            for (int i = 0; i < MiniGameRules.AdPlaysPerDay; i++)
                Assert.IsTrue(MiniGameRules.UsePlay(save, Now, true));

            Assert.IsFalse(MiniGameRules.UsePlay(save, Now, true));
            Assert.AreEqual(MiniGameRules.FreePlaysPerDay, MiniGameRules.FreePlaysLeft(save, Now.AddDays(1)));
        }

        [Test]
        public void LoginCalendar_CountsDaysInARowAndRestartsAfterAGap()
        {
            GameSave save = new GameSave();
            Assert.AreEqual(0, LoginCalendar.Claim(save, Now));
            Assert.AreEqual(-1, LoginCalendar.Claim(save, Now.AddHours(3)));
            Assert.AreEqual(1, LoginCalendar.Claim(save, Now.AddDays(1)));
            Assert.AreEqual(2, LoginCalendar.Claim(save, Now.AddDays(2)));
            Assert.AreEqual(3, LoginCalendar.CollectedThisWeek(save, Now.AddDays(2)));
            Assert.AreEqual(0, LoginCalendar.TodayIndex(save, Now.AddDays(4)));
            for (int day = 0; day < 7; day++) LoginCalendar.Claim(save, Now.AddDays(10 + day));
            Assert.AreEqual(0, LoginCalendar.TodayIndex(save, Now.AddDays(17)));
        }

        [Test]
        public void NewChests_CostAndPayInValueOrder()
        {
            int previousCost = -1, previousGold = -1;
            foreach (int kind in BoxRules.DisplayOrder)
            {
                Assert.Greater(BoxRules.DiamondCost[kind], previousCost);
                int gold = BoxRules.Open(kind, 0.5).goldMinutes;
                Assert.Greater(gold, previousGold);
                previousCost = BoxRules.DiamondCost[kind];
                previousGold = gold;
            }
            Assert.GreaterOrEqual(BoxRules.Open(BoxRules.Diamond, 0.9).diamonds, 25);
        }

        [TestCase(0.2499, 30)]
        [TestCase(0.25, 0)]
        public void PaidGoldChest_PaysGuaranteedRewardsAndAtTheAdvertisedDiamondOdds(double roll, int diamonds)
        {
            BoxRules.Reward reward = BoxRules.Open(BoxRules.Gold, roll);

            Assert.AreEqual(120, reward.goldMinutes);
            Assert.AreEqual(15, reward.speedMinutes);
            Assert.AreEqual(diamonds, reward.diamonds);
        }
    }
}
