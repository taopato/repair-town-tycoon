using System;

namespace RepairTown
{
    public static class UrgentRules
    {
        public const float RescueSeconds = 10f;
        public const float ReachDistance = 1.45f;

        public static float NextDelay(float roll) { return 60f + 30f * Math.Max(0f, Math.Min(1f, roll)); }
        public static bool CanRescue(float remaining, float distance) { return remaining > 0f && distance <= ReachDistance; }
        public static long RescueReward(long normalReward) { return normalReward > long.MaxValue / 2 ? long.MaxValue : Math.Max(0, normalReward) * 2; }
        public static bool DiamondTip(float roll) { return roll < 0.20f; }
    }
}
