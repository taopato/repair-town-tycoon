using System;

namespace RepairTown
{
    public static class ComboRules
    {
        public const float Full = 1f;
        public const float IdleSeconds = 4f;
        public const float FireSeconds = 20f;
        public const float DecayPerSecond = 0.18f;

        public static float GainBox(float value) { return Math.Min(Full, Math.Max(0f, value) + 0.18f); }
        public static float GainRepair(float value) { return Math.Min(Full, Math.Max(0f, value) + 0.30f); }
        public static float GainTill(float value) { return Math.Min(Full, Math.Max(0f, value) + 0.25f); }
        public static float Decay(float value, float idle, float delta)
        {
            return idle < IdleSeconds ? value : Math.Max(0f, value - DecayPerSecond * Math.Max(0f, delta));
        }
        public static long DoubleIncome(long reward)
        {
            return reward > long.MaxValue / 2 ? long.MaxValue : Math.Max(0L, reward) * 2L;
        }
    }
}
