using System;

namespace RepairTown
{
    // Time of day for the town. The default is a 24-minute day: 18 minutes of daylight from dawn to dusk and a
    // 6-minute night, so a play session shows morning, a golden evening and night lights without long darkness.
    // Players can switch to the phone's clock instead.
    public static class DayNightRules
    {
        public const int ModeCycle = 0;
        public const int ModeRealClock = 1;
        public const double CycleMinutes = 24.0;

        // 0 = midnight, 0.25 = 06:00, 0.5 = noon, 0.75 = 18:00.
        public static double DayFraction(int mode, DateTime utcNow, DateTime localNow)
        {
            if (mode == ModeRealClock) return localNow.TimeOfDay.TotalHours / 24.0;
            double seconds = (utcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            double cycle = seconds / (CycleMinutes * 60.0);
            double u = cycle - Math.Floor(cycle);
            // Three quarters of the real cycle is daytime (05:00-20:00), one quarter the short night (20:00-05:00).
            double hour = u < 0.75 ? 5.0 + 15.0 * (u / 0.75) : 20.0 + 9.0 * ((u - 0.75) / 0.25);
            return (hour % 24.0) / 24.0;
        }

        // 1 in full day, 0 in full night, smooth through dawn (05:00–07:00) and dusk (18:00–20:00).
        public static double Daylight(double t)
        {
            double hour = t * 24.0;
            if (hour < 5.0 || hour >= 20.0) return 0.0;
            if (hour < 7.0) return Smooth((hour - 5.0) / 2.0);
            if (hour < 18.0) return 1.0;
            return 1.0 - Smooth((hour - 18.0) / 2.0);
        }

        // 1 around 06:30 and 18:30 (warm low sun), 0 at noon and at night.
        public static double GoldenHour(double t)
        {
            double hour = t * 24.0;
            double morning = 1.0 - Math.Min(1.0, Math.Abs(hour - 6.5) / 1.6);
            double evening = 1.0 - Math.Min(1.0, Math.Abs(hour - 18.6) / 1.8);
            return Math.Max(0.0, Math.Max(morning, evening));
        }

        // Sun height in degrees: 8 at sunrise and sunset, 62 at noon. At night the moon light stays at 35.
        public static double SunElevation(double t)
        {
            double daylight = Daylight(t);
            double arc = Math.Sin(Math.PI * Clamp01((t * 24.0 - 6.0) / 12.0));
            return daylight <= 0.0 ? 35.0 : 8.0 + 54.0 * arc;
        }

        // Compass direction the light comes from: east in the morning, south at noon, west in the evening.
        public static double SunYaw(double t)
        {
            return 90.0 + 180.0 * Clamp01((t * 24.0 - 6.0) / 12.0);
        }

        // Street lamps switch on before it is fully dark and off after sunrise.
        public static bool LampsOn(double t)
        {
            return Daylight(t) < 0.55;
        }

        private static double Smooth(double x)
        {
            x = Clamp01(x);
            return x * x * (3.0 - 2.0 * x);
        }

        private static double Clamp01(double x)
        {
            return x < 0.0 ? 0.0 : x > 1.0 ? 1.0 : x;
        }
    }
}
