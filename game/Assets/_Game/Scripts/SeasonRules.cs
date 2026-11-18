using System;

namespace RepairTown
{
    public enum TownEvent { None, NewYear, RamadanFeast, SacrificeFeast, ChildrensDay, RepublicDay }

    // Which celebration the town is dressed for on the phone's date. The two religious holidays follow the lunar
    // calendar; the 2026-2030 first days below were checked against Diyanet's yearly lists
    // at vakithesaplama.diyanet.gov.tr.
    // The window starts on the eve and includes the day after the feast. After 2030 add new rows.
    public static class SeasonRules
    {
        private static readonly DateTime[] RamadanFeastFirstDays =
        {
            new DateTime(2026, 3, 20), new DateTime(2027, 3, 9), new DateTime(2028, 2, 26), new DateTime(2029, 2, 14), new DateTime(2030, 2, 4)
        };
        private static readonly DateTime[] SacrificeFeastFirstDays =
        {
            new DateTime(2026, 5, 27), new DateTime(2027, 5, 16), new DateTime(2028, 5, 5), new DateTime(2029, 4, 24), new DateTime(2030, 4, 13)
        };

        public static TownEvent EventOn(DateTime localDate)
        {
            DateTime day = localDate.Date;
            if ((day.Month == 12 && day.Day >= 20) || (day.Month == 1 && day.Day <= 6)) return TownEvent.NewYear;
            if (day.Month == 4 && day.Day >= 22 && day.Day <= 24) return TownEvent.ChildrensDay;
            if (day.Month == 10 && day.Day >= 28 && day.Day <= 30) return TownEvent.RepublicDay;
            if (InFeast(day, RamadanFeastFirstDays, 3)) return TownEvent.RamadanFeast;
            if (InFeast(day, SacrificeFeastFirstDays, 4)) return TownEvent.SacrificeFeast;
            return TownEvent.None;
        }

        // From the eve (one day early) to one day after the last feast day.
        private static bool InFeast(DateTime day, DateTime[] firstDays, int length)
        {
            foreach (DateTime first in firstDays)
                if (day >= first.AddDays(-1) && day <= first.AddDays(length)) return true;
            return false;
        }

        // A snowman stands in the plaza through the winter months.
        public static bool Snowman(DateTime localDate)
        {
            return WeatherRules.IsWinter(localDate);
        }
    }
}
