using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class UrgentRulesTests
    {
        [Test]
        public void ArrivalWindowIsOneToOneAndHalfMinutes()
        {
            Assert.AreEqual(60f, UrgentRules.NextDelay(0f));
            Assert.AreEqual(90f, UrgentRules.NextDelay(1f));
        }

        [Test]
        public void RescueRequiresTimeAndProximity()
        {
            Assert.IsTrue(UrgentRules.CanRescue(0.1f, 1.45f));
            Assert.IsFalse(UrgentRules.CanRescue(0f, 1f));
            Assert.IsFalse(UrgentRules.CanRescue(5f, 2f));
        }

        [Test]
        public void RewardAndTipAreBounded()
        {
            Assert.AreEqual(200, UrgentRules.RescueReward(100));
            Assert.AreEqual(long.MaxValue, UrgentRules.RescueReward(long.MaxValue));
            Assert.IsTrue(UrgentRules.DiamondTip(0.19f));
            Assert.IsFalse(UrgentRules.DiamondTip(0.20f));
        }
    }
}
