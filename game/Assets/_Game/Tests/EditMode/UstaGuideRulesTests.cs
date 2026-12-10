using NUnit.Framework;

namespace RepairTown
{
    public sealed class UstaGuideRulesTests
    {
        [Test]
        public void GuidePointsAtAnActiveBench()
        {
            Assert.AreEqual(UstaGuideKind.Bench, UstaGuideRules.Choose(1).kind);
            Assert.AreEqual(1, UstaGuideRules.Choose(1).bench);
            Assert.AreEqual(UstaGuideKind.None, UstaGuideRules.Choose(-1).kind);
        }
    }
}
