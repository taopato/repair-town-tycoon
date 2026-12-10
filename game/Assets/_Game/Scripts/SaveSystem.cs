using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RepairTown
{
    [Serializable]
    public sealed class ShopSave
    {
        public bool unlocked;
        public int stations = 1;
        public int workers = 1;
        public int speedLevel;
        public int queueLevel;
        public int masteryLevel;
        public int[] workerSkills = new int[3];
        public int decorLevel;
        public bool nightShift;
        public long[] padPaid = new long[3];
        public int rackLevel;
    }

    [Serializable]
    public sealed class GameSave
    {
        public int version = SaveSystem.CurrentVersion;
        public int featureSeen;
        public bool legacyFeatureAccess;
        public long coins = 80;
        public int diamonds = 5;
        public long totalEarned;
        public long playSeconds;
        public DailyMissionSave dailyMissions = new DailyMissionSave();
        public string cityName = "";
        public string nickname = "";
        public long lastDailyDiamondUtcTicks;
        public string language = "";
        public ShopSave appliances = new ShopSave { unlocked = true };
        public ShopSave phones = new ShopSave();
        public ShopSave computers = new ShopSave();
        public ShopSave bicycles = new ShopSave();
        public CitySave city = new CitySave();
        public BuildingRenovationSave applianceRenovation = new BuildingRenovationSave();
        public int mission;
        public int applianceJobs;
        public int phoneJobs;
        public int computerJobs;
        public int bicycleJobs;
        public int contractTier;
        public long contractStartJobs;
        public bool soundEnabled = true;
        public float musicVolume = 0.65f;
        public float effectsVolume = 1f;
        public long lastSavedUtcTicks;
        public bool removeAds;
        public bool starterPackClaimed;
        public long boostUntilUtcTicks;
        public long adDiamondDayUtcTicks;
        public int adDiamondsToday;
        public List<string> grantedOrders = new List<string>();
        public string companyName = "";
        public int logoColor;
        public int logoIcon;
        public int logoShape;
        public int logoAccent;
        public List<string> workerNames = new List<string>();
        public long miniGameDayUtcTicks;
        public int miniGameFreeUsed;
        public int miniGameAdUsed;
        public long conveyorPlayDay;
        public int conveyorFree;
        public int conveyorAds;
        public long conveyorScoreWeek;
        public int conveyorWeeklyBest;
        public int conveyorChestParts;
        public int cityIndex;
        public long[] campaignUntilUtcTicks = new long[CampaignRules.KindCount];
        public long lowGraphicsUntilUtcTicks;
        public bool hintManageShown;
        public bool guideDone;
        public int tutorialStep;
        public bool tutorialInitialized;
        public bool tutorialRewardClaimed;
        public int shiftNumber;
        public float shiftSeconds;
        public int shiftRepairs;
        public int shiftLosses;
        public int shiftVipRepairs;
        public int shiftResultStars;
        public long shiftResultGold;
        public long shiftReputation;
        public int shiftChoice;
        public bool shiftChoicePending;
        public long shiftLastMilestone;
        public bool reminderOptIn;
        public bool reminderAsked;
        public int firstOpenDay;
        public int returnDayMask;
        public int tutorialFurthestStep;
        public long firstBenchPlaySeconds = -1;
        public int shiftStarsEarned;
        public int rewardedAdOffers;
        public int rewardedAdCompletions;
        public bool shiftBenchEventStarted;
        public bool hapticsOff; // false = haptics on, also for saves written before this field
        // V42: separate switches; false = on, also for older saves.
        public bool musicOff;
        public bool effectsOff;
        public int dayCycleMode;
        // 0 not asked, 1 asked once (later), 2 rated, 3 never again.
        public int ratePrompt;
        public long ratePromptAfterUtcTicks;
        // Shop: next free chest, and daily ad counters (reset at 00:00 UTC).
        public long freeChestReadyUtcTicks;
        public long shopDayUtcTicks;
        public int freeChestAdsToday;
        public int skipAdsToday;
        public long sideGamesDayUtcTicks; public int luckyFreeUsed; public int luckyAdUsed; public int matchFreeUsed; public int matchAdUsed;
        public long speedBoostUntilUtcTicks; // chest "faster repairs", kept across restarts
        // Building time per workshop: when it ends (UTC ticks), what is built (BuildRules) and whether the ad half was used.
        public long[] buildUntilUtcTicks = new long[4];
        public int[] buildKind = new int[4];
        public int[] buildAdUsed = new int[4];
        // Kept so pre-v14 till balances can be credited on load.
        public long[] tills = new long[4];
        [NonSerialized] public long migratedTillCoins;
        public bool[] managers = new bool[4];
        public bool tillHintShown;
        public long pendingPackSeconds;
        public int pendingGoldChests;
        public int quickSkipAdsToday;
        // v21 arcade (Screw Rush, Wire Connect) daily plays, best scores and the 7-day login calendar.
        public long arcadeDayUtcTicks;
        public int[] arcadeFree = new int[2];
        public int[] arcadeAd = new int[2];
        public int bestScrew;
        public int bestWire;
        public long loginLastDayUtcTicks;
        public int loginStreak;
        // v22 chests waiting to be opened, by BoxRules kind.
        public int[] chests = new int[5];
        public string friendToken = "";
        public string friendCode = "";
        public string friendPlayerId = "";
        // v24: business -> plot in the bazaar (CustomizeRules), and each workshop's chosen look.
        public int[] plotOf = (int[])CustomizeRules.DefaultLayout.Clone();
        public ShopStyleSave[] shopStyles = new ShopStyleSave[0];
        public bool pendingLayoutNotice;
        // v26 Usta modu: spare parts on every bench (UstaRules.Slot), apprentices per workshop, first-run hint.
        public int[] benchParts = new int[0];
        public bool[] apprentices = new bool[0];
        public bool ustaHintShown;
        // v15 Açık Çarşı: food stall, tables, decor and paths on the park strip (BazaarRules).
        public BazaarSave bazaar = new BazaarSave();
    }

    public static class SaveSystem
    {
        public const int CurrentVersion = 15;
        // Set when both the save and its backup were unreadable: the broken files were kept under this name
        // (the next autosave would otherwise overwrite them) so support can still recover the progress.
        public static string LastQuarantinePath;

        public static GameSave Load(string path, int maxStations, int maxWorkers, int completedMissionCount)
        {
            LastQuarantinePath = null;
            GameSave loaded = ReadOne(path, maxStations, maxWorkers, completedMissionCount)
                ?? ReadOne(path + ".bak", maxStations, maxWorkers, completedMissionCount);
            if (loaded == null && (File.Exists(path) || File.Exists(path + ".bak"))) Quarantine(path);
            return loaded;
        }

        private static void Quarantine(string path)
        {
            try
            {
                string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                string target = path + ".corrupt-" + stamp;
                if (File.Exists(path)) File.Copy(path, target, true);
                if (File.Exists(path + ".bak")) File.Copy(path + ".bak", target + ".bak", true);
                LastQuarantinePath = target;
                Debug.LogWarning("Save and backup unreadable; kept a copy at " + target);
            }
            catch (Exception error) { Debug.LogWarning("Could not keep the unreadable save: " + error.Message); }
        }

        private static GameSave ReadOne(string path, int maxStations, int maxWorkers, int completedMissionCount)
        {
            if (!File.Exists(path)) return null;
            try
            {
                GameSave loaded = JsonUtility.FromJson<GameSave>(File.ReadAllText(path));
                if (loaded == null || loaded.version < 1 || loaded.version > CurrentVersion || loaded.appliances == null || loaded.phones == null || loaded.coins < 0) return null;
                if (loaded.computers == null) loaded.computers = new ShopSave();
                if (loaded.bicycles == null) loaded.bicycles = new ShopSave();
                if (loaded.city == null) loaded.city = new CitySave();
                if (!loaded.city.completionRewardClaimed) loaded.city.requirementVersion = CityCompletionService.OldQuarter.requirementVersion;
                if (loaded.applianceRenovation == null) loaded.applianceRenovation = new BuildingRenovationSave();
                BuildingInvestment.Normalize(loaded.applianceRenovation);
                if (loaded.city.electronics == null) loaded.city.electronics = new ResaleStoreSave();
                if (loaded.city.furnishings == null) loaded.city.furnishings = new ResaleStoreSave();
                ClampResaleStore(loaded.city.electronics);
                ClampResaleStore(loaded.city.furnishings);
                if (loaded.version < 4) loaded.soundEnabled = true;
                if (loaded.version < 6 && loaded.mission >= completedMissionCount)
                    loaded.contractStartJobs = (long)loaded.applianceJobs + loaded.phoneJobs + loaded.computerJobs;
                if (loaded.version < 7) loaded.diamonds = 5;
                loaded.diamonds = Mathf.Clamp(loaded.diamonds, 0, 1000000);
                EnsureWorkerSkills(loaded.appliances, maxStations);
                EnsureWorkerSkills(loaded.phones, maxStations);
                EnsureWorkerSkills(loaded.computers, maxStations);
                EnsureWorkerSkills(loaded.bicycles, maxStations);
                if (loaded.version < 13)
                    foreach (ShopSave state in new[] { loaded.appliances, loaded.phones, loaded.computers, loaded.bicycles })
                        state.workers = Mathf.Clamp(state.stations, 1, maxWorkers);
                foreach (ShopSave state in new[] { loaded.appliances, loaded.phones, loaded.computers, loaded.bicycles })
                    state.workers = Mathf.Clamp(state.workers, 1, maxWorkers);
                loaded.totalEarned = Math.Max(0, loaded.totalEarned);
                if (loaded.managers == null || loaded.managers.Length != 4) Array.Resize(ref loaded.managers, 4);
                if (loaded.version < 14 && loaded.tills != null)
                {
                    long before = loaded.coins;
                    foreach (long amount in loaded.tills) PlayerProfileStats.CreditCoins(loaded, amount);
                    loaded.migratedTillCoins = loaded.coins - before;
                    Array.Clear(loaded.tills, 0, loaded.tills.Length);
                }
                if (loaded.version < 14) loaded.legacyFeatureAccess = true;
                loaded.playSeconds = Math.Max(0, loaded.playSeconds);
                loaded.shiftSeconds = float.IsNaN(loaded.shiftSeconds) ? 0f : Mathf.Clamp(loaded.shiftSeconds, 0f, 225f);
                loaded.shiftResultStars = Mathf.Clamp(loaded.shiftResultStars, 0, 3);
                if (loaded.dailyMissions == null) loaded.dailyMissions = new DailyMissionSave();
                loaded.dailyMissions.claimedMask &= 7;
                if (loaded.grantedOrders == null) loaded.grantedOrders = new List<string>();
                if (loaded.workerNames == null) loaded.workerNames = new List<string>();
                if (loaded.companyName == null) loaded.companyName = "";
                loaded.cityIndex = Math.Max(0, loaded.cityIndex);
                CampaignRules.Normalize(loaded);
                CustomizeRules.Normalize(loaded);
                UstaRules.Normalize(loaded);
                if (loaded.bazaar == null) loaded.bazaar = new BazaarSave();
                BazaarRules.Normalize(loaded.bazaar);
                foreach (ShopSave state in new[] { loaded.appliances, loaded.phones, loaded.computers, loaded.bicycles })
                    PurchasePadRules.Normalize(state);
                loaded.adDiamondsToday = Mathf.Clamp(loaded.adDiamondsToday, 0, MonetizationRules.DiamondAdsPerDay);
                loaded.version = CurrentVersion;
                return loaded;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Invalid save at " + path + ": " + error.Message);
                return null;
            }
        }

        private static void EnsureWorkerSkills(ShopSave state, int maxStations)
        {
            if (state.workerSkills == null || state.workerSkills.Length != maxStations)
                state.workerSkills = new int[maxStations];
            for (int i = 0; i < state.workerSkills.Length; i++)
                state.workerSkills[i] = Mathf.Clamp(state.workerSkills[i], 0, 5);
        }

        public static void ClampResaleStore(ResaleStoreSave store)
        {
            store.shelves = Mathf.Clamp(store.shelves, 0, 3);
            store.storage = Mathf.Clamp(store.storage, 0, 3);
            store.sales = Mathf.Clamp(store.sales, 0, 3);
        }

        public static void Save(string path, GameSave data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (!File.Exists(path)) { File.Move(temporary, path); return; }
            try { File.Replace(temporary, path, path + ".bak"); }
            catch (Exception error) when (error is PlatformNotSupportedException || error is IOException)
            {
                File.Copy(path, path + ".bak", true);
                File.Copy(temporary, path, true);
                File.Delete(temporary);
            }
        }
    }
}
