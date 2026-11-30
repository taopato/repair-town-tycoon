using System;

namespace RepairTown
{
    // Shop transactions change save data only. The scene and UI react after a successful result.
    public static class ShopController
    {
        public enum Result { Success, Locked, LimitReached, NotEnoughCoins, NotEnoughDiamonds, NeedsPreviousStation }

        public static Result AddStation(GameSave save, ShopSave shop, int[] costs, int maxStations)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.stations >= maxStations) return Result.LimitReached;
            PurchasePadRules.Normalize(shop);
            int padIndex = shop.stations - 1;
            Result payment = SpendCoins(save, PurchasePadRules.Remaining(costs[padIndex], shop.padPaid[padIndex]));
            if (payment != Result.Success) return payment;
            shop.padPaid[padIndex] = 0;
            shop.stations++;
            // Each bench comes with its technician; diamonds only buy optional helpers.
            shop.workers = Math.Max(shop.workers, shop.stations);
            return Result.Success;
        }

        public static Result HireWorker(GameSave save, ShopSave shop, int shopIndex, int maxWorkers, DateTime now)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.workers >= maxWorkers) return Result.LimitReached;
            int cost = shop.workers + 1;
            if (save.diamonds < cost) return Result.NotEnoughDiamonds;
            int previous = shop.workers;
            save.diamonds -= cost;
            shop.workers++;
            if (shopIndex == 0) BuildingInvestment.AccelerateForHire(save.applianceRenovation, previous, shop.workers, now);
            return Result.Success;
        }

        // Helpers can also be hired with gold: four times the dearest bench, more for each extra worker.
        public static long HireCoinCost(int[] stationCosts, int workers)
        {
            return stationCosts[stationCosts.Length - 1] * 4L * Math.Max(1, workers);
        }

        public static Result HireWorkerWithCoins(GameSave save, ShopSave shop, int[] stationCosts, int shopIndex, int maxWorkers, DateTime now)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.workers >= maxWorkers) return Result.LimitReached;
            Result payment = SpendCoins(save, HireCoinCost(stationCosts, shop.workers));
            if (payment != Result.Success) return payment;
            int previous = shop.workers;
            shop.workers++;
            if (shopIndex == 0) BuildingInvestment.AccelerateForHire(save.applianceRenovation, previous, shop.workers, now);
            return Result.Success;
        }

        public static long MasteryCost(int shopIndex, int level)
        {
            return 180L + shopIndex * 120L + level * 120L + 30L * level * level;
        }

        public static Result UpgradeMastery(GameSave save, ShopSave shop, int shopIndex)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.masteryLevel >= 1000000) return Result.LimitReached;
            Result payment = SpendCoins(save, MasteryCost(shopIndex, shop.masteryLevel));
            if (payment != Result.Success) return payment;
            shop.masteryLevel++;
            return Result.Success;
        }

        public static Result UpgradeSpeed(GameSave save, ShopSave shop, int[] costs)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.speedLevel >= EconomyRules.MaxSpeedLevel) return Result.LimitReached;
            Result payment = SpendCoins(save, EconomyRules.SpeedCost(costs, shop.speedLevel));
            if (payment != Result.Success) return payment;
            shop.speedLevel++;
            return Result.Success;
        }

        public static Result UpgradeQueue(GameSave save, ShopSave shop, int[] costs, int maxQueueLevel)
        {
            if (!shop.unlocked) return Result.Locked;
            if (shop.queueLevel >= maxQueueLevel) return Result.LimitReached;
            Result payment = SpendCoins(save, costs[shop.queueLevel]);
            if (payment != Result.Success) return payment;
            shop.queueLevel++;
            return Result.Success;
        }

        public static Result TrainWorker(GameSave save, ShopSave shop, int workerIndex, int maxStations, bool useDiamonds)
        {
            if (!shop.unlocked) return Result.Locked;
            if (workerIndex < 0 || workerIndex >= Math.Min(shop.stations, shop.workers) || workerIndex >= maxStations)
                return Result.LimitReached;
            int level = shop.workerSkills[workerIndex];
            if (level >= 5) return Result.LimitReached;
            if (useDiamonds)
            {
                int cost = level + 1;
                if (save.diamonds < cost) return Result.NotEnoughDiamonds;
                save.diamonds -= cost;
            }
            else
            {
                Result payment = SpendCoins(save, 150L * (level + 1) * (level + 1));
                if (payment != Result.Success) return payment;
            }
            shop.workerSkills[workerIndex]++;
            return Result.Success;
        }

        public static Result Unlock(GameSave save, ShopSave previous, ShopSave next, int unlockCost)
        {
            if (next.unlocked) return Result.LimitReached;
            if (previous.stations < 2) return Result.NeedsPreviousStation;
            Result payment = SpendCoins(save, unlockCost);
            if (payment != Result.Success) return payment;
            next.unlocked = true;
            return Result.Success;
        }

        private static Result SpendCoins(GameSave save, long amount)
        {
            if (save.coins < amount) return Result.NotEnoughCoins;
            save.coins -= amount;
            return Result.Success;
        }
    }
}
