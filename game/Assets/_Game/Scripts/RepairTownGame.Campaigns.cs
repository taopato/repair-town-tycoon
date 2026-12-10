using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RepairTown
{
    // Marketing: the HUD "Advertise" button opens six campaigns (flyers, roadside boards, radio, newspaper,
    // TV, city screens). Running campaigns raise income and/or footfall and put the logo on city ad places.
    // Also: moving the company to the next city.
    public sealed partial class RepairTownGame
    {
        private static readonly int[] CampaignIcons = { 3, 0, 5, 1, 7, 9 };
        private GameObject campaignPanel;
        private GameObject moveCityPanel;

        private void BuildCampaignPanel()
        {
            campaignPanel = ModalCard("Campaigns", new Vector2(780f, 980f), out Transform card);
            if (!UsePortraitLayout) card.localScale = Vector3.one * 0.85f;
            AddModalHeader(card, new Vector2(0f, 440f), new Vector2(740f, 100f));
            ModalLabel("campaignTitle", new Vector2(0f, 440f), new Vector2(660f, 65f), 37, Color.white, card);
            ModalLabel("campaignHint", new Vector2(0f, 368f), new Vector2(700f, 56f), 21, Road, card);
            for (int i = 0; i < CampaignRules.KindCount; i++)
            {
                CampaignKind kind = (CampaignKind)i;
                Color accent = i == (int)CampaignKind.Radio ? Gold : i >= (int)CampaignKind.Television ? new Color(0.50f, 0.48f, 0.72f) : Teal;
                MakeButton("campaign" + i, "", new Vector2(0f, 300f - i * 112f), new Vector2(700f, 102f), () => StartCampaign(kind), false, accent, false, card);
                StyleUpgradeRow("campaign" + i, CampaignIcons[i], accent);
                labels["campaign" + i].fontSize = 23;
                labels["campaign" + i].resizeTextMaxSize = 23;
            }
            MakeButton("campaignClose", "", new Vector2(0f, -390f), new Vector2(570f, 64f), () => campaignPanel.SetActive(false), false, Coral, false, card);
        }

        private void OpenCampaignPanel()
        {
            if (!FeatureEnabled(Feature.Campaigns)) return;
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            campaignPanel.SetActive(true);
            PlaySound(panelSound);
            RefreshAll();
        }

        private long CampaignCoinCost(CampaignKind kind)
        {
            double minutes = CampaignRules.Get(kind).coinMinutes;
            return minutes <= 0d ? 0 : Math.Max(50, TimeSkipCoins(minutes * 60d));
        }

        private void StartCampaign(CampaignKind kind)
        {
            DateTime now = DateTime.UtcNow;
            CampaignRules.Campaign campaign = CampaignRules.Get(kind);
            if (!CampaignRules.Available(kind, save.cityIndex)) { Notice(T("campaignLocked")); return; }
            if (!CampaignRules.CanStart(save, kind, now)) { Notice(T("campaignRunning")); return; }
            if (campaign.rewardedVideo)
            {
                ShowTrackedRewardedAd(earned =>
                {
                    if (!earned) { Notice(T("adNoReward")); return; }
                    LaunchCampaign(kind);
                });
                return;
            }
            if (campaign.diamonds > 0)
            {
                if (save.diamonds < campaign.diamonds)
                {
                    Notice(T("notEnoughDiamonds"));
                    if (PurchaseService.Ready) OpenStore();
                    return;
                }
                save.diamonds -= campaign.diamonds;
                LaunchCampaign(kind);
                return;
            }
            if (!Spend(CampaignCoinCost(kind))) return;
            LaunchCampaign(kind);
        }

        private void LaunchCampaign(CampaignKind kind)
        {
            CampaignRules.Start(save, kind, DateTime.UtcNow);
            PlaySound(purchaseSound);
            Notice(T("campaignStarted") + " " + T("campaignName" + (int)kind));
            RefreshAdSurfaces(true);
            Save();
            RefreshAll();
        }

        private static string Clock(TimeSpan time)
        {
            return (int)time.TotalMinutes + ":" + time.Seconds.ToString("00");
        }

        private void RefreshCampaignUi()
        {
            if (campaignPanel == null) return;
            DateTime now = DateTime.UtcNow;
            int active = CampaignRules.ActiveCount(save, now);
            TimeSpan soonest = TimeSpan.MaxValue;
            foreach (CampaignRules.Campaign c in CampaignRules.All)
            {
                TimeSpan left = CampaignRules.Remaining(save, c.kind, now);
                if (left > TimeSpan.Zero && left < soonest) soonest = left;
            }
            Button hud = buttons["adBoost"];
            bool enabled = FeatureEnabled(Feature.Campaigns);
            // Promotions open from Manage and the ad boards; the HUD button stays hidden.
            SetVisible(hud.gameObject, false);
            hud.interactable = enabled;
            RefreshCampaignRow(active, soonest);
            labels["adBoost"].text = active > 0 ? T("campaignHud") + "  " + Clock(soonest) : T("campaignHud");
            labels["campaignTitle"].text = T("campaignTitle");
            double income = CampaignRules.IncomeMultiplier(save, now), demand = CampaignRules.DemandMultiplier(save, now);
            labels["campaignHint"].text = active > 0
                ? T("campaignNow") + "  " + T("campaignIncome") + " ×" + income.ToString("0.##") + "   " + T("campaignDemand") + " ×" + demand.ToString("0.##")
                : T("campaignHint");
            for (int i = 0; i < CampaignRules.KindCount; i++)
            {
                CampaignKind kind = (CampaignKind)i;
                CampaignRules.Campaign c = CampaignRules.Get(kind);
                string effect = T("campaignIncome") + " ×" + c.income.ToString("0.##") + (c.demand > 1d ? "  " + T("campaignDemand") + " ×" + c.demand.ToString("0.##") : "") + "  •  " + c.seconds / 60 + " " + T("minutesShort");
                string price;
                bool available = CampaignRules.Available(kind, save.cityIndex);
                if (!available) price = T("campaignLockedRow");
                else if (CampaignRules.Active(save, kind, now)) price = T("campaignActive") + " " + Clock(CampaignRules.Remaining(save, kind, now));
                else if (c.rewardedVideo) price = RewardReady ? T("campaignByAd") : T("adLoading");
                else if (c.diamonds > 0) price = c.diamonds + " " + T("diamonds");
                else price = CampaignCoinCost(kind).ToString("N0") + " " + T("coins");
                labels["campaign" + i].text = T("campaignName" + i) + "  —  " + price + "\n" + effect;
                buttons["campaign" + i].interactable = available && CampaignRules.CanStart(save, kind, now) && (!c.rewardedVideo || RewardReady);
            }
            labels["campaignClose"].text = T("continue");
            RefreshMoveCityUi();
        }

        // ---------- moving to the next city ----------

        private void BuildMoveCityPanel()
        {
            moveCityPanel = ModalCard("Move city", new Vector2(760f, 760f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 320f), new Vector2(720f, 100f));
            ModalLabel("moveTitle", new Vector2(0f, 320f), new Vector2(660f, 65f), 37, Color.white, card);
            ModalLabel("moveBody", new Vector2(0f, 110f), new Vector2(680f, 300f), 25, Navy, card);
            MakeButton("moveConfirm", "", new Vector2(0f, -150f), new Vector2(600f, 90f), MoveToNextCity, false, Teal, false, card);
            MakeButton("moveLater", "", new Vector2(0f, -270f), new Vector2(570f, 64f), () => moveCityPanel.SetActive(false), false, Coral, false, card);
            Button hud = MakeButton("moveCityHud", "", Vector2.zero, new Vector2(220f, 66f), () => { moveCityPanel.SetActive(true); RefreshAll(); }, false, new Color(0.50f, 0.48f, 0.72f));
            RectTransform rect = hud.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-20f, 186f);
            // Sits with the other HUD buttons, under every modal panel.
            hud.transform.SetSiblingIndex(buttons["adBoost"].transform.GetSiblingIndex() + 1);
            hud.gameObject.SetActive(false);
        }

        private string CityName(int cityIndex)
        {
            int district = CityRules.District(cityIndex);
            if (district < 0) return T("cityName" + CityRules.Tier(cityIndex));
            int round = CityRules.DistrictRound(cityIndex);
            return T("districtName" + district) + (round > 0 ? " " + (round + 1) : "");
        }

        // Once the opening screens are gone, tell the player which trade this district rewards.
        private System.Collections.IEnumerator ShowDistrictSpecialty()
        {
            yield return new WaitForSecondsRealtime(2.4f);
            float waited = 0f;
            while (AnyPanelOpen() && waited < 30f) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Notice(DistrictSpecialtyText(save.cityIndex));
        }

        // The destination's featured trade is shown before committing to the move.
        private string DistrictSpecialtyText(int cityIndex)
        {
            int featured = CityRules.FeaturedShop(cityIndex);
            if (featured < 0) return "";
            string trade = T(shops[featured].titleKey);
            return save.language == "tr"
                ? CityName(cityIndex) + " uzmanlığı: " + trade + " %50 fazla kazandırır, daha çok müşteri gelir."
                : CityName(cityIndex) + " specialty: " + trade + " pays 50% more and draws more customers.";
        }

        private void RefreshMoveCityUi()
        {
            if (moveCityPanel == null) return;
            bool canMove = CityRules.CanMove(save);
            buttons["moveCityHud"].gameObject.SetActive(canMove);
            labels["moveCityHud"].text = T("moveHud");
            labels["moveTitle"].text = T("moveTitle");
            labels["moveBody"].text = string.Format(T("moveBody"), CityName(save.cityIndex), CityName(save.cityIndex + 1),
                CityRules.RewardMultiplier(save.cityIndex + 1).ToString("0.#"), CityRules.CostMultiplier(save.cityIndex + 1).ToString("0.#"))
                + (CityRules.FeaturedShop(save.cityIndex + 1) >= 0 ? "\n\n" + DistrictSpecialtyText(save.cityIndex + 1) : "")
                + "\n\n" + ReputationCityText();
            labels["moveConfirm"].text = T("moveConfirm") + " " + CityName(save.cityIndex + 1);
            buttons["moveConfirm"].interactable = canMove;
            labels["moveLater"].text = T("continue");
        }

        // Resets the shops for the next city, saves and rebuilds the scene from the new save.
        private void MoveToNextCity()
        {
            if (!CityRules.CanMove(save)) return;
            CityRules.MoveToNextCity(save);
            Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
