using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // The player's company: its name runs through shop signs and its badge logo (LogoArt) through the HUD and workshops.
    public sealed partial class RepairTownGame
    {
        // A property, so static initialisers in other partial files never see it unset.
        private static Color[] LogoColors => LogoArt.Colors;
        // The first setup is free; later a new name costs 20 diamonds and a new logo (shape, colour or emblem) 10.
        public const int RenameDiamonds = 20;
        public const int RelogoDiamonds = 10;
        private int draftLogoShape;
        private int draftLogoColor;
        private int draftLogoIcon;
        private bool companyWasSet;
        private GameObject companyPanel;
        private InputField companyInput;
        private Image[] hudLogoParts, companyLogoParts;
        private Image companyRibbon;
        private readonly Image[] logoShapeIcons = new Image[LogoArt.ShapeCount];
        private readonly GameObject[] logoShapeRings = new GameObject[LogoArt.ShapeCount];
        private readonly GameObject[] logoColorRings = new GameObject[LogoArt.Colors.Length];
        private readonly GameObject[] logoIconRings = new GameObject[LogoArt.EmblemCount];
        private readonly List<Image[]> placedLogos = new List<Image[]>();

        private static readonly CultureInfo TurkishCulture = new CultureInfo("tr-TR");

        private string ShopDisplayName(int index)
        {
            string type = T(shops[index].titleKey);
            return string.IsNullOrEmpty(save.companyName) ? type : save.companyName + " " + type;
        }

        private string ShopSignText(int index)
        {
            string type = (save.language == "tr" ? TurkishShopSigns : EnglishShopSigns)[index];
            if (string.IsNullOrEmpty(save.companyName)) return type;
            CultureInfo culture = save.language == "tr" ? TurkishCulture : CultureInfo.InvariantCulture;
            return save.companyName.ToUpper(culture) + "\n" + type;
        }

        // Keeps the longest sign line inside the 3.6 m board.
        private static void FitSign(TextMesh sign)
        {
            int longest = 1;
            foreach (string line in sign.text.Split('\n')) longest = Mathf.Max(longest, line.Length);
            sign.characterSize = Mathf.Min(0.075f, 3.2f / (longest * 4.6f));
        }

        // Strings used only by the logo maker.
        private string LT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "companyShapeLabel": return tr ? "Rozet şekli" : "Badge shape";
                case "companyRibbonEmpty": return tr ? "ŞİRKET ADI" : "COMPANY NAME";
                default: return key;
            }
        }

        private static RectTransform LogoBox(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            GameObject box = new GameObject(name, typeof(RectTransform));
            box.transform.SetParent(parent, false);
            RectTransform rect = box.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        private static Image LogoChoiceImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // Navy outline that marks the chosen option; hidden until selected.
        private static GameObject LogoSelectRing(Transform button, int shape, float size)
        {
            GameObject ring = LogoChoiceImage(button, "Selected ring", LogoArt.SelectRing(shape), Vector2.zero, new Vector2(size, size), Navy).gameObject;
            ring.SetActive(false);
            return ring;
        }

        // Places the player's logo in the middle of parent (e.g. a shop sign); RefreshAll keeps it current.
        private RectTransform ComposeCompanyLogo(RectTransform parent, float size)
        {
            RectTransform logo = LogoBox("Company logo", parent, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Image[] parts = LogoArt.Compose(logo, size);
            LogoArt.Paint(parts, save.logoShape, save.logoColor, save.logoIcon);
            placedLogos.Add(parts);
            return logo;
        }

        // HUD logo next to the crew counter; tapping it opens the company panel.
        private void BuildHudLogo()
        {
            float size = UsePortraitLayout ? 50f : 62f;
            RectTransform logo = LogoBox("Company logo button", safeRoot, new Vector2(0f, 1f), UsePortraitLayout ? new Vector2(297f, -35f) : new Vector2(596f, -41f), size);
            hudLogoParts = LogoArt.Compose(logo, size);
            hudLogoParts[0].raycastTarget = true;
            Button button = logo.gameObject.AddComponent<Button>();
            button.targetGraphic = hudLogoParts[1];
            button.onClick.AddListener(OpenCompanyPanel);
            buttons["companyLogo"] = button;
        }

        private void BuildLanguageToggle()
        {
            if (companyPanel == null) return;
            Transform card = companyPanel.transform.GetChild(0);
            MakeButton("companyLanguage", "", new Vector2(300f, 445f), new Vector2(104f, 54f), () => SetLanguage(save.language == "tr" ? "en" : "tr"), false, Teal, false, card);
            labels["companyLanguage"].fontSize = 22;
            labels["companyLanguage"].resizeTextMaxSize = 22;
        }

        private void BuildCompanyPanel()
        {
            companyPanel = ModalCard("Company", new Vector2(760f, 1000f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 445f), new Vector2(720f, 100f));
            ModalLabel("companyTitle", new Vector2(0f, 445f), new Vector2(640f, 65f), 37, Color.white, card);
            companyLogoParts = LogoArt.Compose(LogoBox("Company logo preview", card, new Vector2(0.5f, 0.5f), new Vector2(0f, 314f), 160f), 160f);
            // The name ribbon overlaps the badge's lower edge like a game crest.
            companyRibbon = LogoChoiceImage(card, "Company name ribbon", LogoArt.RibbonLabel(), new Vector2(0f, 228f), new Vector2(440f, 60f), Navy);
            companyRibbon.type = Image.Type.Sliced;
            Shadow ribbonShadow = companyRibbon.gameObject.AddComponent<Shadow>();
            ribbonShadow.effectColor = new Color(0.04f, 0.10f, 0.15f, 0.30f);
            ribbonShadow.effectDistance = new Vector2(0f, -3f);
            ModalLabel("companyRibbonName", new Vector2(0f, 2f), new Vector2(320f, 44f), 26, Color.white, companyRibbon.transform);
            ModalLabel("companyNameLabel", new Vector2(0f, 178f), new Vector2(600f, 28f), 21, Navy, card);
            companyInput = MakeNameInput("Company name", new Vector2(0f, 125f), card);
            companyInput.characterLimit = 14;
            companyInput.onEndEdit.RemoveAllListeners();
            companyInput.onEndEdit.AddListener(_ => RefreshAll());
            ModalLabel("companyPreview", new Vector2(0f, 68f), new Vector2(680f, 36f), 22, Navy, card);

            ModalLabel("companyShapeLabel", new Vector2(0f, 30f), new Vector2(580f, 28f), 22, Road, card);
            for (int i = 0; i < LogoArt.ShapeCount; i++)
            {
                int choice = i;
                Button shapeButton = MakeButton("logoShape" + i, "", new Vector2(-260f + i * 104f, -32f), new Vector2(76f, 76f), () => { draftLogoShape = choice; RefreshAll(); }, false, Color.white, false, card);
                logoShapeIcons[i] = LogoChoiceImage(shapeButton.transform, "Shape", LogoArt.Base(i), Vector2.zero, new Vector2(54f, 54f), LogoColors[0]);
                logoShapeRings[i] = LogoSelectRing(shapeButton.transform, 2, 90f);
            }

            ModalLabel("companyColorLabel", new Vector2(0f, -96f), new Vector2(580f, 28f), 22, Road, card);
            for (int i = 0; i < LogoColors.Length; i++)
            {
                int choice = i;
                // Two rows of five round two-tone swatches.
                Button swatch = MakeButton("logoColor" + i, "", new Vector2(-208f + (i % 5) * 104f, -145f - (i / 5) * 66f), new Vector2(56f, 56f), () => { draftLogoColor = choice; RefreshAll(); }, false, LogoArt.EdgeColor(i), false, card);
                Image swatchImage = swatch.GetComponent<Image>();
                swatchImage.sprite = LogoArt.Base(0);
                swatchImage.type = Image.Type.Simple;
                LogoChoiceImage(swatch.transform, "Face", LogoArt.Face(0), Vector2.zero, new Vector2(56f, 56f), LogoColors[i]);
                logoColorRings[i] = LogoSelectRing(swatch.transform, 0, 70f);
            }

            ModalLabel("companyIconLabel", new Vector2(0f, -264f), new Vector2(580f, 28f), 22, Road, card);
            for (int i = 0; i < LogoArt.EmblemCount; i++)
            {
                int choice = i;
                Button iconButton = MakeButton("logoIcon" + i, "", new Vector2(-294f + i * 84f, -318f), new Vector2(66f, 66f), () => { draftLogoIcon = choice; RefreshAll(); }, false, Navy, false, card);
                LogoChoiceImage(iconButton.transform, "Icon", LogoArt.Emblem(i), Vector2.zero, new Vector2(44f, 44f), Color.white);
                logoIconRings[i] = LogoSelectRing(iconButton.transform, 2, 80f);
            }

            MakeButton("companyDone", "", new Vector2(0f, -430f), new Vector2(570f, 66f), CloseCompanyPanel, false, Teal, false, card);
            MakeButton("companyCancel", "", new Vector2(-235f, -430f), new Vector2(230f, 66f), CancelCompanyPanel, false, Coral, false, card);
        }

        private void OpenCompanyPanel()
        {
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            companyInput.text = save.companyName;
            draftLogoShape = save.logoShape;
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
            bool relogo = draftLogoShape != save.logoShape || draftLogoColor != save.logoColor || draftLogoIcon != save.logoIcon;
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
            save.logoShape = draftLogoShape;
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
            LogoArt.Paint(hudLogoParts, save.logoShape, save.logoColor, save.logoIcon);
            placedLogos.RemoveAll(parts => parts[0] == null);
            foreach (Image[] parts in placedLogos) LogoArt.Paint(parts, save.logoShape, save.logoColor, save.logoIcon);
            LogoArt.Paint(companyLogoParts, draftLogoShape, draftLogoColor, draftLogoIcon);
            labels["companyTitle"].text = T("companyTitle");
            if (labels.ContainsKey("companyLanguage")) labels["companyLanguage"].text = save.language == "tr" ? "TR | en" : "tr | EN";
            labels["companyNameLabel"].text = T("companyNameLabel");
            labels["companyShapeLabel"].text = LT("companyShapeLabel");
            labels["companyColorLabel"].text = T("companyColorLabel");
            labels["companyIconLabel"].text = T("companyIconLabel");
            string draftName = companyInput.isFocused ? save.companyName : SanitizeName(companyInput.text);
            labels["companyPreview"].text = string.IsNullOrEmpty(draftName) ? T("companyEmptyHint") : draftName + " " + T(shops[1].titleKey);
            CultureInfo culture = save.language == "tr" ? TurkishCulture : CultureInfo.InvariantCulture;
            labels["companyRibbonName"].text = string.IsNullOrEmpty(draftName) ? LT("companyRibbonEmpty") : draftName.ToUpper(culture);
            companyRibbon.color = LogoArt.EdgeColor(draftLogoColor);
            int cost = companyPanel.activeSelf ? CompanyChangeCost() : 0;
            labels["companyDone"].text = cost > 0 ? T("companySaveFor") + " " + cost + " " + T("diamonds") : companyWasSet ? T("companySave") : T("companyDone");
            labels["companyCancel"].text = T("companyCancel");
            buttons["companyCancel"].gameObject.SetActive(companyWasSet);
            // With Cancel shown, Done moves right to share the bottom row.
            RectTransform done = buttons["companyDone"].GetComponent<RectTransform>();
            done.anchoredPosition = new Vector2(companyWasSet ? 115f : 0f, -430f);
            done.sizeDelta = new Vector2(companyWasSet ? 440f : 570f, 66f);
            for (int i = 0; i < logoShapeRings.Length; i++)
            {
                logoShapeRings[i].SetActive(draftLogoShape == i);
                logoShapeIcons[i].color = LogoArt.MainColor(draftLogoColor);
            }
            for (int i = 0; i < logoColorRings.Length; i++) logoColorRings[i].SetActive(draftLogoColor == i);
            for (int i = 0; i < logoIconRings.Length; i++)
            {
                logoIconRings[i].SetActive(draftLogoIcon == i);
                buttons["logoIcon" + i].GetComponent<Image>().color = draftLogoIcon == i ? Teal : Navy;
            }
            if (workerNameInput != null && !workerNameInput.isFocused && workerPanel.activeSelf)
                workerNameInput.text = WorkerName(selectedShop, selectedWorker);
        }
    }
}
