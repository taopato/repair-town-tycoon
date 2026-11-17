using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class GameplayRulesTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void MiniGame_PlaysAreLimitedPerDayAndResetTomorrow()
        {
            GameSave save = new GameSave();
            for (int i = 0; i < MiniGameRules.FreePlaysPerDay; i++) Assert.IsTrue(MiniGameRules.UsePlay(save, Now, false));
            Assert.IsFalse(MiniGameRules.UsePlay(save, Now, false));
            for (int i = 0; i < MiniGameRules.AdPlaysPerDay; i++) Assert.IsTrue(MiniGameRules.UsePlay(save, Now, true));
            Assert.IsFalse(MiniGameRules.UsePlay(save, Now, true));
            Assert.AreEqual(MiniGameRules.FreePlaysPerDay, MiniGameRules.FreePlaysLeft(save, Now.AddDays(1)));
        }

        [Test]
        public void MiniGame_RoundsGetHarderAndRewardsGrowWithHits()
        {
            Assert.Greater(MiniGameRules.ZoneWidth(0), MiniGameRules.ZoneWidth(2));
            Assert.Less(MiniGameRules.Speed(0), MiniGameRules.Speed(2));
            Assert.IsTrue(MiniGameRules.Hit(0.5f, 0.45f, 0));
            Assert.IsFalse(MiniGameRules.Hit(0.9f, 0.45f, 0));
            for (int hits = 0; hits < 3; hits++)
                Assert.Less(MiniGameRules.RewardSeconds(hits), MiniGameRules.RewardSeconds(hits + 1));
            Assert.AreEqual(0, MiniGameRules.RewardDiamonds(2));
            Assert.Greater(MiniGameRules.RewardDiamonds(3), 0);
        }

        [Test]
        public void ExtraCrew_SpeedUpRepairsNoticeably()
        {
            ShopSave shop = new ShopSave { unlocked = true, stations = 2, workers = 2 };
            float baseSpeed = EconomyRules.RepairSpeedFactor(shop, 0);
            shop.workers = 4;
            Assert.AreEqual(baseSpeed + 2 * EconomyRules.HelperSpeedBonus, EconomyRules.RepairSpeedFactor(shop, 0), 0.0001f);
            Assert.GreaterOrEqual(EconomyRules.HelperSpeedBonus, 0.2f);
        }
    }
}
