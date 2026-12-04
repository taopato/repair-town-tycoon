namespace RepairTown
{
    public enum UstaGuideKind { None, Bench, Cash }

    public struct UstaGuideTarget
    {
        public UstaGuideKind kind;
        public int bench;
    }

    // Pure target selection, shared by the live arrow and the automated tour.
    public static class UstaGuideRules
    {
        public static UstaGuideTarget Choose(bool cashReady, int activeBench)
        {
            if (cashReady) return new UstaGuideTarget { kind = UstaGuideKind.Cash, bench = -1 };
            return new UstaGuideTarget { kind = activeBench >= 0 ? UstaGuideKind.Bench : UstaGuideKind.None, bench = activeBench };
        }
    }
}
