using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class ArcadeRulesTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 22, 10, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Plays_AreCountedPerGameAndResetNextDay()
        {
            GameSave save = new GameSave { arcadeFree = null, arcadeAd = null };
            for (int i = 0; i < ArcadeRules.FreePerDay; i++) Assert.IsTrue(ArcadeRules.UsePlay(save, ArcadeRules.Screw, Now, false));
            Assert.IsFalse(ArcadeRules.UsePlay(save, ArcadeRules.Screw, Now, false));
            Assert.AreEqual(ArcadeRules.FreePerDay, ArcadeRules.FreeLeft(save, ArcadeRules.Wire, Now));
            Assert.IsTrue(ArcadeRules.UsePlay(save, ArcadeRules.Screw, Now, true));
            Assert.AreEqual(ArcadeRules.FreePerDay, ArcadeRules.FreeLeft(save, ArcadeRules.Screw, Now.AddDays(1)));
        }

        [Test]
        public void Rewards_GrowWithScoreAndScrewsSpeedUp()
        {
            Assert.Less(ArcadeRules.ScrewRewardSeconds(3), ArcadeRules.ScrewRewardSeconds(22));
            Assert.AreEqual(3, ArcadeRules.ScrewStars(25));
            Assert.Less(ArcadeRules.ScrewUpSeconds(18f), ArcadeRules.ScrewUpSeconds(0f));
            Assert.GreaterOrEqual(ArcadeRules.ScrewSpawnSeconds(60f), 0.32f);
            Assert.Less(ArcadeRules.WireRewardSeconds(1), ArcadeRules.WireRewardSeconds(3));
        }

        [Test]
        public void Sockets_AreAlwaysShuffled()
        {
            Random random = new Random(7);
            for (int n = 0; n < 50; n++)
            {
                int[] order = ArcadeRules.ShuffledSockets(random);
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, order);
                CollectionAssert.AreNotEqual(new[] { 0, 1, 2, 3 }, order);
            }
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
            Assert.GreaterOrEqual(BoxRules.Open(BoxRules.Diamond, 0.9).diamonds, 40);
        }
    }
}
