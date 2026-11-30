using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class UstaGuideRulesTests
    {
        [Test]
        public void EmptyHandsPointToRack()
        {
            Assert.AreEqual(UstaGuideKind.Rack, UstaGuideRules.Choose(false, 0, new[] { 0, 4 }, 2).kind);
        }

        [Test]
        public void CarriedPartsPointToNeediestOpenBench()
        {
            UstaGuideTarget target = UstaGuideRules.Choose(false, 3, new[] { 3, 1, 0 }, 2);
            Assert.AreEqual(UstaGuideKind.Bench, target.kind);
            Assert.AreEqual(1, target.bench);
        }

        [Test]
        public void ReadyCashTakesPriority()
        {
            Assert.AreEqual(UstaGuideKind.Cash, UstaGuideRules.Choose(true, 3, new[] { 0 }, 1).kind);
        }

        [Test]
        public void FullBenchesNeedNoDeliveryArrow()
        {
            Assert.AreEqual(UstaGuideKind.None, UstaGuideRules.Choose(false, 3, new[] { UstaRules.MaxParts }, 1).kind);
        }
    }
}
