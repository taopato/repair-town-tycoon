using System;

namespace RepairTown
{
    public enum StepKind { WaitRepairs, BuyStation, BuySpeed, BuyQueue, HireHelper, LevelUp, OpenShop, HireManager, OpenResale, MoveCity, BuildFoodStall, BuildFoodTable }

    public struct NextStep
    {
        public StepKind kind;
        public int shop;
        public long cost;
        public int target;
        public int progress;
        public string textKey;
    }

    // Ordered first-session milestones followed by the next eligible business or city.
    public static class NextStepRules
    {
        private static readonly (StepKind kind, int shop, int target)[] Opening =
        {
            (StepKind.WaitRepairs, 0, 3),
            (StepKind.BuyStation, 0, 2),
            (StepKind.BuySpeed, 0, 1),
            (StepKind.LevelUp, 0, 2),
            // Two cheap appliance upgrades keep the wait for the phone shop under 90 seconds (--ftue-test).
            (StepKind.BuyQueue, 0, 1),
            (StepKind.BuySpeed, 0, 2),
            (StepKind.OpenShop, 1, 1),
            (StepKind.BuyStation, 1, 2),
            (StepKind.LevelUp, 0, 3),
            (StepKind.OpenShop, 2, 1)
        };

        public static int Index(GameSave save)
        {
            for (int index = 0; index < Opening.Length; index++)
            {
                var step = Opening[index];
                if (Progress(save, step.kind, step.shop) < step.target) return index;
            }
            return Opening.Length;
        }

        public static NextStep Current(GameSave save, ShopTuning[] tuning = null)
        {
            int index = Index(save);
            if (index < Opening.Length)
            {
                var step = Opening[index];
                NextStep milestone = Describe(save, tuning, step.kind, step.shop, step.target);
                // While the gold for a new workshop builds up, offer a cheap upgrade instead of a disabled button.
                return step.kind == StepKind.OpenShop ? AffordableWorkshopImprovement(save, tuning, milestone) : milestone;
            }
            // V43-C: right after the opening, one tap sets up the tea stall and then its first table.
            if (save.bazaar != null)
            {
                if (BazaarRules.Count(save.bazaar, BazaarKind.TeaStall) == 0) return Describe(save, tuning, StepKind.BuildFoodStall, 0, 1);
                if (BazaarRules.Count(save.bazaar, BazaarKind.Table) == 0) return Describe(save, tuning, StepKind.BuildFoodTable, 0, 1);
            }
            if (CityRules.CanMove(save)) return Describe(save, tuning, StepKind.MoveCity, 0, 1);

            for (int shop = 1; shop < 4; shop++)
            {
                if (Workshop(save, shop).unlocked) continue;
                NextStep expansion = Workshop(save, shop - 1).stations < 2
                    ? Describe(save, tuning, StepKind.BuyStation, shop - 1, 2)
                    : Describe(save, tuning, StepKind.OpenShop, shop, 1);
                return AffordableWorkshopImprovement(save, tuning, expansion);
            }
            int nextStore = save.city.electronics.unlocked ? 1 : 0;
            return AffordableWorkshopImprovement(save, tuning, Describe(save, tuning, StepKind.OpenResale, nextStore, 1));
        }

        public static int ResaleOpeningCost(int store) => store == 0 ? 750 : 1400;

        public static bool Completed(GameSave save, NextStep step) => Progress(save, step.kind, step.shop) >= step.target;

        public static int WorkshopOpeningCost(int index, int scaledCost, long reputation)
        {
            return index == 1 && reputation >= 12 ? Math.Max(1, (int)(scaledCost * 0.8f)) : scaledCost;
        }

        private static NextStep AffordableWorkshopImprovement(GameSave save, ShopTuning[] tuning, NextStep expansion)
        {
            if (tuning == null || save.coins >= expansion.cost) return expansion;
            NextStep best = expansion;
            for (int index = 0; index < 4; index++)
            {
                ShopSave shop = Workshop(save, index);
                if (!shop.unlocked) continue;
                if (shop.speedLevel < 2) best = Cheaper(best, Describe(save, tuning, StepKind.BuySpeed, index, shop.speedLevel + 1), save.coins);
                if (shop.queueLevel < 1) best = Cheaper(best, Describe(save, tuning, StepKind.BuyQueue, index, 1), save.coins);
            }
            return best;
        }

