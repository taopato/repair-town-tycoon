using System;

namespace RepairTown
{
    [Serializable]
    public sealed class BuildingRenovationSave
    {
        public int level = 1;
        public int rewardedLevel = 1;
        public long[] invested = new long[6];
        public long constructionStartedUtcTicks;
        public long constructionEndsUtcTicks;
    }

    public enum RenovationPart { Floor, Lighting, Shelves, Workbenches, Equipment, Exterior }

    public static class BuildingInvestment
    {
        // First workshop vertical slice. Costs are small enough to reach during real play.
        public const int MaxLevel = 2;
        public const int PartCount = 6;
        public static readonly long[] Costs = { 80, 120, 160, 200, 220, 260 };
        public const long SmallContribution = 50;
        public const long LargeContribution = 500;
        public const int BaseConstructionSeconds = 180;

        public static void Normalize(BuildingRenovationSave state)
        {
            if (state.invested == null || state.invested.Length != PartCount)
            {
                long[] previous = state.invested;
                state.invested = new long[PartCount];
                if (previous != null) Array.Copy(previous, state.invested, Math.Min(previous.Length, PartCount));
            }
            state.level = Math.Max(1, Math.Min(MaxLevel, state.level));
            state.rewardedLevel = Math.Max(1, Math.Min(state.level, state.rewardedLevel));
            state.constructionStartedUtcTicks = Math.Max(0, state.constructionStartedUtcTicks);
            state.constructionEndsUtcTicks = Math.Max(0, state.constructionEndsUtcTicks);
            if (state.level >= MaxLevel) state.constructionEndsUtcTicks = 0;
            for (int i = 0; i < PartCount; i++) state.invested[i] = Math.Max(0, Math.Min(Costs[i], state.invested[i]));
            if (state.level == MaxLevel)
                for (int i = 0; i < PartCount; i++) state.invested[i] = Costs[i];
        }

        public static long TotalCost
        {
            get { long sum = 0; foreach (long cost in Costs) sum += cost; return sum; }
        }

        public static long TotalInvested(BuildingRenovationSave state)
        {
            long sum = 0;
            for (int i = 0; i < PartCount; i++) sum += Math.Max(0, Math.Min(Costs[i], state.invested[i]));
            return sum;
        }

        public static float Progress(BuildingRenovationSave state, RenovationPart part)
        {
            int index = (int)part;
            return (float)Math.Max(0, Math.Min(Costs[index], state.invested[index])) / Costs[index];
        }

        public static int VisualStage(BuildingRenovationSave state, RenovationPart part)
        {
            return Math.Min(4, (int)(Progress(state, part) * 4f));
        }

        public static bool TryContribute(GameSave save, RenovationPart part, long requested, out long charged, out bool levelCompleted)
        {
            charged = 0;
            levelCompleted = false;
            BuildingRenovationSave state = save.applianceRenovation;
            if (state == null || state.level >= MaxLevel || save.coins <= 0 || requested <= 0) return false;
            int index = (int)part;
            if (index < 0 || index >= PartCount) return false;
            long remaining = Costs[index] - state.invested[index];
            if (remaining <= 0) return false;
            charged = Math.Min(Math.Min(requested, remaining), save.coins);
            if (charged <= 0) return false;
            save.coins -= charged;
            state.invested[index] += charged;
            if (TotalInvested(state) == TotalCost && state.constructionEndsUtcTicks == 0)
                StartConstruction(state, save.appliances.workers, DateTime.UtcNow);
            return true;
        }

        public static int ConstructionSeconds(int workers)
        {
            return (int)Math.Ceiling(BaseConstructionSeconds / (1d + 0.35d * (Math.Max(1, Math.Min(5, workers)) - 1)));
        }

        public static void StartConstruction(BuildingRenovationSave state, int workers, DateTime now)
        {
            if (state.level >= MaxLevel || TotalInvested(state) != TotalCost || state.constructionEndsUtcTicks > 0) return;
            state.constructionStartedUtcTicks = now.Ticks;
            state.constructionEndsUtcTicks = now.AddSeconds(ConstructionSeconds(workers)).Ticks;
        }

        public static bool IsBuilding(BuildingRenovationSave state)
        {
            return state.level < MaxLevel && state.constructionEndsUtcTicks > 0;
        }

        public static int RemainingSeconds(BuildingRenovationSave state, DateTime now)
        {
            if (!IsBuilding(state)) return 0;
            return Math.Max(0, (int)Math.Ceiling((state.constructionEndsUtcTicks - now.Ticks) / (double)TimeSpan.TicksPerSecond));
        }

        public static void AccelerateForHire(BuildingRenovationSave state, int oldWorkers, int newWorkers, DateTime now)
        {
            if (!IsBuilding(state) || newWorkers <= oldWorkers) return;
            double remaining = Math.Max(0d, (state.constructionEndsUtcTicks - now.Ticks) / (double)TimeSpan.TicksPerSecond);
            double oldRate = 1d + 0.35d * (Math.Max(1, oldWorkers) - 1);
            double newRate = 1d + 0.35d * (Math.Min(5, newWorkers) - 1);
            state.constructionEndsUtcTicks = now.AddSeconds(remaining * oldRate / newRate).Ticks;
        }

        public static bool TryFinish(GameSave save, DateTime now)
        {
            BuildingRenovationSave state = save.applianceRenovation;
            if (!IsBuilding(state) || now.Ticks < state.constructionEndsUtcTicks) return false;
            state.constructionEndsUtcTicks = 0;
            state.level = MaxLevel;
            if (state.rewardedLevel < state.level)
            {
                state.rewardedLevel = state.level;
                save.diamonds = Math.Min(1000000, save.diamonds + 2);
            }
            return true;
        }

        public static float ArrivalFactor(BuildingRenovationSave state)
        {
            return 1f + 0.02f * Progress(state, RenovationPart.Floor) + 0.10f * Progress(state, RenovationPart.Exterior);
        }

        public static float RepairFactor(BuildingRenovationSave state)
        {
            return 1f + 0.06f * Progress(state, RenovationPart.Lighting) + 0.10f * Progress(state, RenovationPart.Workbenches);
        }

        public static float RevenueFactor(BuildingRenovationSave state)
        {
            return 1f + 0.08f * Progress(state, RenovationPart.Shelves) + 0.12f * Progress(state, RenovationPart.Equipment);
        }
    }
}
