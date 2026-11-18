using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class DecorRulesTests
    {
        [Test]
        public void Decor_ThreeLevelsCostMoreAndPayMore()
        {
            int[] stationCosts = { 100, 300 };
            Assert.AreEqual(150, DecorRules.Cost(stationCosts, 0));
            Assert.Less(DecorRules.Cost(stationCosts, 0), DecorRules.Cost(stationCosts, 1));
            Assert.Less(DecorRules.Cost(stationCosts, 1), DecorRules.Cost(stationCosts, 2));
            Assert.AreEqual(0, DecorRules.Cost(stationCosts, DecorRules.MaxLevel));
            Assert.AreEqual(1d, DecorRules.IncomeFactor(0), 1e-9);
            Assert.AreEqual(1.18d, DecorRules.IncomeFactor(3), 1e-9);
            Assert.AreEqual(1.18d, DecorRules.IncomeFactor(9), 1e-9);
        }
    }
}
