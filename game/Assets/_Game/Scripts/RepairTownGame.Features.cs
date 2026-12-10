using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private static readonly Feature[] FeatureAnnouncements =
        {
            Feature.Goals, Feature.Rewards, Feature.Campaigns, Feature.Company, Feature.TimeSkip,
            Feature.Shifts, Feature.Arcade, Feature.Friends
        };
        private bool featureFixtureAccess, featureGateTestMode, loginOffered, companyOffered;
        private float nextFeatureRefresh, nextFeatureAnnouncement;
        private RectTransform stepFeatureBadge, goalsFeatureBadge;

        private bool FeatureEnabled(Feature feature) => featureFixtureAccess || FeatureGate.Unlocked(feature, save);

        private void ConfigureFeatureFixture()
        {
            string panel = ArgAfter("--open");
            featureFixtureAccess = !featureGateTestMode && (smokeMode
                || renderMode && (panel != null && panel != "featuresFresh" && panel != "featuresStore"
                    || renderGoalsMode || shiftTestMode || eventTestMode || visitorTimelineTestMode
                    || wheelTestMode || conveyorTestMode || menuTestMode || storeShowcaseMode));
        }

        private void TickFeatureGates()
        {
            if (Time.unscaledTime < nextFeatureRefresh) return;
            nextFeatureRefresh = Time.unscaledTime + 0.25f;
            RefreshFeatureButtons();
            if (renderMode || smokeMode || featureGateTestMode
                || TutorialActive || AnyPanelOpen() || Time.unscaledTime < nextFeatureAnnouncement) return;

            if (!save.legacyFeatureAccess)
            {
                foreach (Feature feature in FeatureAnnouncements)
                {
                    if (!FeatureGate.MarkSeen(feature, save)) continue;
                    Notice(FeatureAnnouncement(feature));
                    nextFeatureAnnouncement = Time.unscaledTime + 4f;
                    MarkSaveDirty();
                    return;
                }
            }
            if (!companyOffered && FeatureEnabled(Feature.Company) && string.IsNullOrEmpty(save.companyName))
            {
                companyOffered = true;
                OpenCompanyPanel();
            }
            else if (!loginOffered && FeatureEnabled(Feature.Rewards) && loginPanel != null)
            {
                loginOffered = true;
                StartCoroutine(ShowLoginWhenFree());
            }
        }

        private void RefreshFeatureButtons()
        {
            bool goals = FeatureEnabled(Feature.Goals), rewards = FeatureEnabled(Feature.Rewards);
            bool mobile = UsePortraitLayout && !investmentPanel.activeSelf && !photoMode;
            SetFeatureButton("mobileGoals", mobile && goals);
            SetFeatureButton("mobileRewards", mobile && rewards);
            SetFeatureButton("rewards", !UsePortraitLayout && !photoMode && rewards);
            SetFeatureButton("friendsLink", FeatureEnabled(Feature.Friends));
            SetFeatureButton("miniGameLink", FeatureEnabled(Feature.Arcade));
            SetFeatureButton("shiftGoals", FeatureEnabled(Feature.Shifts));
            if (reputationHud != null) SetVisible(reputationHud.gameObject, !photoMode && FeatureEnabled(Feature.Shifts));
            UpdateFeatureBadges(goals, rewards);
            RefreshHub();
            RefreshBazaarButton();
        }

        private void SetFeatureButton(string key, bool enabled)
        {
            if (buttons.TryGetValue(key, out Button button)) SetVisible(button.gameObject, enabled);
        }

        private static void SetVisible(GameObject item, bool visible)
        {
            if (item.activeSelf != visible) item.SetActive(visible);
        }

        private RectTransform FeatureBadge(Transform parent, Vector2 position)
        {
            RectTransform badge = UiPart("Activity badge", parent, position, new Vector2(24f, 24f), DiscSprite(), Coral);
            UiText("Badge mark", badge, Vector2.zero, new Vector2(20f, 23f), 18, Color.white).verticalOverflow = VerticalWrapMode.Overflow;
            badge.GetComponentInChildren<Text>().text = "!";
            return badge;
        }

        private void UpdateFeatureBadges(bool goals, bool rewards)
        {
            if (nextStepAction != null && stepFeatureBadge == null)
                stepFeatureBadge = FeatureBadge(nextStepAction.transform, new Vector2(66f, 26f));
            if (goalsFeatureBadge == null && buttons.TryGetValue("mobileGoals", out Button goalsButton))
                goalsFeatureBadge = FeatureBadge(goalsButton.transform, new Vector2(27f, 38f));
            bool step = nextStepAction != null && nextStepAction.gameObject.activeInHierarchy
                && nextStepAction.interactable && displayedStep.kind != StepKind.WaitRepairs;
            if (stepFeatureBadge != null) SetVisible(stepFeatureBadge.gameObject, step);
            int waiting = shopTabBadge != null && rewards ? ChestsWaiting() : 0;
            bool chest = !photoMode && !step && waiting > 0;
            if (shopTabBadge != null)
            {
                SetVisible(shopTabBadge, chest);
                shopTabBadgeText.text = waiting > 9 ? "9+" : waiting.ToString();
            }
            if (goalsFeatureBadge == null) return;
            bool claim = false;
            for (int i = 0; i < DailyMissions.Count && !claim; i++)
                claim = !DailyMissions.IsClaimed(save, i) && DailyMissions.Progress(save, i) >= DailyMissions.Goal(i);
            SetVisible(goalsFeatureBadge.gameObject, UsePortraitLayout && goals && !step && !chest && claim);
        }

        private string FeatureAnnouncement(Feature feature)
        {
            bool tr = save.language == "tr";
            switch (feature)
            {
                case Feature.Goals: return tr ? "Yeni! Günlük hedeflerden ödül kazan." : "New! Earn rewards from daily goals.";
                case Feature.Rewards: return tr ? "Yeni! Sandıklarını açıp ödüllerini al." : "New! Open your chests to claim rewards.";
                case Feature.Campaigns: return tr ? "Yeni! Tanıtımla daha çok müşteri çek." : "New! Promote your shops to bring in customers.";
                case Feature.Company: return tr ? "Yeni! Şirketine ad ve logo ver." : "New! Give your company a name and logo.";
                case Feature.TimeSkip: return tr ? "Yeni! Kum saati sana birikmiş gelir verir." : "New! Use the hourglass to collect earnings early.";
                case Feature.Shifts: return tr ? "Yeni! Vardiyalardan itibar kazan." : "New! Earn reputation by completing shifts.";
                case Feature.Arcade: return tr ? "Yeni! Atölye Köşesinde iki mini oyun açıldı." : "New! Two minigames are open in Workshop Corner.";
                default: return tr ? "Yeni! Arkadaş ekle ve hediye gönder." : "New! Add friends and send gifts.";
            }
        }

        private System.Collections.IEnumerator RunFeatureGatesTest()
        {
            yield return null;
            RefreshFeatureButtons();
            TickHourglass();
            TickArcadeCorner();
            bool fresh = !buttons["mobileGoals"].gameObject.activeSelf && !buttons["mobileRewards"].gameObject.activeSelf
                && buttons["mobileShop"].gameObject.activeSelf && !hourglass.gameObject.activeSelf && !arcadeCornerModel.activeSelf;
            OpenShopPanel();
            bool purchases = buttons["shopGems50"].gameObject.activeInHierarchy && buttons["shopRestore"].gameObject.activeInHierarchy
                && !buttons["shopFree"].gameObject.activeSelf && !buttons["shopSkip"].gameObject.activeSelf
                && !buttons["shopFriends"].gameObject.activeSelf;
            CloseShopPanel();

            save.applianceJobs = 3;
            save.appliances.stations = 2;
            save.appliances.speedLevel = 1;
            save.appliances.masteryLevel = 1;
            RefreshFeatureButtons();
            bool goals = buttons["mobileGoals"].gameObject.activeSelf && !buttons["mobileRewards"].gameObject.activeSelf;
            save.phones.unlocked = true;
            save.buildKind[1] = BuildRules.Opening;
            bool campaignNeedsOpenShop = !FeatureEnabled(Feature.Campaigns);
            save.buildKind[1] = BuildRules.None;
            save.appliances.queueLevel = 1;
            save.appliances.speedLevel = 2;
            save.phones.stations = 2;
            RefreshFeatureButtons();
            TickHourglass();
            bool middle = buttons["mobileRewards"].gameObject.activeSelf && FeatureEnabled(Feature.Campaigns)
                && hourglass.gameObject.activeSelf && !FeatureEnabled(Feature.Friends);

            save.appliances.masteryLevel = 2;
            save.computers.unlocked = true;
            save.playSeconds = 900;
            RefreshFeatureButtons();
            TickArcadeCorner();
            bool late = buttons["friendsLink"].gameObject.activeSelf && buttons["shiftGoals"].gameObject.activeSelf
                && arcadeCornerModel.activeSelf && FeatureEnabled(Feature.Company);
            bool announcedOnce = FeatureGate.MarkSeen(Feature.Goals, save) && !FeatureGate.MarkSeen(Feature.Goals, save);
            bool pass = fresh && purchases && goals && campaignNeedsOpenShop && middle && late && announcedOnce;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity feature gates: fresh=" + fresh + " purchases=" + purchases
                + " goals=" + goals + " campaignNeedsOpenShop=" + campaignNeedsOpenShop + " middle=" + middle
                + " late=" + late + " announcedOnce=" + announcedOnce);
            Application.Quit(pass ? 0 : 1);
        }
    }
}
