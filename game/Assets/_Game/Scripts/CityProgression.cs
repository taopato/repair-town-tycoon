using System;
using System.Collections.Generic;

namespace RepairTown
{
    [Serializable]
    public sealed class ResaleStoreSave
    {
        public bool unlocked;
        public int shelves;
        public int storage;
        public int sales;
    }

    [Serializable]
    public sealed class CitySave
    {
        public int requirementVersion = 2;
        public bool finalContractClaimed;
        public bool completionRewardClaimed;
        public bool modernCenterUnlocked;
        public ResaleStoreSave electronics = new ResaleStoreSave();
        public ResaleStoreSave furnishings = new ResaleStoreSave();
    }

    public enum CityRequirementKind
    {
        WorkshopOpen,
        WorkshopStations,
        WorkshopSpeed,
        WorkshopQueue,
        WorkshopWorkers,
        WorkshopRenovation,
        StoreOpen,
        StoreShelves,
        StoreStorage,
        StoreSales,
        MainMissions,
        CityDevelopment,
        FinalContract
    }

    public sealed class CityCompletionRequirement
    {
        public readonly CityRequirementKind kind;
        public readonly int index;
        public readonly int target;

        public CityCompletionRequirement(CityRequirementKind kind, int index, int target)
        {
            this.kind = kind;
            this.index = index;
            this.target = target;
        }
    }

    public sealed class CityDefinition
    {
        public readonly string id;
        public readonly int requirementVersion;
        public readonly CityCompletionRequirement[] requirements;

        public CityDefinition(string id, int requirementVersion, CityCompletionRequirement[] requirements)
        {
            this.id = id;
            this.requirementVersion = requirementVersion;
            this.requirements = requirements;
        }
    }

    public sealed class CityProgressTracker
    {
        public readonly int completed;
        public readonly int total;
        public int percent { get { return total == 0 ? 0 : completed * 100 / total; } }
        public bool complete { get { return total > 0 && completed == total; } }

        public CityProgressTracker(int completed, int total)
        {
            this.completed = completed;
            this.total = total;
        }
    }

    public static class CityCompletionService
    {
        // Fixed goals count equally. Repeatable mastery, daily rewards, ads and purchases are excluded.
        public static readonly CityDefinition OldQuarter = new CityDefinition("old-quarter", 2, BuildRequirements());

        private static CityCompletionRequirement[] BuildRequirements()
        {
            var goals = new List<CityCompletionRequirement>();
            for (int shop = 0; shop < 4; shop++)
            {
                goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopOpen, shop, 1));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopStations, shop, 3));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopSpeed, shop, 3));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopQueue, shop, 2));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopWorkers, shop, 3));
            }
            for (int store = 0; store < 2; store++)
            {
                goals.Add(new CityCompletionRequirement(CityRequirementKind.StoreOpen, store, 1));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.StoreShelves, store, 3));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.StoreStorage, store, 3));
                goals.Add(new CityCompletionRequirement(CityRequirementKind.StoreSales, store, 3));
            }
            goals.Add(new CityCompletionRequirement(CityRequirementKind.WorkshopRenovation, 0, BuildingInvestment.MaxLevel));
            goals.Add(new CityCompletionRequirement(CityRequirementKind.MainMissions, 0, 7));
            goals.Add(new CityCompletionRequirement(CityRequirementKind.CityDevelopment, 0, 10));
            goals.Add(new CityCompletionRequirement(CityRequirementKind.FinalContract, 0, 1));
            return goals.ToArray();
        }

        public static CityProgressTracker Evaluate(GameSave save)
        {
            if (save.city.completionRewardClaimed)
                return new CityProgressTracker(OldQuarter.requirements.Length, OldQuarter.requirements.Length);
            ShopSave[] shops = { save.appliances, save.phones, save.computers, save.bicycles };
            ResaleStoreSave[] stores = { save.city.electronics, save.city.furnishings };
            int completed = 0;
            foreach (CityCompletionRequirement goal in OldQuarter.requirements)
            {
                ShopSave shop = goal.index < shops.Length ? shops[goal.index] : null;
                ResaleStoreSave store = goal.index < stores.Length ? stores[goal.index] : null;
                bool met;
                switch (goal.kind)
                {
                    case CityRequirementKind.WorkshopOpen: met = shop.unlocked; break;
                    case CityRequirementKind.WorkshopStations: met = shop.unlocked && shop.stations >= goal.target; break;
                    case CityRequirementKind.WorkshopSpeed: met = shop.unlocked && shop.speedLevel >= goal.target; break;
                    case CityRequirementKind.WorkshopQueue: met = shop.unlocked && shop.queueLevel >= goal.target; break;
                    case CityRequirementKind.WorkshopWorkers: met = shop.unlocked && shop.stations >= 3 && AllWorkersTrained(shop); break;
                    case CityRequirementKind.WorkshopRenovation: met = save.applianceRenovation != null && save.applianceRenovation.level >= goal.target; break;
                    case CityRequirementKind.StoreOpen: met = store.unlocked; break;
                    case CityRequirementKind.StoreShelves: met = store.unlocked && store.shelves >= goal.target; break;
                    case CityRequirementKind.StoreStorage: met = store.unlocked && store.storage >= goal.target; break;
                    case CityRequirementKind.StoreSales: met = store.unlocked && store.sales >= goal.target; break;
                    case CityRequirementKind.MainMissions: met = save.mission >= goal.target; break;
                    case CityRequirementKind.CityDevelopment: met = DevelopmentLevel(save) >= goal.target; break;
                    default: met = save.city.finalContractClaimed; break;
                }
                if (met) completed++;
            }
            return new CityProgressTracker(completed, OldQuarter.requirements.Length);
        }

        public static int DevelopmentLevel(GameSave save)
        {
            ShopSave[] shops = { save.appliances, save.phones, save.computers, save.bicycles };
            int score = 0;
            foreach (ShopSave shop in shops)
                if (shop.unlocked) score += 1 + shop.stations - 1 + Math.Min(3, shop.speedLevel) + shop.queueLevel;
            ResaleStoreSave[] stores = { save.city.electronics, save.city.furnishings };
            foreach (ResaleStoreSave store in stores)
                if (store.unlocked) score += 1 + store.shelves + store.storage + store.sales;
            return Math.Min(10, score / 4);
        }

        private static bool AllWorkersTrained(ShopSave shop)
        {
            if (shop.workerSkills == null || shop.workerSkills.Length < 3) return false;
            for (int i = 0; i < 3; i++) if (shop.workerSkills[i] < 5) return false;
            return true;
        }

        // The finish bonus grows with the city, so it still matters in a bigger economy.
        public static long CompletionCoins(int cityIndex) { return CityRules.ScaleReward(2500, cityIndex); }

        public static bool TryClaimCompletion(GameSave save)
        {
            if (save.city.completionRewardClaimed || !Evaluate(save).complete) return false;
            save.city.completionRewardClaimed = true;
            save.city.modernCenterUnlocked = true;
            PlayerProfileStats.CreditCoins(save, CompletionCoins(save.cityIndex));
            save.diamonds += 20;
            return true;
        }
    }
}
