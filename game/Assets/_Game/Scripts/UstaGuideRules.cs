namespace RepairTown
{
    public enum UstaGuideKind { None, Bench }

    public struct UstaGuideTarget
    {
        public UstaGuideKind kind;
        public int bench;
    }

    // Pure target selection, shared by the live arrow and the automated tour.
    public static class UstaGuideRules
    {
        public static UstaGuideTarget Choose(int activeBench)
        {
            return new UstaGuideTarget { kind = activeBench >= 0 ? UstaGuideKind.Bench : UstaGuideKind.None, bench = activeBench };
        }
    }
}
