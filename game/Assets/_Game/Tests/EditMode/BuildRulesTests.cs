using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class BuildRulesTests
    {
        [TestCase(0, 0)]
        [TestCase(1, 20)]
        [TestCase(2, 45)]
        [TestCase(3, 90)]
        public void OpeningTimesGrowByShop(int workshop, int seconds)
        {
            Assert.That(BuildRules.OpeningSeconds(workshop), Is.EqualTo(seconds));
        }

        [TestCase(2, 20)]
        [TestCase(3, 20)]
        [TestCase(4, 35)]
        [TestCase(30, 180)]
        [TestCase(int.MaxValue, 180)]
        public void FirstTwoRefitsTakeTwentySecondsAndLaterRefitsAreCapped(int newLevel, int seconds)
        {
            Assert.That(BuildRules.LevelUpSeconds(newLevel), Is.EqualTo(seconds));
        }

        [Test]
        public void DiamondPriceRemainsOnePerStartedMinute()
        {
            Assert.That(BuildRules.SkipDiamonds(20), Is.EqualTo(1));
            Assert.That(BuildRules.SkipDiamonds(60), Is.EqualTo(1));
            Assert.That(BuildRules.SkipDiamonds(61), Is.EqualTo(2));
        }
    }
}
