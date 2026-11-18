using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class DayNightRulesTests
    {
        [Test]
        public void DayNight_CycleAndClockGiveSensibleLight()
        {
            DateTime utc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(5d / 24d, DayNightRules.DayFraction(DayNightRules.ModeCycle, utc, utc), 1e-9);
            Assert.AreEqual(15d / 24d, DayNightRules.DayFraction(DayNightRules.ModeCycle, utc.AddMinutes(12), utc), 1e-9);
            Assert.AreEqual(20d / 24d, DayNightRules.DayFraction(DayNightRules.ModeCycle, utc.AddMinutes(18), utc), 1e-9);
            Assert.AreEqual(0.5d / 24d, DayNightRules.DayFraction(DayNightRules.ModeCycle, utc.AddMinutes(21), utc), 1e-9);
            Assert.AreEqual(0.75d, DayNightRules.DayFraction(DayNightRules.ModeRealClock, utc, new DateTime(2026, 5, 3, 18, 0, 0)), 1e-9);
            Assert.AreEqual(1d, DayNightRules.Daylight(0.5), 1e-9);
            Assert.AreEqual(0d, DayNightRules.Daylight(0.1), 1e-9);
            Assert.That(DayNightRules.Daylight(19.0 / 24.0), Is.GreaterThan(0d).And.LessThan(1d));
            Assert.IsTrue(DayNightRules.LampsOn(22.0 / 24.0));
            Assert.IsFalse(DayNightRules.LampsOn(0.5));
            Assert.AreEqual(62d, DayNightRules.SunElevation(0.5), 1e-6);
            Assert.That(DayNightRules.GoldenHour(18.6 / 24.0), Is.GreaterThan(0.9d));
            Assert.AreEqual(0d, DayNightRules.GoldenHour(0.5), 1e-9);
        }
    }
}
