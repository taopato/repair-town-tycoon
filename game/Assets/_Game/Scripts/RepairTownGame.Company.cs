using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // The player's company: its name runs through shop signs and titles, and a simple logo
    // (colour + emblem) appears in the HUD and on every workshop's sign emblem.
    public sealed partial class RepairTownGame
    {
        // Literal colours: static initialisers in other partial files may not have run yet.
        private static readonly Color[] LogoColors =
        {
            new Color(0.93f, 0.44f, 0.33f), new Color(0.20f, 0.66f, 0.66f), new Color(0.38f, 0.58f, 0.77f),
            new Color(0.50f, 0.48f, 0.72f), new Color(0.96f, 0.71f, 0.22f), new Color(0.30f, 0.62f, 0.42f)
        };
        private static readonly int[] LogoIcons = { 4, 5, 0, 7, 8, 9 };
        // The first setup is free; later a new name costs 20 diamonds and a new logo 10.
        public const int RenameDiamonds = 20;
        public const int RelogoDiamonds = 10;
        private int draftLogoColor;
        private int draftLogoIcon;
        private bool companyWasSet;
        private GameObject companyPanel;
        private InputField companyInput;
        private Image hudLogoBack, hudLogoIcon, companyLogoBack, companyLogoIcon;

        private string ShopDisplayName(int index)
        {
            string type = T(shops[index].titleKey);
            return string.IsNullOrEmpty(save.companyName) ? type : save.companyName + " " + type;
        }

        private string ShopSignText(int index)
        {
            string type = (save.language == "tr" ? TurkishShopSigns : EnglishShopSigns)[index];
            if (string.IsNullOrEmpty(save.companyName)) return type;
            CultureInfo culture = save.language == "tr" ? new CultureInfo("tr-TR") : CultureInfo.InvariantCulture;
            return save.companyName.ToUpper(culture) + "\n" + type;
        }

        // Keeps the longest sign line inside the 3.6 m board.
        private static void FitSign(TextMesh sign)
        {
            int longest = 1;
            foreach (string line in sign.text.Split('\n')) longest = Mathf.Max(longest, line.Length);
            sign.characterSize = Mathf.Min(0.075f, 3.2f / (longest * 4.6f));
        }

        private void PaintLogo(Image back, Image icon, int color, int emblem)
        {
            if (back == null) return;
            back.color = LogoColors[Mathf.Clamp(color, 0, LogoColors.Length - 1)];
            icon.sprite = MobileIconFactory.Icon(LogoIcons[Mathf.Clamp(emblem, 0, LogoIcons.Length - 1)]);
        }

        private static Image LogoImage(Transform parent, string name, Vector2 anchor, Vector2 position, float size, out Image icon)
        {
            GameObject back = new GameObject(name, typeof(RectTransform), typeof(Image));
            back.transform.SetParent(parent, false);
            RectTransform rect = back.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            Image backImage = back.GetComponent<Image>();
            backImage.sprite = MobileIconFactory.Circle();
            GameObject symbol = new GameObject("Logo emblem", typeof(RectTransform), typeof(Image));
            symbol.transform.SetParent(back.transform, false);
            RectTransform symbolRect = symbol.GetComponent<RectTransform>();
            symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.sizeDelta = new Vector2(size * 0.58f, size * 0.58f);
            icon = symbol.GetComponent<Image>();
            icon.color = Color.white;
            icon.raycastTarget = false;
            return backImage;
        }

        // HUD logo next to the crew counter; tapping it opens the company panel.
        private void BuildHudLogo()
        {
            hudLogoBack = LogoImage(safeRoot, "Company logo button", new Vector2(0f, 1f), UsePortraitLayout ? new Vector2(297f, -35f) : new Vector2(596f, -41f), UsePortraitLayout ? 50f : 62f, out hudLogoIcon);
            Button button = hudLogoBack.gameObject.AddComponent<Button>();
            button.targetGraphic = hudLogoBack;
            button.onClick.AddListener(OpenCompanyPanel);
            buttons["companyLogo"] = button;
        }

        private void BuildCompanyPanel()
        {
            companyPanel = ModalCard("Company", new Vector2(760f, 860f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 360f), new Vector2(720f, 100f));
            ModalLabel("companyTitle", new Vector2(0f, 360f), new Vector2(640f, 65f), 37, Color.white, card);
            companyLogoBack = LogoImage(card, "Company logo preview", new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), 120f, out companyLogoIcon);
            companyLogoBack.raycastTarget = false;
            ModalLabel("companyNameLabel", new Vector2(0f, 165f), new Vector2(580f, 40f), 23, Navy, card);
            companyInput = MakeNameInput("Company name", new Vector2(0f, 115f), card);
            companyInput.characterLimit = 14;
            companyInput.onEndEdit.RemoveAllListeners();
            companyInput.onEndEdit.AddListener(_ => RefreshAll());
            ModalLabel("companyColorLabel", new Vector2(0f, 40f), new Vector2(580f, 36f), 22, Road, card);
            ModalLabel("companyIconLabel", new Vector2(0f, -75f), new Vector2(580f, 36f), 22, Road, card);
            for (int i = 0; i < LogoColors.Length; i++)
            {
                int choice = i;
                MakeButton("logoColor" + i, "", new Vector2(-225f + i * 90f, -10f), new Vector2(70f, 70f), () => { draftLogoColor = choice; RefreshAll(); }, false, LogoColors[i], false, card);
                Button iconButton = MakeButton("logoIcon" + i, "", new Vector2(-225f + i * 90f, -125f), new Vector2(70f, 70f), () => { draftLogoIcon = choice; RefreshAll(); }, false, Navy, false, card);
                GameObject symbol = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                symbol.transform.SetParent(iconButton.transform, false);
                RectTransform symbolRect = symbol.GetComponent<RectTransform>();
                symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
                symbolRect.sizeDelta = new Vector2(40f, 40f);
                Image symbolImage = symbol.GetComponent<Image>();
                symbolImage.sprite = MobileIconFactory.Icon(LogoIcons[i]);
                symbolImage.raycastTarget = false;
            }
            ModalLabel("companyPreview", new Vector2(0f, -205f), new Vector2(680f, 50f), 24, Navy, card);
            MakeButton("companyDone", "", new Vector2(0f, -290f), new Vector2(570f, 72f), CloseCompanyPanel, false, Teal, false, card);
            MakeButton("companyCancel", "", new Vector2(0f, -375f), new Vector2(420f, 58f), CancelCompanyPanel, false, Coral, false, card);
        }

        private void OpenCompanyPanel()
        {
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            companyInput.text = save.companyName;
            draftLogoColor = save.logoColor;
            draftLogoIcon = save.logoIcon;
            companyWasSet = !string.IsNullOrEmpty(save.companyName);
            companyPanel.SetActive(true);
            RefreshAll();
        }

        private int CompanyChangeCost()
        {
            if (!companyWasSet) return 0;
            bool renamed = SanitizeName(companyInput.text) != save.companyName;
            bool relogo = draftLogoColor != save.logoColor || draftLogoIcon != save.logoIcon;
            return (renamed ? RenameDiamonds : 0) + (relogo ? RelogoDiamonds : 0);
        }

        private void CloseCompanyPanel()
        {
            int cost = CompanyChangeCost();
            if (cost > save.diamonds)
            {
                Notice(T("notEnoughDiamonds"));
                if (PurchaseService.Ready) { companyPanel.SetActive(false); OpenStore(); }
                return;
            }
            save.diamonds -= cost;
            save.companyName = SanitizeName(companyInput.text);
            save.logoColor = draftLogoColor;
            save.logoIcon = draftLogoIcon;
            ApplyCompanyIdentity();
            RefreshAdSurfaces(true);
            companyPanel.SetActive(false);
        }

        // Leaving without saving keeps the old identity; the very first setup cannot be skipped empty.
        private void CancelCompanyPanel()
        {
            if (!companyWasSet) { CloseCompanyPanel(); return; }
            companyPanel.SetActive(false);
            RefreshAll();
        }

        // Pushes the name and logo into signs, sign emblems and every label that shows them.
        private void ApplyCompanyIdentity()
        {
            foreach (ShopRuntime shop in shops)
            {
                if (shopSigns[shop.index] != null) { shopSigns[shop.index].text = ShopSignText(shop.index); FitSign(shopSigns[shop.index]); }
                if (shop.emblem != null) shop.emblem.sharedMaterial = MaterialFor(LogoColors[Mathf.Clamp(save.logoColor, 0, LogoColors.Length - 1)]);
                if (shop.decorLogo != null) shop.decorLogo.sharedMaterial = MaterialFor(LogoColors[Mathf.Clamp(save.logoColor, 0, LogoColors.Length - 1)]);
            }
            Save();
            RefreshAll();
        }

        private void RefreshCompanyUi()
        {
            if (companyPanel == null) return;
            PaintLogo(hudLogoBack, hudLogoIcon, save.logoColor, save.logoIcon);
            PaintLogo(companyLogoBack, companyLogoIcon, draftLogoColor, draftLogoIcon);
            labels["companyTitle"].text = T("companyTitle");
            labels["companyNameLabel"].text = T("companyNameLabel");
            labels["companyColorLabel"].text = T("companyColorLabel");
            labels["companyIconLabel"].text = T("companyIconLabel");
            string draftName = companyInput.isFocused ? save.companyName : SanitizeName(companyInput.text);
            labels["companyPreview"].text = string.IsNullOrEmpty(draftName) ? T("companyEmptyHint") : draftName + " " + T(shops[1].titleKey);
            int cost = companyPanel.activeSelf ? CompanyChangeCost() : 0;
            labels["companyDone"].text = cost > 0 ? T("companySaveFor") + " " + cost + " " + T("diamonds") : companyWasSet ? T("companySave") : T("companyDone");
            labels["companyCancel"].text = T("companyCancel");
            buttons["companyCancel"].gameObject.SetActive(companyWasSet);
            for (int i = 0; i < LogoColors.Length; i++)
            {
                // The chosen swatch grows a little; the chosen emblem turns teal (no special glyphs needed in the font).
                buttons["logoColor" + i].transform.localScale = Vector3.one * (draftLogoColor == i ? 1.18f : 1f);
                buttons["logoIcon" + i].GetComponent<Image>().color = draftLogoIcon == i ? Teal : Navy;
            }
            if (workerNameInput != null && !workerNameInput.isFocused && workerPanel.activeSelf)
                workerNameInput.text = WorkerName(selectedShop, selectedWorker);
        }
    }
}
