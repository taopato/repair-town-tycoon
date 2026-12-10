using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // V43-B6: goals, chests and daily rewards share one tabbed screen, and promotions moved from a HUD button
    // into Manage (the ad boards in town still open them).
    public sealed partial class RepairTownGame
    {
        private static readonly string[] RewardTabNames = { "Goals", "Chests", "Daily" };
        private static readonly string[] RewardRows = { "miniGameLink", "dailyDiamond", "adDiamonds", "cityRewardsLink", "friendsLink" };
        private bool rewardTabsReady;

        private void BuildHub()
        {
            if (goalsPanel == null || rewardsPanel == null) return;

            // Goals card: lift the header and push the content down to make room for the tabs.
            RectTransform goals = (RectTransform)goalsPanel.transform.GetChild(0);
            const float extra = 74f;
            goals.sizeDelta += new Vector2(0f, extra);
            foreach (RectTransform child in goals)
            {
                bool top = child.name == "Modal header" || child == labels["goalsTitle"].rectTransform;
                child.anchoredPosition += new Vector2(0f, top ? extra * 0.5f : -extra * 0.5f);
            }
            AddRewardTabs(goals, "goalsTab", 0, 300f);

            RectTransform rewards = (RectTransform)rewardsPanel.transform.GetChild(0);
            AddRewardTabs(rewards, "rewardsTab", 2, 300f);
            labels["rewardsHint"].rectTransform.anchoredPosition = new Vector2(0f, 238f);
            labels["rewardsHint"].rectTransform.sizeDelta = new Vector2(630f, 52f);
            labels["rewardsHint"].fontSize = 22;
            labels["rewardsHint"].resizeTextMaxSize = 22;
            rewardTabsReady = true;

            if (upgradesPanel != null && !buttons.ContainsKey("campaignsLink"))
            {
                Color accent = new Color(0.86f, 0.55f, 0.13f);
                MakeButton("campaignsLink", "", Vector2.zero, new Vector2(680f, 92f), OpenCampaignPanel, false, accent, false,
                    upgradesPanel.transform.GetChild(0));
                StyleUpgradeRow("campaignsLink", 3, accent);
                ApplyUpgradePage();
            }
            RefreshHub();
        }

        private void AddRewardTabs(RectTransform card, string prefix, int active, float y)
        {
            for (int i = 0; i < RewardTabNames.Length; i++)
            {
                int tab = i;
                string key = prefix + RewardTabNames[i];
                Button button = MakeButton(key, "", new Vector2(-220f + i * 220f, y), new Vector2(208f, 56f), () => OpenRewardTab(tab),
                    false, i == active ? Teal : new Color(0.83f, 0.85f, 0.82f), false, card);
                Image face = button.GetComponent<Image>();
                face.sprite = RoundedUiSprite();
                face.type = Image.Type.Sliced;
                labels[key].fontSize = 26;
                labels[key].resizeTextMaxSize = 26;
                labels[key].color = i == active ? Color.white : Navy;
            }
        }

        private void OpenRewardTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    if (!FeatureEnabled(Feature.Goals)) return;
                    rewardsPanel.SetActive(false);
                    if (!goalsPanel.activeSelf) ToggleGoalsPanel();
                    break;
                case 1:
                    if (!FeatureEnabled(Feature.Rewards)) return;
                    goalsPanel.SetActive(false);
                    rewardsPanel.SetActive(false);
                    OpenShopPanel();
                    break;
                default:
                    if (!FeatureEnabled(Feature.Rewards)) return;
                    goalsPanel.SetActive(false);
                    if (!rewardsPanel.activeSelf) ToggleRewards();
                    break;
            }
            RefreshAll();
        }

        // Called with the feature buttons: tab labels, locked tabs, and the reward rows stacked without gaps.
        private void RefreshHub()
        {
            if (!rewardTabsReady) return;
            bool tr = save.language == "tr";
            string[] names = tr ? new[] { "Hedefler", "Sandıklar", "Günlük" } : new[] { "Goals", "Chests", "Daily" };
            bool[] open = { FeatureEnabled(Feature.Goals), FeatureEnabled(Feature.Rewards), FeatureEnabled(Feature.Rewards) };
            foreach (string prefix in new[] { "goalsTab", "rewardsTab" })
            {
                int shown = 0;
                for (int i = 0; i < RewardTabNames.Length; i++) if (open[i]) shown++;
                int slot = 0;
                for (int i = 0; i < RewardTabNames.Length; i++)
                {
                    string key = prefix + RewardTabNames[i];
                    labels[key].text = names[i];
                    SetVisible(buttons[key].gameObject, open[i] && shown > 1);
                    if (!open[i]) continue;
                    buttons[key].GetComponent<RectTransform>().anchoredPosition = new Vector2((slot - (shown - 1) * 0.5f) * 220f, 300f);
                    slot++;
                }
            }

            float rowY = 150f;
            foreach (string key in RewardRows)
            {
                if (!buttons.TryGetValue(key, out Button row) || !row.gameObject.activeSelf) continue;
                row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, rowY);
                rowY -= 100f;
            }
        }

        private void RefreshCampaignRow(int active, TimeSpan soonest)
        {
            if (!labels.ContainsKey("campaignsLink")) return;
            bool tr = save.language == "tr";
            labels["campaignsLink"].text = (tr ? "Tanıtım kampanyası" : "Promotions") + "\n"
                + (active > 0 ? (tr ? "Sürüyor · " : "Running · ") + Clock(soonest)
                    : tr ? "Daha çok müşteri ve gelir" : "More customers and income");
        }
    }
}
