using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // The original nine-row modal was too dense on a portrait phone. Keep the same purchase actions
    // but let players focus on the four workshop decisions or the five business decisions at a time.
    public sealed partial class RepairTownGame
    {
        private static readonly string[] CoreUpgradeRows = { "station", "speed", "queue", "phone" };
        private static readonly string[] BusinessUpgradeRows = { "decor", "night", "manager", "designRow", "apprenticeRow" };
        private int upgradePage;
        private bool upgradePagerReady;

        private void BuildUpgradePager()
        {
            if (upgradesPanel == null || !buttons.ContainsKey("apprenticeRow")) return;
            Transform card = upgradesPanel.transform.GetChild(0);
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
            card.sizeDelta = new Vector2(770f, business ? 790f : 630f);
            float shift = business ? 70f : 0f;
            RectTransform header = card.Find("Workshop management header") as RectTransform;
            if (header != null) { header.anchoredPosition = new Vector2(0f, 255f + shift); header.sizeDelta = new Vector2(710f, 90f); }
            labels["upgradesTitle"].rectTransform.anchoredPosition = new Vector2(-35f, 258f + shift);
            buttons["upgradesClose"].GetComponent<RectTransform>().anchoredPosition = new Vector2(320f, 258f + shift);
            labels["upgradeSummary"].rectTransform.anchoredPosition = new Vector2(0f, 185f + shift);
            labels["upgradeHint"].rectTransform.anchoredPosition = new Vector2(0f, business ? -365f : -285f);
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
                row.gameObject.SetActive(!business);
                RectTransform rect = row.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0f, 45f - i * 90f);
                rect.sizeDelta = new Vector2(680f, 76f);
            }
            for (int i = 0; i < BusinessUpgradeRows.Length; i++)
            {
                Button row = buttons[BusinessUpgradeRows[i]];
                row.gameObject.SetActive(business && selectedResaleStore < 0);
                RectTransform rect = row.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(0f, 100f - i * 98f);
                rect.sizeDelta = new Vector2(680f, 92f);
            }
        }
    }
}
