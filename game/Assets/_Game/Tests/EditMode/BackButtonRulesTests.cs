using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class BackButtonRulesTests
    {
        [TestCase("settingsClose")]
        [TestCase("supportClose")]
        [TestCase("shopX")]
        [TestCase("exitStay")]
        [TestCase("rateLater")]
        [TestCase("moveLater")]
        [TestCase("companyCancel")]
        public void BackClosesWindows(string key)
        {
            Assert.That(BackButtonRules.Dismisses(key), Is.True);
        }

        [TestCase("exitLeave")]
        [TestCase("supportWipe")]
        [TestCase("accountDelete")]
        [TestCase("rateYes")]
        [TestCase("moveConfirm")]
        [TestCase("bzPlace")]
        [TestCase("")]
        [TestCase(null)]
        public void BackNeverConfirmsBuysOrDeletes(string key)
        {
            Assert.That(BackButtonRules.Dismisses(key), Is.False);
        }
    }
}
