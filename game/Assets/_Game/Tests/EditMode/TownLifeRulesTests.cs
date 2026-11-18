using System;
using NUnit.Framework;

namespace RepairTown.Tests
{
    public sealed class TownLifeRulesTests
    {
        [Test]
        public void Weather_ShowersAreRareShortAndSnowInWinter()
        {
            DateTime start = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            int wetMinutes = 0, total = 0;
            bool sawRain = false;
            for (int minute = 0; minute < 24 * 60 * 10; minute++)
            {
                double intensity = WeatherRules.Intensity(start.AddMinutes(minute));
                Assert.That(intensity, Is.InRange(0d, 1d));
                if (intensity > 0d) wetMinutes++;
                if (intensity >= 1d) sawRain = true;
                total++;
            }
            Assert.IsTrue(sawRain);
            Assert.That(wetMinutes / (double)total, Is.InRange(0.03d, 0.15d));
            Assert.IsTrue(WeatherRules.IsWinter(new DateTime(2026, 1, 10)));
            Assert.IsFalse(WeatherRules.IsWinter(new DateTime(2026, 7, 10)));
        }

        [Test]
        public void Seasons_HolidaysAndNightShift()
        {
            Assert.AreEqual(TownEvent.NewYear, SeasonRules.EventOn(new DateTime(2026, 12, 31)));
            Assert.AreEqual(TownEvent.RepublicDay, SeasonRules.EventOn(new DateTime(2026, 10, 29)));
            Assert.AreEqual(TownEvent.ChildrensDay, SeasonRules.EventOn(new DateTime(2027, 4, 23)));
            Assert.AreEqual(TownEvent.RamadanFeast, SeasonRules.EventOn(new DateTime(2026, 3, 20)));
            Assert.AreEqual(TownEvent.SacrificeFeast, SeasonRules.EventOn(new DateTime(2026, 5, 28)));
            Assert.AreEqual(TownEvent.None, SeasonRules.EventOn(new DateTime(2026, 7, 15)));
            Assert.AreEqual(400L, NightShiftRules.Cost(new[] { 100, 300 }));
            Assert.AreEqual(1.25d, NightShiftRules.IncomeFactor(true, 0.1), 1e-9);
            Assert.AreEqual(1d, NightShiftRules.IncomeFactor(true, 0.9), 1e-9);
            Assert.AreEqual(1d, NightShiftRules.IncomeFactor(false, 0.1), 1e-9);
        }
    }
}