        private static NextStep Cheaper(NextStep best, NextStep option, long coins) =>
            option.cost < best.cost && option.cost <= coins ? option : best;

        private static NextStep Describe(GameSave save, ShopTuning[] tuning, StepKind kind, int index, int target)
        {
            return new NextStep
            {
                kind = kind,
                shop = index,
                target = target,
                progress = Math.Min(target, Progress(save, kind, index)),
                cost = Cost(save, tuning, kind, index),
                textKey = kind.ToString()
            };
        }

        private static ShopSave Workshop(GameSave save, int index)
        {
            switch (index)
            {
                case 0: return save.appliances;
                case 1: return save.phones;
                case 2: return save.computers;
                default: return save.bicycles;
            }
        }

        private static int Progress(GameSave save, StepKind kind, int index)
        {
            ShopSave shop = Workshop(save, index);
            switch (kind)
            {
                case StepKind.WaitRepairs: return save.applianceJobs;
                case StepKind.BuyStation: return shop.stations;
                case StepKind.BuySpeed: return shop.speedLevel;
                case StepKind.BuyQueue: return shop.queueLevel;
                case StepKind.HireHelper: return shop.workers;
                case StepKind.LevelUp: return shop.masteryLevel + 1;
                case StepKind.OpenShop: return shop.unlocked ? 1 : 0;
                case StepKind.HireManager: return save.managers[index] ? 1 : 0;
                case StepKind.OpenResale: return (index == 0 ? save.city.electronics.unlocked : save.city.furnishings.unlocked) ? 1 : 0;
                case StepKind.BuildFoodStall: return save.bazaar != null && BazaarRules.Count(save.bazaar, BazaarKind.TeaStall) > 0 ? 1 : 0;
                case StepKind.BuildFoodTable: return save.bazaar != null && BazaarRules.Count(save.bazaar, BazaarKind.Table) > 0 ? 1 : 0;
                default: return 0;
            }
        }

        private static long Cost(GameSave save, ShopTuning[] tuning, StepKind kind, int index)
        {
            ShopSave shop = Workshop(save, index);
            if (kind == StepKind.LevelUp) return ShopController.MasteryCost(index, shop.masteryLevel);
            if (kind == StepKind.HireManager) return RegisterRules.ManagerPrice(index, save.cityIndex);
            if (kind == StepKind.OpenResale) return ResaleOpeningCost(index);
            if (kind == StepKind.BuildFoodStall) return BazaarRules.Price(BazaarKind.TeaStall, save.cityIndex);
            if (kind == StepKind.BuildFoodTable) return BazaarRules.Price(BazaarKind.Table, save.cityIndex);
            if (tuning == null) return 0;
            ShopTuning price = tuning[index];
            switch (kind)
            {
                case StepKind.BuyStation:
                    int pad = Math.Max(0, shop.stations - 1);
                    long paid = shop.padPaid != null && pad < shop.padPaid.Length ? shop.padPaid[pad] : 0;
                    return PurchasePadRules.Remaining(CityRules.ScaleCost(price.stationCosts[pad], save.cityIndex), paid);
                case StepKind.BuySpeed:
                    return EconomyRules.SpeedCost(CityRules.ScaleCosts(price.speedCosts, save.cityIndex), shop.speedLevel);
                case StepKind.BuyQueue:
                    return CityRules.ScaleCost(price.queueCosts[shop.queueLevel], save.cityIndex);
                case StepKind.HireHelper:
                    return ShopController.HireCoinCost(CityRules.ScaleCosts(price.stationCosts, save.cityIndex), shop.workers);
                case StepKind.OpenShop:
                    int unlockCost = (int)Math.Min(int.MaxValue, CityRules.ScaleCost(price.unlockCost, save.cityIndex));
                    return WorkshopOpeningCost(index, unlockCost, save.shiftReputation);
                default: return 0;
            }
        }
    }
}
