namespace RepairTown
{
    public enum UstaGuideKind { None, Rack, Bench, Cash }

    public struct UstaGuideTarget
    {
        public UstaGuideKind kind;
        public int bench;
    }

    // Pure target selection, shared by the live arrow and the automated tour.
    public static class UstaGuideRules
    {
        public static UstaGuideTarget Choose(bool cashReady, int carried, int[] benchParts, int stationCount)
        {
            if (cashReady) return new UstaGuideTarget { kind = UstaGuideKind.Cash, bench = -1 };
            if (carried <= 0) return new UstaGuideTarget { kind = UstaGuideKind.Rack, bench = -1 };
            if (benchParts == null) return new UstaGuideTarget { kind = UstaGuideKind.None, bench = -1 };
            int best = -1, fewest = UstaRules.MaxParts;
            for (int i = 0; i < stationCount && i < benchParts.Length; i++)
            {
                if (benchParts[i] >= fewest) continue;
                best = i;
                fewest = benchParts[i];
            }
            return new UstaGuideTarget { kind = best < 0 ? UstaGuideKind.None : UstaGuideKind.Bench, bench = best };
        }
    }
}
