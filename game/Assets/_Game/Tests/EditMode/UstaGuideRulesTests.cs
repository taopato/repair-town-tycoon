using NUnit.Framework;

namespace RepairTown
{
    public sealed class UstaGuideRulesTests
    {
        [Test]
        public void CashTakesPriorityOverAnActiveBench()
        {
            Assert.AreEqual(UstaGuideKind.Cash, UstaGuideRules.Choose(true, 1).kind);
            Assert.AreEqual(1, UstaGuideRules.Choose(false, 1).bench);
            Assert.AreEqual(UstaGuideKind.None, UstaGuideRules.Choose(false, -1).kind);
        }
    }
}
