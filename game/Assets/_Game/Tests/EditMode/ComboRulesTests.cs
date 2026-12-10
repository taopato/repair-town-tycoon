using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class ComboRulesTests
    {
        [Test]
        public void BoxAndTwoRepairsFillMostOfTheMeter()
        {
            float afterBox = ComboRules.GainBox(0f);
            Assert.That(ComboRules.GainRepair(ComboRules.GainRepair(afterBox)), Is.EqualTo(0.78f).Within(0.0001f));
        }
        [Test] public void MeterStopsAtFull() { Assert.AreEqual(1f, ComboRules.GainRepair(0.95f)); }
        [Test] public void DecayStartsAfterFourSeconds() { Assert.AreEqual(0.8f, ComboRules.Decay(0.8f, 3.9f, 1f)); Assert.Less(ComboRules.Decay(0.8f, 4f, 1f), 0.8f); }
        [Test] public void FireDoublesIncomeWithoutOverflow() { Assert.AreEqual(200L, ComboRules.DoubleIncome(100)); Assert.AreEqual(long.MaxValue, ComboRules.DoubleIncome(long.MaxValue)); }
    }
}
