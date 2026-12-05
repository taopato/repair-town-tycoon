using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private sealed class UIManager
        {
            private readonly RepairTownGame game;
            public UIManager(RepairTownGame game) { this.game = game; }

            private Dictionary<string, Text> labels { get { return game.labels; } }
            private Dictionary<string, Button> buttons { get { return game.buttons; } }
            private GameSave save { get { return game.save; } }
            private ShopRuntime[] shops { get { return game.shops; } }
            private int selectedShop { get { return game.selectedShop; } }
            private int selectedResaleStore { get { return game.selectedResaleStore; } }
            private int selectedWorker { get { return game.selectedWorker; } }
            private RenovationPart selectedRenovationPart { get { return game.selectedRenovationPart; } }
            private bool UsePortraitLayout { get { return game.UsePortraitLayout; } }
            private TextMesh[] shopSigns { get { return game.shopSigns; } }
            private TextMesh[] resaleSigns { get { return game.resaleSigns; } }
            private Text coinText { get { return game.coinText; } }
            private Text diamondText { get { return game.diamondText; } }
            private Text workerCountText { get { return game.workerCountText; } }
            private Text playerText { get { return game.playerText; } }
            private Text objectiveText { get { return game.objectiveText; } }
            private RectTransform objectiveProgressFill { get { return game.objectiveProgressFill; } }
            private Image cityProgressImage { get { return game.cityProgressImage; } }
            private Image[] dailyGoalProgressImages { get { return game.dailyGoalProgressImages; } }
            private Image[] renovationProgressImages { get { return game.renovationProgressImages; } }
            private Image[] renovationBadgeImages { get { return game.renovationBadgeImages; } }
            private Font symbolFont { get { return game.symbolFont; } }
            private Font buttonFont { get { return game.buttonFont; } }
            private GameObject cityPanel { get { return game.cityPanel; } }
            private GameObject upgradesPanel { get { return game.upgradesPanel; } }
            private GameObject workerPanel { get { return game.workerPanel; } }
            private GameObject rewardsPanel { get { return game.rewardsPanel; } }
            private GameObject cityCelebrationPanel { get { return game.cityCelebrationPanel; } }
            private GameObject investmentPanel { get { return game.investmentPanel; } }
            private GameObject mobileStatusPill { get { return game.mobileStatusPill; } }
            private RectTransform cityCelebrationCard { get { return game.cityCelebrationCard; } }
            private AudioClip rewardSound { get { return game.rewardSound; } }
            private string T(string key) { return game.T(key); }
            private string ShopSignText(int index) { return game.ShopSignText(index); }
            private string ResaleUpgradeLabel(ResaleStoreSave store, int index) { return game.ResaleUpgradeLabel(store, index); }
            private long TotalSavedJobs() { return game.TotalSavedJobs(); }
            private string MissionText() { return game.MissionText(); }
            private void RefreshRenovationMarkers() { game.RefreshRenovationMarkers(); }
            private void Save() { game.Save(); }
            private void PlaySound(AudioClip clip) { game.PlaySound(clip); }
            private IEnumerator AnimateCityCelebration() { return game.AnimateCityCelebration(); }
            private Coroutine StartCoroutine(IEnumerator routine) { return game.StartCoroutine(routine); }
        public void RefreshAll()
        {
            if (labels.Count == 0) return;
            RefreshRenovationMarkers();
            if (CityCompletionService.TryClaimCompletion(save) && game.GrantTownChest())
            {
                Save();
                cityPanel.SetActive(false);
                upgradesPanel.SetActive(false);
                workerPanel.SetActive(false);
                rewardsPanel.SetActive(false);
                cityCelebrationPanel.SetActive(true);
                cityCelebrationCard.localScale = Vector3.one * 0.72f;
                StartCoroutine(AnimateCityCelebration());
                PlaySound(rewardSound);
            }
            for (int i = 0; i < shopSigns.Length; i++)
                if (shopSigns[i] != null) { shopSigns[i].text = ShopSignText(i); FitSign(shopSigns[i]); }
            for (int i = 0; i < resaleSigns.Length; i++)
            {
                if (resaleSigns[i] == null) continue;
                string sign = i == 0 ? (save.language == "tr" ? "ELEKTRONİK" : "ELECTRONICS") : (save.language == "tr" ? "EV EŞYASI" : "FURNISHINGS");
                if (resaleSigns[i].text == sign) continue;
                resaleSigns[i].text = sign;
                FitText(resaleSigns[i], 5.4f, 0.78f);
            }
            ShopRuntime shop = shops[selectedShop];
            coinText.text = UsePortraitLayout ? CityRules.Compact(save.coins) : save.coins + " " + T("coins");
            diamondText.text = UsePortraitLayout ? save.diamonds.ToString("N0") : save.diamonds + " " + T("diamonds");
            if (workerCountText != null) workerCountText.text = T("workersShort") + " " + shop.state.workers + "/" + MaxWorkers;
            labels["splashTitle"].text = T("title");
            labels["splashHint"].text = T("splashHint");
            labels["splashCredit"].text = save.language == "tr" ? "Takosware yapımı · Tarık Çetintürk" : "Made by Takosware · Tarık Çetintürk";
            labels["title"].text = string.IsNullOrEmpty(save.cityName) ? T("title") : save.cityName;
            playerText.text = string.IsNullOrEmpty(save.nickname) ? T("defaultPlayer") : save.nickname;
            labels["settings"].text = UsePortraitLayout ? "" : T("settingsShort");
            labels["settings"].font = buttonFont;
            if (game.menuIcon != null && game.menuIcon.activeSelf != UsePortraitLayout) game.menuIcon.SetActive(UsePortraitLayout);
            labels["language"].text = save.language == "tr" ? "TR / EN" : "EN / TR";
            labels["settingsTitle"].text = T("settingsTitle");
            labels["settingsHint"].text = T("settingsHint");
            labels["cityNameLabel"].text = T("cityNameLabel");
            labels["nicknameLabel"].text = T("nicknameLabel");
            labels["rewards"].text = T("rewards");
            CityProgressTracker cityProgress = CityCompletionService.Evaluate(save);
            labels["cityMap"].text = T("cityShort") + " " + cityProgress.percent + "%";
            string cityUpper = game.CityName(save.cityIndex).ToUpper(save.language == "tr" ? TrCulture : System.Globalization.CultureInfo.InvariantCulture);
            labels["cityTitle"].text = save.city.completionRewardClaimed ? cityUpper + (save.language == "tr" ? " · TAMAM" : " · DONE") : cityUpper;
            labels["cityProgress"].text = T("cityProgress") + ": " + cityProgress.percent + "%  (" + cityProgress.completed + "/" + cityProgress.total + ")";
            if (cityProgressImage != null) cityProgressImage.fillAmount = cityProgress.percent / 100f;
            int openWorkshops = (save.appliances.unlocked ? 1 : 0) + (save.phones.unlocked ? 1 : 0) + (save.computers.unlocked ? 1 : 0) + (save.bicycles.unlocked ? 1 : 0);
            int openResaleStores = (save.city.electronics.unlocked ? 1 : 0) + (save.city.furnishings.unlocked ? 1 : 0);
            labels["cityRequirements"].text = T("cityWorkshopCount") + " " + openWorkshops + "/4  •  " + T("cityStoreCount") + " " + openResaleStores + "/2\n" +
                T("cityMainGoals") + " " + Math.Min(save.mission, MissionRewards.Length) + "/7  •  " + T("cityDevelopment") + " " + CityCompletionService.DevelopmentLevel(save) + "/10\n" + game.ReputationCityText();
            labels["cityStoreOne"].text = T("electronicsStore") + "  +" + CityRules.Compact(game.ResaleIncomeScaled(0)) + "/20s";
            labels["cityStoreTwo"].text = T("furnishingsStore") + "  +" + CityRules.Compact(game.ResaleIncomeScaled(1)) + "/20s";
            // The rows only take you to the store; upgrading happens on the store's own card.
            labels["cityStoreOneUpgrade"].text = game.VT("goTo") + "  ›\n" + ResaleUpgradeLabel(save.city.electronics, 0);
            labels["cityStoreTwoUpgrade"].text = game.VT("goTo") + "  ›\n" + ResaleUpgradeLabel(save.city.furnishings, 1);
            buttons["cityStoreOneUpgrade"].interactable = save.computers.unlocked;
            buttons["cityStoreTwoUpgrade"].interactable = save.computers.unlocked;
            labels["cityFinalHint"].text = T("cityFinalHint") + " " + Math.Min(120, TotalSavedJobs()) + "/120";
            labels["cityFinal"].text = save.city.finalContractClaimed ? T("cityFinalDone") : T("cityFinalClaim");
            buttons["cityFinal"].interactable = !save.city.finalContractClaimed && save.mission >= MissionRewards.Length && TotalSavedJobs() >= 120 && save.city.electronics.unlocked && save.city.furnishings.unlocked;
            labels["nextCity"].text = CityRules.CanMove(save) ? T("moveHud") : T("modernCenterLocked");
            buttons["nextCity"].interactable = CityRules.CanMove(save);
            labels["cityClose"].text = T("continue");
            labels["celebrationStar"].text = ""; // drawn as an image (the fonts have no ★)
            bool trText = save.language == "tr";
            labels["celebrationTitle"].text = cityUpper + (trText ? " TAMAM!" : " DONE!");
            labels["celebrationReward"].text = "+" + CityCompletionService.CompletionCoins(save.cityIndex).ToString("N0") + (trText ? " altın  +20 elmas" : " coins  +20 diamonds");
            string nextCity = game.CityName(save.cityIndex + 1);
            labels["celebrationNext"].text = save.cityIndex + 1 < CityRules.TierCount
                ? (trText ? "Sırada " + nextCity + " · Şehir panelinden taşın" : "Next: " + nextCity + " · move from the City panel")
                : (trText ? "Sırada " + nextCity + " · daha büyük kazanç, aynı harita" : "Next: " + nextCity + " · bigger income, same map");
            labels["celebrationClose"].text = T("continue");
            labels["rewardsTitle"].text = T("rewardsTitle");
            labels["rewardsHint"].text = T("rewardsHint");
            labels["rewardsClose"].text = T("continue");
            labels["dailyDiamond"].text = save.applianceRenovation.level < BuildingInvestment.MaxLevel ? T("renovationRewardLink") : T("renovationRewardClaimed");
            buttons["dailyDiamond"].interactable = save.applianceRenovation.level < BuildingInvestment.MaxLevel;
            labels["dailyRewardsLink"].text = T("dailyRewardsLink");
            labels["cityRewardsLink"].text = T("cityRewardsLink");
            labels["settingsLanguageLabel"].text = T("languageSetting");
            buttons["settingsTurkish"].GetComponent<Image>().color = save.language == "tr" ? Teal : new Color(0.90f, 0.87f, 0.80f);
            buttons["settingsEnglish"].GetComponent<Image>().color = save.language == "en" ? Teal : new Color(0.90f, 0.87f, 0.80f);
            labels["settingsTurkish"].color = save.language == "tr" ? Color.white : Navy;
            labels["settingsEnglish"].color = save.language == "en" ? Color.white : Navy;
            labels["settingsSound"].text = T("soundSetting") + ": " + (save.soundEnabled ? T("on") : T("off"));
            labels["settingsHaptics"].text = T("hapticsSetting") + ": " + (!save.hapticsOff ? T("on") : T("off"));
            // Only iPhones have the Taptic Engine plugin; elsewhere the row would do nothing.
            bool hapticsShown = Haptics.Supported || Application.isEditor;
            if (buttons["settingsHaptics"].gameObject.activeSelf != hapticsShown) buttons["settingsHaptics"].gameObject.SetActive(hapticsShown);
            // Without the haptics row, privacy takes the whole width instead of leaving a gap on the left.
            if (!game.settingsRestyled)
            {
                RectTransform privacyRow = buttons["settingsPrivacy"].GetComponent<RectTransform>();
                privacyRow.anchoredPosition = new Vector2(hapticsShown ? 147f : 0f, -355f);
                privacyRow.sizeDelta = new Vector2(hapticsShown ? 280f : 580f, 66f);
            }
            labels["settingsProfile"].text = T("profileOpen");
            labels["settingsPhoto"].text = T("photoMode");
            labels["settingsClose"].text = T("continue");
            labels["musicVolume"].text = save.language == "tr" ? "Müzik" : "Music";
            labels["effectsVolume"].text = save.language == "tr" ? "Ses efektleri" : "Sound effects";
            labels["settingsTutorial"].text = save.language == "tr" ? "Öğreticiyi tekrar oyna" : "Replay tutorial";
            string profileName = string.IsNullOrEmpty(save.nickname) ? T("defaultPlayer") : save.nickname;
            labels["profileTitle"].text = T("profileTitle");
            labels["profileAvatar"].text = profileName.Substring(0, 1).ToUpperInvariant();
            labels["profileName"].text = profileName;
            labels["profileCity"].text = string.IsNullOrEmpty(save.cityName) ? T("title") : save.cityName;
            labels["profileLevel"].text = T("profileLevel") + "\n" + PlayerProfileStats.TownLevel(save);
            labels["profileRepairs"].text = T("profileRepairs") + "\n" + PlayerProfileStats.TotalRepairs(save).ToString("N0");
            labels["profileEarnings"].text = T("profileEarnings") + "\n" + save.totalEarned.ToString("N0");
            labels["profileTime"].text = T("profileTime") + "\n" + PlayerProfileStats.PlayTime(save.playSeconds, save.language == "tr");
            labels["profileFootnote"].text = T("profileFootnote");
            labels["profileClose"].text = T("continue");
            labels["goalsTitle"].text = T("goalsTitle");
            labels["goalsMain"].text = MissionText();
            labels["goalsCity"].text = T("cityProgress") + ": " + cityProgress.percent + "%";
            for (int i = 0; i < DailyMissions.Count; i++)
            {
                long progress = DailyMissions.Progress(save, i);
                bool claimed = DailyMissions.IsClaimed(save, i);
                labels["dailyGoal" + i].text = T("dailyGoal" + i) + "\n" + progress + "/" + DailyMissions.Goal(i) + "  ·  +" + DailyMissions.CoinRewards[i] + " " + T("coins");
                dailyGoalProgressImages[i].fillAmount = Mathf.Clamp01((float)progress / DailyMissions.Goal(i));
                labels["dailyClaim" + i].text = claimed ? T("dailyTaken") : progress >= DailyMissions.Goal(i) ? T("dailyClaim") : T("dailyWait");
                buttons["dailyClaim" + i].interactable = !claimed && progress >= DailyMissions.Goal(i);
            }
            labels["goalsReset"].text = T("goalsReset");
            labels["goalsClose"].text = T("continue");
            labels["upgrades"].text = T(selectedResaleStore >= 0 ? "storeManage" : "upgrades");
            labels["upgradesTitle"].text = T("upgradesTitle");
            labels["upgradeSummary"].text = T(shop.titleKey) + "  •  " + T("workersShort") + " " + shop.state.workers + "/5  •  " + shop.state.stations + "/3 " + T("stations");
            labels["upgradesClose"].text = "×";
            labels["upgradeHint"].text = T("upgradeHint");
            if (labels.TryGetValue("tapHint", out Text tapHint)) tapHint.text = T("tapHint");
            labels["workerTitle"].text = game.WorkerName(selectedShop, selectedWorker);
            int skillLevel = shop.state.workerSkills[selectedWorker];
            labels["workerHint"].text = T("workersShort") + " " + shop.state.workers + "/" + MaxWorkers + "  •  " + T("workerHint") + " " + skillLevel + "/5";
            labels["workerHire"].text = shop.state.workers >= MaxWorkers ? T("workerLimit") : T("hireWithDiamonds") + "  " + (shop.state.workers + 1) + " " + T("diamonds");
            buttons["workerHire"].interactable = shop.state.unlocked && shop.state.workers < MaxWorkers && save.diamonds >= shop.state.workers + 1;
            long hireCoins = ShopController.HireCoinCost(shop.stationCosts, shop.state.workers);
            labels["workerCoinHire"].text = shop.state.workers >= MaxWorkers ? T("workerLimit") : T("hireWorker") + "  " + hireCoins.ToString("N0") + " " + T("coins");
            buttons["workerCoinHire"].interactable = shop.state.unlocked && shop.state.workers < MaxWorkers && save.coins >= hireCoins;
            labels["workerHireHint"].text = T("workerHireHint");
            labels["workerSkill"].text = skillLevel >= 5 ? T("max") : T("workerUpgrade") + "  " + (skillLevel + 1) + " " + (save.language == "en" && skillLevel == 0 ? "diamond" : T("diamonds"));
            buttons["workerSkill"].interactable = shop.state.unlocked && selectedWorker < Mathf.Min(shop.state.stations, shop.state.workers) && skillLevel < 5 && save.diamonds >= skillLevel + 1;
            long coinTrainingCost = 150L * (skillLevel + 1) * (skillLevel + 1);
            labels["workerCoinSkill"].text = skillLevel >= 5 ? T("max") : T("workerCoinTraining") + "  " + coinTrainingCost + " " + T("coins");
            buttons["workerCoinSkill"].interactable = shop.state.unlocked && selectedWorker < Mathf.Min(shop.state.stations, shop.state.workers) && skillLevel < 5 && save.coins >= coinTrainingCost;
            labels["applianceTab"].text = T("appliances");
            labels["phoneTab"].text = save.phones.unlocked ? T("phones") : T("phonesLocked");
            labels["computerTab"].text = save.computers.unlocked ? T("computers") : T("computersLocked");
            labels["bicycleTab"].text = save.bicycles.unlocked ? T("bicycles") : T("bicyclesLocked");
            labels["selected"].text = selectedResaleStore >= 0 ? T(selectedResaleStore == 0 ? "electronicsStore" : "furnishingsStore") : T(shops[selectedShop].titleKey) + (UsePortraitLayout ? "  •  Lv " + (selectedShop == 0 ? save.applianceRenovation.level : shops[selectedShop].state.masteryLevel + 1) : "")
                + (CityRules.FeaturedShop(save.cityIndex) == selectedShop ? "  •  ×1,5" : "");
            if (selectedResaleStore >= 0)
            {
                ResaleStoreSave selectedStore = selectedResaleStore == 0 ? save.city.electronics : save.city.furnishings;
                // Say what the store is for and what it earns, not only its three upgrade levels.
                int storeLevel = selectedStore.shelves + selectedStore.storage + selectedStore.sales;
                string storeIncome = CityRules.Compact(game.ResaleIncomeScaled(selectedResaleStore));
                labels["stats"].text = !selectedStore.unlocked ? T("locked")
                    : save.language == "tr" ? "Tamir edilen eşyaları satar  •  +" + storeIncome + " / 20 sn  •  Sv " + storeLevel + "/9"
                    : "Sells repaired goods  •  +" + storeIncome + " / 20 s  •  Lv " + storeLevel + "/9";
            }
            else labels["stats"].text = shop.state.unlocked ? (UsePortraitLayout && selectedShop == 0 ? BuildingInvestment.IsBuilding(save.applianceRenovation) ? T("constructionInProgress") + "  " + TimeSpan.FromSeconds(BuildingInvestment.RemainingSeconds(save.applianceRenovation, DateTime.UtcNow)).ToString(@"mm\:ss") : T("renovationProgress") + " " + BuildingInvestment.TotalInvested(save.applianceRenovation) + "/" + BuildingInvestment.TotalCost : shop.state.stations + "/3 " + T("stations") + "  •  " + (shop.baseRepairSeconds / (1f + 0.2f * shop.state.speedLevel)).ToString("0.0") + "s " + T("repair") + "  •  " + T("queue") + " " + shop.queue.Count + "/" + shop.queueLimit + (shop.lostCustomers > 0 ? "  •  " + T("lost") + " " + shop.lostCustomers : "")) : T("locked");
            long stationCost = shop.state.stations >= MaxStations ? MasteryCost(shop) : shop.stationCosts[shop.state.stations - 1];
            long speedCost = shop.state.speedLevel >= EconomyRules.MaxSpeedLevel ? 0 : EconomyRules.SpeedCost(shop.speedCosts, shop.state.speedLevel);
            labels["station"].text = shop.state.stations >= MaxStations ? T("mastery") + " " + (shop.state.masteryLevel + 1) + "  " + stationCost + " " + T("coins") : T("addStation") + "  " + stationCost + " " + T("coins") + "\n" + T("stationBenefit");
            labels["speed"].text = shop.state.speedLevel >= EconomyRules.MaxSpeedLevel ? T("speed") + "  " + T("max") : T("speed") + " " + (shop.state.speedLevel + 1) + "/" + EconomyRules.MaxSpeedLevel + "  " + speedCost + " " + T("coins") + "\n" + T("speedBenefit");
            int queueCost = shop.state.queueLevel >= MaxQueueLevel ? 0 : shop.queueCosts[shop.state.queueLevel];
            labels["queue"].text = shop.state.queueLevel >= MaxQueueLevel ? T("queueUpgrade") + "  " + T("max") : T("queueUpgrade") + "  " + queueCost + " " + T("coins") + "\n" + T("queueBenefit");
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : 3;
            bool previousShopReady = shops[next - 1].state.stations >= 2;
            string unlockNote = previousShopReady ? T("newShopBenefit")
                : (save.language == "tr" ? "Önce " : "First unlock 2 stations in ")
                  + T(shops[next - 1].titleKey)
                  + (save.language == "tr" ? " bölümünde 2 tezgâh aç" : "");
            labels["phone"].text = save.bicycles.unlocked ? T("allShopsOpen") : (next == 1 ? T("unlockPhone") : next == 2 ? T("unlockComputer") : T("unlockBike")) + "  " + game.ShopUnlockPrice(shops[next]) + " " + T("coins") + "\n" + unlockNote;
            buttons["station"].interactable = shop.state.unlocked && shop.state.masteryLevel < 1000000 && save.coins >= stationCost;
            buttons["speed"].interactable = shop.state.unlocked && shop.state.speedLevel < EconomyRules.MaxSpeedLevel && save.coins >= speedCost;
            buttons["queue"].interactable = shop.state.unlocked && shop.state.queueLevel < MaxQueueLevel && save.coins >= queueCost;
            buttons["phone"].interactable = !save.bicycles.unlocked && shops[next - 1].state.stations >= 2 && save.coins >= game.ShopUnlockPrice(shops[next]);
            bool showObjective = game.ShiftRunning && !game.ShiftReportOpen;
            game.objectiveCard.SetActive(showObjective);
            objectiveText.gameObject.SetActive(showObjective);
            if (showObjective) objectiveText.text = game.ShiftHudText();
            game.RefreshShiftGoal();
            game.RefreshReputationHud();
            if (objectiveProgressFill != null) objectiveProgressFill.sizeDelta = new Vector2(471f * game.ShiftRepairProgress, 4f);
            labels["investmentTitle"].text = T("renovationTitle") + "  " + save.applianceRenovation.level + "/" + BuildingInvestment.MaxLevel;
            labels["constructionStatus"].text = BuildingInvestment.IsBuilding(save.applianceRenovation)
                ? T("constructionInProgress") + "  " + TimeSpan.FromSeconds(BuildingInvestment.RemainingSeconds(save.applianceRenovation, DateTime.UtcNow)).ToString(@"mm\:ss") + "  •  " + save.appliances.workers + " " + T("workersShort")
                : save.applianceRenovation.level >= BuildingInvestment.MaxLevel ? T("renovationComplete") : T("constructionPrepare");
            string[] partKeys = { "renovationFloor", "renovationLighting", "renovationShelves", "renovationWorkbenches", "renovationEquipment", "renovationExterior" };
            for (int i = 0; i < BuildingInvestment.PartCount; i++)
            {
                labels["renovationPart" + i].text = T(partKeys[i]) + "  " + save.applianceRenovation.invested[i] + "/" + BuildingInvestment.Costs[i];
                bool selected = i == (int)selectedRenovationPart;
                buttons["renovationPart" + i].GetComponent<Image>().color = selected ? new Color(1f, 0.90f, 0.79f) : new Color(1f, 0.995f, 0.97f);
                renovationBadgeImages[i].color = selected ? Coral : Teal;
                renovationProgressImages[i].fillAmount = BuildingInvestment.Progress(save.applianceRenovation, (RenovationPart)i);
            }
            int selectedPartIndex = (int)selectedRenovationPart;
            labels["investmentProgress"].text = T(partKeys[selectedPartIndex]) + "  " + save.applianceRenovation.invested[selectedPartIndex] + "/" + BuildingInvestment.Costs[selectedPartIndex] + "  (" + (int)(BuildingInvestment.Progress(save.applianceRenovation, selectedRenovationPart) * 100f) + "%)";
            labels["investmentBenefit"].text = T("renovationBenefit" + selectedPartIndex);
            labels["investSmall"].text = "+50";
            labels["investLarge"].text = "+500";
            labels["investMax"].text = "MAX";
            bool canInvest = save.applianceRenovation.level < BuildingInvestment.MaxLevel && save.applianceRenovation.invested[selectedPartIndex] < BuildingInvestment.Costs[selectedPartIndex] && save.coins > 0;
            buttons["investSmall"].interactable = buttons["investLarge"].interactable = buttons["investMax"].interactable = canInvest;
            if (UsePortraitLayout)
            {
                labels["mobileMap"].text = T("mobileMap");
                labels["mobileGoals"].text = T("mobileGoals");
                labels["mobileWorkers"].text = T("mobileWorkers");
                labels["mobileRewards"].text = T("mobileRewards");
                labels["mobileInvest"].text = T("mobileInvest");
                labels["mobileManage"].text = T("mobileManage");
                SetMobileChromeVisible(!investmentPanel.activeSelf);
            }
        }

        private void SetMobileChromeVisible(bool visible)
        {
            if (mobileStatusPill != null) mobileStatusPill.SetActive(visible);
            labels["selected"].gameObject.SetActive(visible);
            labels["stats"].gameObject.SetActive(visible);
            foreach (string key in new[] { "mobileMap", "mobileGoals", "mobileShop", "mobileRewards", "mobileManage" }) buttons[key].gameObject.SetActive(visible);
            buttons["mobileInvest"].gameObject.SetActive(visible && selectedShop == 0 && selectedResaleStore < 0 && save.appliances.unlocked);
        }

        }
    }
}
