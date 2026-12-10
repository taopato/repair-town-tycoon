using System;
using System.IO;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class NextStepRulesTests
    {
        [Test]
        public void OpeningGuideAdvancesExactlyOneMilestoneAtATime()
        {
            var save = new GameSave();
            (StepKind kind, Action finish)[] milestones =
            {
                (StepKind.WaitRepairs, () => save.applianceJobs = 3),
                (StepKind.BuyStation, () => save.appliances.stations = 2),
                (StepKind.BuySpeed, () => save.appliances.speedLevel = 1),
                (StepKind.LevelUp, () => save.appliances.masteryLevel = 1),
                (StepKind.OpenShop, () => save.phones.unlocked = true),
                (StepKind.BuyStation, () => save.phones.stations = 2),
                (StepKind.BuyQueue, () => save.phones.queueLevel = 1),
                (StepKind.LevelUp, () => save.appliances.masteryLevel = 2),
                (StepKind.HireHelper, () => save.appliances.workers = 3),
                (StepKind.OpenShop, () => save.computers.unlocked = true)
            };
            for (int i = 0; i < milestones.Length; i++)
            {
                Assert.That(NextStepRules.Index(save), Is.EqualTo(i));
                NextStep next = NextStepRules.Current(save);
                Assert.That(next.kind, Is.EqualTo(milestones[i].kind));
                Assert.That(next.progress, Is.LessThan(next.target));
                milestones[i].finish();
            }
            Assert.That(NextStepRules.Index(save), Is.EqualTo(milestones.Length));
            Assert.That(NextStepRules.Current(save).shop, Is.EqualTo(2));
            Assert.That(NextStepRules.Current(save).kind, Is.EqualTo(StepKind.BuyStation));
            save.computers.stations = 2;
            Assert.That(NextStepRules.Current(save).kind, Is.EqualTo(StepKind.OpenShop));
            save.bicycles.unlocked = true;
            Assert.That(NextStepRules.Current(save).kind, Is.EqualTo(StepKind.OpenResale));
            save.city.electronics.unlocked = true;
            Assert.That(NextStepRules.Current(save).shop, Is.EqualTo(1));
            save.city.furnishings.unlocked = true;
            Assert.That(NextStepRules.Current(save).kind, Is.EqualTo(StepKind.MoveCity));
        }

        [TestCase(13)]
        [TestCase(14)]
        public void GuideUsesProgressAndPartialPaymentsFromOlderSaves(int version)
        {
            var path = Path.Combine(Path.GetTempPath(), "repair-town-next-step-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, "{\"version\":" + version + ",\"coins\":80,\"applianceJobs\":3,"
                    + "\"appliances\":{\"unlocked\":true,\"stations\":1,\"padPaid\":[17,0]},\"phones\":{}}");
                GameSave save = SaveSystem.Load(path, 3, 5, 7);
                var tuning = new ShopTuning[4];
                tuning[0].stationCosts = new[] { 70, 220 };

                NextStep next = NextStepRules.Current(save, tuning);
                Assert.That(NextStepRules.Index(save), Is.EqualTo(1));
                Assert.That(next.kind, Is.EqualTo(StepKind.BuyStation));
                Assert.That(next.progress, Is.EqualTo(1));
                Assert.That(next.target, Is.EqualTo(2));
                Assert.That(next.cost, Is.EqualTo(53));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
