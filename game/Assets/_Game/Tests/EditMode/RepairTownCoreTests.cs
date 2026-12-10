using System;
using System.IO;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class RepairTownCoreTests
    {
        private string savePath;

        [SetUp]
        public void SetUp()
        {
            savePath = Path.Combine(Path.GetTempPath(), "repair-town-editmode-" + Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string suffix in new[] { "", ".bak", ".tmp" })
                if (File.Exists(savePath + suffix)) File.Delete(savePath + suffix);
        }

        [Test]
        public void SaveSystem_RoundTripAndBackupRecovery()
        {
            GameSave original = new GameSave { coins = 123, diamonds = 4 };
            original.appliances.stations = 2;
            SaveSystem.Save(savePath, original);
            original.coins = 456;
            SaveSystem.Save(savePath, original);

            GameSave loaded = SaveSystem.Load(savePath, 3, 5, 7);
            Assert.That(loaded.coins, Is.EqualTo(456));
            Assert.That(loaded.appliances.stations, Is.EqualTo(2));
            File.WriteAllText(savePath, "{broken-json");
            GameSave recovered = SaveSystem.Load(savePath, 3, 5, 7);
            Assert.That(recovered.coins, Is.EqualTo(123));
        }

        [Test]
        public void SaveSystem_LegacySaveMigratesWithoutLosingProgress()
        {
            File.WriteAllText(savePath, "{\"version\":1,\"coins\":321,\"language\":\"tr\",\"appliances\":{\"unlocked\":true,\"stations\":2,\"speedLevel\":1},\"phones\":{\"unlocked\":true,\"stations\":1}}");
            GameSave loaded = SaveSystem.Load(savePath, 3, 5, 7);

            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded.version, Is.EqualTo(14));
            Assert.That(loaded.coins, Is.EqualTo(321));
            Assert.That(loaded.appliances.stations, Is.EqualTo(2));
            Assert.That(loaded.appliances.workers, Is.EqualTo(2));
            Assert.That(loaded.phones.unlocked, Is.True);
            Assert.That(loaded.city, Is.Not.Null);
        }

        [Test]
        public void SaveSystem_V13TillBalanceIsCreditedExactlyOnce()
        {
            File.WriteAllText(savePath, "{\"version\":13,\"coins\":100,\"totalEarned\":250,\"appliances\":{\"unlocked\":true},\"phones\":{},\"tills\":[50,25,0,10],\"managers\":[true]}");
            GameSave loaded = SaveSystem.Load(savePath, 3, 5, 7);
            Assert.That(loaded.version, Is.EqualTo(14));
            Assert.That(loaded.coins, Is.EqualTo(185));
            Assert.That(loaded.totalEarned, Is.EqualTo(335));
            Assert.That(loaded.migratedTillCoins, Is.EqualTo(85));
            Assert.That(loaded.tills, Is.All.EqualTo(0L));
            Assert.That(loaded.managers, Is.EqualTo(new[] { true, false, false, false }));

            SaveSystem.Save(savePath, loaded);
            GameSave reloaded = SaveSystem.Load(savePath, 3, 5, 7);
            Assert.That(reloaded.coins, Is.EqualTo(185));
            Assert.That(reloaded.totalEarned, Is.EqualTo(335));
            Assert.That(reloaded.migratedTillCoins, Is.Zero);
        }

        [Test]
        public void ShopTransactions_RejectUnaffordableActionsWithoutMutatingSave()
        {
            GameSave save = new GameSave { coins = 59, diamonds = 1 };
            ShopSave first = save.appliances;
            Assert.That(ShopController.AddStation(save, first, new[] { 60, 140 }, 3), Is.EqualTo(ShopController.Result.NotEnoughCoins));
            Assert.That(ShopController.HireWorker(save, first, 0, 5, DateTime.UtcNow), Is.EqualTo(ShopController.Result.NotEnoughDiamonds));
            Assert.That(ShopController.Unlock(save, first, save.phones, 250), Is.EqualTo(ShopController.Result.NeedsPreviousStation));
            Assert.That(save.coins, Is.EqualTo(59));
            Assert.That(save.diamonds, Is.EqualTo(1));
            Assert.That(first.stations, Is.EqualTo(1));
            Assert.That(first.workers, Is.EqualTo(1));
            Assert.That(save.phones.unlocked, Is.False);
        }

        [Test]
        public void ShopTransactions_ChargeOnceAndRespectLimits()
        {
            GameSave save = new GameSave { coins = 500, diamonds = 5 };
            ShopSave first = save.appliances;
            Assert.That(ShopController.AddStation(save, first, new[] { 60, 140 }, 3), Is.EqualTo(ShopController.Result.Success));
            Assert.That(first.workers, Is.EqualTo(2), "a new bench comes with its technician");
            Assert.That(ShopController.Unlock(save, first, save.phones, 250), Is.EqualTo(ShopController.Result.Success));
            Assert.That(ShopController.Unlock(save, first, save.phones, 250), Is.EqualTo(ShopController.Result.LimitReached));
            Assert.That(save.coins, Is.EqualTo(190));
            Assert.That(ShopController.HireWorker(save, first, 0, 5, DateTime.UtcNow), Is.EqualTo(ShopController.Result.Success));
            Assert.That(save.diamonds, Is.EqualTo(2));
            Assert.That(first.workers, Is.EqualTo(3));
        }

        [Test]
        public void Economy_UpgradesKeepRaisingIncome()
        {
            ShopSave shop = new ShopSave { unlocked = true };
            double previous = EconomyRules.JobsPerSecond(shop, 9.5f, 16.4f);
            shop.stations = 2; shop.workers = 2;
            double twoBenches = EconomyRules.JobsPerSecond(shop, 9.5f, 16.4f);
            shop.stations = 3; shop.workers = 3;
            double threeBenches = EconomyRules.JobsPerSecond(shop, 9.5f, 16.4f);
            shop.speedLevel = 5;
            double faster = EconomyRules.JobsPerSecond(shop, 9.5f, 16.4f);
            Assert.That(twoBenches, Is.GreaterThan(previous));
            Assert.That(threeBenches, Is.GreaterThan(twoBenches));
            Assert.That(faster, Is.GreaterThan(threeBenches), "speed upgrades must not hit a fixed customer ceiling");
        }

        [Test]
        public void Economy_SpeedCostsContinueAfterHandSetPrices()
        {
            int[] costs = { 50, 100, 180 };
            Assert.That(EconomyRules.SpeedCost(costs, 0), Is.EqualTo(50));
            Assert.That(EconomyRules.SpeedCost(costs, 2), Is.EqualTo(180));
            Assert.That(EconomyRules.SpeedCost(costs, 3), Is.EqualTo(288));
            for (int level = 3; level < EconomyRules.MaxSpeedLevel; level++)
                Assert.That(EconomyRules.SpeedCost(costs, level), Is.GreaterThan(EconomyRules.SpeedCost(costs, level - 1)));
            GameSave save = new GameSave { coins = 1000000 };
            for (int i = 0; i < EconomyRules.MaxSpeedLevel; i++)
                Assert.That(ShopController.UpgradeSpeed(save, save.appliances, costs), Is.EqualTo(ShopController.Result.Success));
            Assert.That(ShopController.UpgradeSpeed(save, save.appliances, costs), Is.EqualTo(ShopController.Result.LimitReached));
        }

        [Test]
        public void Economy_FirstSessionPacing()
        {
            ShopTuning[] tuning =
            {
                Tuning("appliances", 120f / 13f), Tuning("phones", 4.2f), Tuning("computers", 7f), Tuning("bicycles", 21.75f)
            };
            SessionReport report = SessionSimulator.Run(tuning, 45 * 60);
            // The higher v19 unlock prices should spread the three shops through the first 45 minutes
            // while leaving enough income for repeated upgrades.
            Assert.That(report.unlockSecond[1], Is.InRange(90, 300));
            Assert.That(report.unlockSecond[2], Is.InRange(450, 900));
            Assert.That(report.unlockSecond[3], Is.InRange(1600, 2700));
            Assert.That(report.speedMaxedSecond[0], Is.EqualTo(-1).Or.GreaterThan(1500));
            Assert.That(report.purchasesMade, Is.GreaterThanOrEqualTo(80));
        }

        [Test]
        public void Construction_LevelUpStartsAtTwentySecondsAndCapsAtThreeMinutes()
        {
            Assert.That(BuildRules.OpeningSeconds(1), Is.EqualTo(45));
            Assert.That(BuildRules.OpeningSeconds(2), Is.EqualTo(90));
            Assert.That(BuildRules.OpeningSeconds(3), Is.EqualTo(180));
            Assert.That(BuildRules.LevelUpSeconds(2), Is.EqualTo(20));
            Assert.That(BuildRules.LevelUpSeconds(3), Is.EqualTo(35));
            Assert.That(BuildRules.LevelUpSeconds(30), Is.EqualTo(180));
            Assert.That(BuildRules.SkipDiamonds(61), Is.EqualTo(2));
        }

        private static ShopTuning Tuning(string key, float averageItemBonus)
        {
            ShopDefinition definition = UnityEngine.Resources.Load<ShopDefinition>("ShopDefinitions/" + key);
            Assert.That(definition, Is.Not.Null, key);
            ShopTuning tuning = definition.ToTuning();
            tuning.averageItemBonus = averageItemBonus;
            return tuning;
        }

        [Test]
        public void CustomerQueue_BlocksAtCapacityAndPhysicalSlotLimit()
        {
            Assert.That(CustomerQueuePolicy.CanAccept(29, 30, 4, 5, 5), Is.True);
            Assert.That(CustomerQueuePolicy.CanAccept(30, 30, 0, 5, 5), Is.False);
            Assert.That(CustomerQueuePolicy.CanAccept(2, 30, 5, 5, 7), Is.False);
            Assert.That(CustomerQueuePolicy.CanAccept(2, 30, 4, 7, 4), Is.False);
        }
    }
}
