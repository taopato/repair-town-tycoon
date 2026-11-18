using System;

namespace RepairTown
{
    public enum WeatherKind { Clear, Rain, Snow }

    // Weather that everyone sees the same way at the same moment: each 24-minute day has a 35% chance of one
    // shower lasting 4-6 minutes at a fixed point in that day. In December, January and February it snows instead.
    public static class WeatherRules
    {
        private const double DayMinutes = DayNightRules.CycleMinutes;

        public static WeatherKind Kind(DateTime utcNow, DateTime localNow)
        {
            return Intensity(utcNow) <= 0.0 ? WeatherKind.Clear : IsWinter(localNow) ? WeatherKind.Snow : WeatherKind.Rain;
        }

        public static bool IsWinter(DateTime localNow)
        {
            return localNow.Month == 12 || localNow.Month <= 2;
        }

        // 0 when dry; rises to 1 over 30 s at the start of a shower and falls back over 30 s at its end.
        public static double Intensity(DateTime utcNow)
        {
            double minutes = (utcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes;
            long day = (long)Math.Floor(minutes / DayMinutes);
            double inDay = minutes - day * DayMinutes;
            uint hash = Hash(day);
            if (hash % 100 >= 35) return 0.0;
            double start = 2.0 + (hash / 100 % 1500) / 100.0;   // 2 .. 17 minutes into the day
            double length = 4.0 + (hash / 150000 % 200) / 100.0; // 4 .. 6 minutes
            double t = inDay - start;
            if (t <= 0.0 || t >= length) return 0.0;
            return Math.Min(1.0, Math.Min(t, length - t) * 2.0);
        }

        private static uint Hash(long day)
        {
            unchecked
            {
                uint h = (uint)day * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }
        }
    }
}
