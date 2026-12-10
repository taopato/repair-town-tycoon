using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class FeatureGateTests
    {
        [Test]
        public void FeatureAppearsAtItsMilestoneAndIsAnnouncedOnlyOnce()
        {
            var save = new GameSave();
            Assert.That(FeatureGate.Unlocked(Feature.Goals, save), Is.False);
            Assert.That(FeatureGate.Unlocked(Feature.Company, save), Is.False);
            Assert.That(FeatureGate.MarkSeen(Feature.Goals, save), Is.False);

            save.applianceJobs = 3;
            save.appliances.stations = 2;
            save.appliances.speedLevel = 1;
            save.appliances.masteryLevel = 1;
            Assert.That(FeatureGate.MarkSeen(Feature.Goals, save), Is.True);
            Assert.That(FeatureGate.MarkSeen(Feature.Goals, save), Is.False);
            Assert.That(FeatureGate.Unlocked(Feature.Rewards, save), Is.False);

            save.playSeconds = 899;
            Assert.That(FeatureGate.Unlocked(Feature.Friends, save), Is.False);
            save.playSeconds++;
            Assert.That(FeatureGate.Unlocked(Feature.Friends, save), Is.True);
        }

        [Test]
        public void ExistingPlayersRetainUnlockedFeatures()
        {
            var legacy = new GameSave { version = 13 };
            Assert.That(FeatureGate.Unlocked(Feature.Friends, legacy), Is.True);
            var migrated = new GameSave { legacyFeatureAccess = true };
            Assert.That(FeatureGate.Unlocked(Feature.Arcade, migrated), Is.True);
        }
    }
}
