using System;
using System.Collections.Generic;

namespace RepairTown
{
    public sealed class SessionReport
    {
        public readonly List<string> purchases = new List<string>();
        public readonly int[] unlockSecond = { 0, -1, -1, -1 };
        public readonly int[] speedMaxedSecond = { -1, -1, -1, -1 };
        public long coinsPerMinuteAtEnd;
        public int purchasesMade;
    }

    // Plays a first session with a player who always saves for the purchase that pays back fastest.
    // It ignores walking and queue animation, so real play is a little slower than this estimate.
    public static class SessionSimulator
    {
        private const float WalkSecondsPerJob = 1.5f;
        private enum Kind { Station, Speed, Unlock, Mastery, Train }

        private struct Option
        {
            public int shop;
            public Kind kind;
            public int worker;
            public long cost;
        }

        public static SessionReport Run(ShopTuning[] tuning, int seconds)
        {
            SessionReport report = new SessionReport();
            ShopSave[] shops = new ShopSave[tuning.Length];
            for (int i = 0; i < shops.Length; i++) shops[i] = new ShopSave { unlocked = i == 0 };
            double coins = 80d;
            double[] jobs = new double[shops.Length];
            int mission = 0;
            int contractTier = 0;
            double contractStart = 0d;
            Option? target = null;
            for (int second = 1; second <= seconds; second++)
            {
                for (int i = 0; i < shops.Length; i++)
                {
                    double done = JobsPerSecond(shops[i], tuning[i]);
                    jobs[i] += done;
                    coins += done * JobValue(tuning[i], i, shops[i]);
                }
                while (mission < EconomyRules.MissionRewards.Length && MissionComplete(mission, shops, jobs))
                    coins += EconomyRules.MissionRewards[mission++];
                if (mission >= EconomyRules.MissionRewards.Length)
                {
                    if (contractStart <= 0d) contractStart = Total(jobs);
                    if (Total(jobs) - contractStart >= EconomyRules.ContractGoal(contractTier))
                    {
                        contractStart += EconomyRules.ContractGoal(contractTier);
                        coins += EconomyRules.ContractReward(contractTier++);
                    }
                }
                if (target == null) target = BestOption(shops, tuning);
                while (target != null && coins >= target.Value.cost)
                {
                    Option bought = target.Value;
                    coins -= bought.cost;
                    Apply(shops, bought);
                    report.purchasesMade++;
                    report.purchases.Add(Clock(second) + "  " + bought.kind + " #" + (bought.shop + 1) + "  " + bought.cost);
                    if (bought.kind == Kind.Unlock) report.unlockSecond[bought.shop] = second;
                    if (bought.kind == Kind.Speed && shops[bought.shop].speedLevel >= EconomyRules.MaxSpeedLevel) report.speedMaxedSecond[bought.shop] = second;
                    target = BestOption(shops, tuning);
                }
            }
            double perSecond = 0d;
            for (int i = 0; i < shops.Length; i++) perSecond += JobsPerSecond(shops[i], tuning[i]) * JobValue(tuning[i], i, shops[i]);
            report.coinsPerMinuteAtEnd = (long)(perSecond * 60d);
            return report;
        }

        private static double JobsPerSecond(ShopSave shop, ShopTuning tuning)
        {
            float repair = tuning.repairSeconds * (1f + tuning.averageItemBonus / 25f) + WalkSecondsPerJob;
            return EconomyRules.JobsPerSecond(shop, tuning.arrivalSeconds, repair);
        }

        private static double JobValue(ShopTuning tuning, int index, ShopSave shop)
        {
            return tuning.reward + tuning.averageItemBonus + EconomyRules.MasteryRewardBonus(index, shop.masteryLevel);
        }

        private static double Income(ShopSave[] shops, ShopTuning[] tuning)
        {
            double sum = 0d;
            for (int i = 0; i < shops.Length; i++) sum += JobsPerSecond(shops[i], tuning[i]) * JobValue(tuning[i], i, shops[i]);
            return sum;
        }

