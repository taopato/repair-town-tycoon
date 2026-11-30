using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class UstaRulesTests
    {
        [Test]
        public void Parts_UseAndRefillWithinLimits()
        {
            GameSave save = new GameSave();
            UstaRules.Normalize(save);
            Assert.AreEqual(UstaRules.Workshops * UstaRules.MaxBenches, save.benchParts.Length);
            Assert.AreEqual(UstaRules.MaxParts, save.benchParts[UstaRules.Slot(2, 1)]);
            Assert.IsFalse(UstaRules.AddPart(save, 2, 1));
            for (int i = 0; i < UstaRules.MaxParts; i++) Assert.IsTrue(UstaRules.UsePart(save, 2, 1));
            Assert.IsFalse(UstaRules.UsePart(save, 2, 1));
            Assert.IsTrue(UstaRules.AddPart(save, 2, 1));
            Assert.AreEqual(1, save.benchParts[UstaRules.Slot(2, 1)]);
            Assert.AreEqual(UstaRules.Workshops, save.apprentices.Length);
        }

        [Test]
        public void Speed_EmptyBenchSlowerHelpFaster()
        {
            Assert.AreEqual(1f, UstaRules.RepairFactor(2, false), 1e-6);
            Assert.AreEqual(UstaRules.NoPartsFactor, UstaRules.RepairFactor(0, false), 1e-6);
            Assert.AreEqual(UstaRules.HelpFactor, UstaRules.RepairFactor(3, true), 1e-6);
            Assert.Less(UstaRules.CarryCapacity(1), UstaRules.CarryCapacity(4));
            Assert.Less(UstaRules.ApprenticePrice(0, 0), UstaRules.ApprenticePrice(3, 0));
        }
    }
}
