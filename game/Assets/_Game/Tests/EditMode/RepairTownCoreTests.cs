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
            Assert.That(loaded.version, Is.EqualTo(13));
            Assert.That(loaded.coins, Is.EqualTo(321));
            Assert.That(loaded.appliances.stations, Is.EqualTo(2));
            Assert.That(loaded.appliances.workers, Is.EqualTo(2));
            Assert.That(loaded.phones.unlocked, Is.True);
            Assert.That(loaded.city, Is.Not.Null);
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
            Assert.That(ShopController.Unlock(save, first, save.phones, 250), Is.EqualTo(ShopController.Result.Success));
            Assert.That(ShopController.Unlock(save, first, save.phones, 250), Is.EqualTo(ShopController.Result.LimitReached));
            Assert.That(save.coins, Is.EqualTo(190));
            Assert.That(ShopController.HireWorker(save, first, 0, 5, DateTime.UtcNow), Is.EqualTo(ShopController.Result.Success));
            Assert.That(save.diamonds, Is.EqualTo(3));
            Assert.That(first.workers, Is.EqualTo(2));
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