        private static Option? BestOption(ShopSave[] shops, ShopTuning[] tuning)
        {
            double baseIncome = Income(shops, tuning);
            Option? best = null;
            double bestPayback = double.MaxValue;
            Option? cheapest = null;
            foreach (Option option in Options(shops, tuning))
            {
                ShopSave[] trial = Clone(shops);
                Apply(trial, option);
                double gain = Income(trial, tuning) - baseIncome;
                if (cheapest == null || option.cost < cheapest.Value.cost) cheapest = option;
                if (gain <= 1e-9) continue;
                double payback = option.cost / gain;
                if (payback < bestPayback) { bestPayback = payback; best = option; }
            }
            return best ?? cheapest;
        }

        private static IEnumerable<Option> Options(ShopSave[] shops, ShopTuning[] tuning)
        {
            for (int i = 0; i < shops.Length; i++)
            {
                ShopSave shop = shops[i];
                if (!shop.unlocked)
                {
                    if (i > 0 && shops[i - 1].unlocked && shops[i - 1].stations >= 2)
                        yield return new Option { shop = i, kind = Kind.Unlock, cost = tuning[i].unlockCost };
                    continue;
                }
                if (shop.stations < 3) yield return new Option { shop = i, kind = Kind.Station, cost = tuning[i].stationCosts[shop.stations - 1] };
                else yield return new Option { shop = i, kind = Kind.Mastery, cost = ShopController.MasteryCost(i, shop.masteryLevel) };
                if (shop.speedLevel < EconomyRules.MaxSpeedLevel)
                    yield return new Option { shop = i, kind = Kind.Speed, cost = EconomyRules.SpeedCost(tuning[i].speedCosts, shop.speedLevel) };
                for (int worker = 0; worker < Math.Min(shop.stations, shop.workers); worker++)
                    if (shop.workerSkills[worker] < 5)
                        yield return new Option { shop = i, kind = Kind.Train, worker = worker, cost = 150L * (shop.workerSkills[worker] + 1) * (shop.workerSkills[worker] + 1) };
            }
        }

        private static void Apply(ShopSave[] shops, Option option)
        {
            ShopSave shop = shops[option.shop];
            switch (option.kind)
            {
                case Kind.Unlock: shop.unlocked = true; break;
                case Kind.Station: shop.stations++; shop.workers = Math.Max(shop.workers, shop.stations); break;
                case Kind.Speed: shop.speedLevel++; break;
                case Kind.Mastery: shop.masteryLevel++; break;
                case Kind.Train: shop.workerSkills[option.worker]++; break;
            }
        }

        private static ShopSave[] Clone(ShopSave[] shops)
        {
            ShopSave[] copy = new ShopSave[shops.Length];
            for (int i = 0; i < shops.Length; i++)
            {
                ShopSave s = shops[i];
                copy[i] = new ShopSave { unlocked = s.unlocked, stations = s.stations, workers = s.workers, speedLevel = s.speedLevel, queueLevel = s.queueLevel, masteryLevel = s.masteryLevel, workerSkills = (int[])s.workerSkills.Clone() };
            }
            return copy;
        }

        private static bool MissionComplete(int mission, ShopSave[] shops, double[] jobs)
        {
            switch (mission)
            {
                case 0: return jobs[0] >= 3;
                case 1: return shops[0].stations >= 2;
                case 2: return shops[1].unlocked;
                case 3: return jobs[1] >= 5;
                case 4: return shops[1].stations >= 2;
                case 5: return shops[2].unlocked;
                case 6: return jobs[2] >= 5;
                default: return false;
            }
        }

        private static double Total(double[] values)
        {
            double sum = 0d;
            foreach (double value in values) sum += value;
            return sum;
        }

        private static string Clock(int second) { return (second / 60).ToString("00") + ":" + (second % 60).ToString("00"); }
    }
}
