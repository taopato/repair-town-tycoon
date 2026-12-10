using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // The original nine-row modal was too dense on a portrait phone. Keep the same purchase actions
    // but let players focus on the four workshop decisions or the five business decisions at a time.
    public sealed partial class RepairTownGame
    {
        private static readonly string[] CoreUpgradeRows = { "station", "speed", "queue", "guideMastery", "phone" };
        private static readonly string[] BusinessUpgradeRows = { "decor", "night", "manager", "designRow", "apprenticeRow", "campaignsLink" };
        private int upgradePage;
        private bool upgradePagerReady;

        private void BuildUpgradePager()
        {
            if (upgradesPanel == null || !buttons.ContainsKey("apprenticeRow")) return;
            Transform card = upgradesPanel.transform.GetChild(0);
            MakeButton("guideMastery", "", Vector2.zero, new Vector2(680f, 76f), () => UpgradeMastery(shops[selectedShop]),
                false, Navy, false, card);
            StyleUpgradeRow("guideMastery", 4, Navy);
            Button core = MakeButton("upgradeCoreTab", "", new Vector2(-145f, 125f),
                new Vector2(265f, 56f), () => SelectUpgradePage(0), false, Teal, false, card);
            Button business = MakeButton("upgradeBusinessTab", "", new Vector2(145f, 125f),
                new Vector2(265f, 56f), () => SelectUpgradePage(1), false, Gold, false, card);
            foreach (Button tab in new[] { core, business })
            {
                Image face = tab.GetComponent<Image>();
                face.sprite = RoundedUiSprite();
                face.type = Image.Type.Sliced;
            }
            upgradePagerReady = true;
            ApplyUpgradePage();
        }

        private void SelectUpgradePage(int page)
        {
            upgradePage = Mathf.Clamp(page, 0, 1);
            ApplyUpgradePage();
            Haptics.Enabled = !save.hapticsOff;
        }

        private void ApplyUpgradePage()
        {
            if (!upgradePagerReady || upgradesPanel == null) return;
            bool business = upgradePage == 1;
            RectTransform card = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            card.sizeDelta = new Vector2(770f, business ? 900f : 753f);
            float shift = business ? 115f : 48f;
            RectTransform header = card.Find("Workshop management header") as RectTransform;
            if (header != null) { header.anchoredPosition = new Vector2(0f, 255f + shift); header.sizeDelta = new Vector2(710f, 90f); }
            labels["upgradesTitle"].rectTransform.anchoredPosition = new Vector2(-35f, 258f + shift);
            buttons["upgradesClose"].GetComponent<RectTransform>().anchoredPosition = new Vector2(320f, 258f + shift);
            labels["upgradeSummary"].rectTransform.anchoredPosition = new Vector2(0f, 185f + shift);
            labels["upgradeHint"].rectTransform.anchoredPosition = new Vector2(0f, business ? -418f : -353f);
            labels["upgradeCoreTab"].text = save.language == "tr" ? "ATÖLYE" : "WORKSHOP";
            labels["upgradeBusinessTab"].text = save.language == "tr" ? "İŞLETME" : "BUSINESS";
            labels["upgradeCoreTab"].color = business ? Navy : Color.white;
            labels["upgradeBusinessTab"].color = Navy;
            foreach (string key in new[] { "upgradeCoreTab", "upgradeBusinessTab" })
            {
                labels[key].fontSize = 27;
                labels[key].resizeTextMaxSize = 27;
                buttons[key].GetComponent<RectTransform>().anchoredPosition = new Vector2(key == "upgradeCoreTab" ? -145f : 145f, 125f + shift);
            }
            buttons["upgradeCoreTab"].GetComponent<Image>().color = business ? new Color(0.83f, 0.85f, 0.82f) : Teal;
            buttons["upgradeBusinessTab"].GetComponent<Image>().color = business ? Gold : new Color(0.83f, 0.85f, 0.82f);

            for (int i = 0; i < CoreUpgradeRows.Length; i++)
            {
                Button row = buttons[CoreUpgradeRows[i]];
                row.gameObject.SetActive(!business && (CoreUpgradeRows[i] != "guideMastery" || selectedResaleStore < 0));
                RectTransform rect = row.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0f, 75f - i * 90f);
                rect.sizeDelta = new Vector2(680f, 76f);
            }
            for (int i = 0; i < BusinessUpgradeRows.Length; i++)
            {
                if (!buttons.TryGetValue(BusinessUpgradeRows[i], out Button row)) continue;
                bool campaign = BusinessUpgradeRows[i] == "campaignsLink";
                row.gameObject.SetActive(business && (campaign ? FeatureEnabled(Feature.Campaigns) : selectedResaleStore < 0));
                RectTransform rect = row.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0f, 130f - i * 94f);
                rect.sizeDelta = new Vector2(680f, 92f);
            }
            ShopRuntime shop = shops[selectedShop];
            long price = MasteryCost(shop);
            labels["guideMastery"].text = (save.language == "tr" ? "Seviye atla" : "Level up")
                + "  " + price.ToString("N0") + " " + T("coins")
                + (save.language == "tr" ? "\nAtölyeyi yeniler ve kazancı artırır" : "\nRefit the workshop for more income");
            buttons["guideMastery"].interactable = shop.state.unlocked && save.coins >= price && !ShopUnderConstruction(shop.index);
        }
    }
}
