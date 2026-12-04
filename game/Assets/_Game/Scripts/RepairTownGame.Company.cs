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
        private int draftLogoAccent;
        private bool companyAccentMode;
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
            // The company name stays in the profile and shop card. A single trade
            // word reads much better on the actual fascia at town camera distance.
            return (save.language == "tr" ? TurkishShopSigns : EnglishShopSigns)[index];
        }

        // Keeps the trade name inside the facade board.
        private static void FitSign(TextMesh sign)
        {
            int longest = 1;
            foreach (string line in sign.text.Split('\n')) longest = Mathf.Max(longest, line.Length);
            sign.characterSize = Mathf.Min(0.10f, 4.0f / (longest * 4.6f));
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
            LogoArt.Paint(parts, save.logoShape, save.logoColor, save.logoIcon, save.logoAccent);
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
            MakeButton("companyLanguage", "", new Vector2(300f, 505f), new Vector2(104f, 54f), () => SetLanguage(save.language == "tr" ? "en" : "tr"), false, Teal, false, card);
            labels["companyLanguage"].fontSize = 22;
            labels["companyLanguage"].resizeTextMaxSize = 22;
        }

        private int companyTab;
        private bool companyAdvanced, menuTestMode;
        private readonly Image[][] companyPresetArt = new Image[8][];
        private int companyWizardStep;
        private readonly Image[] companyHudPreview = new Image[4];
        private readonly Image[] companyIconPreview = new Image[4];
        private static readonly int[,] CompanyTemplates =
        {
            { 1, 0, 0 }, { 3, 4, 4 }, { 5, 2, 2 }, { 7, 8, 1 },
            { 6, 5, 8 }, { 8, 9, 14 }, { 10, 3, 3 }, { 11, 1, 15 }
        };

        private void ChooseCompanyTemplate(int template)
        {
            draftLogoShape = CompanyTemplates[template, 0];
            draftLogoColor = CompanyTemplates[template, 1];
            draftLogoIcon = CompanyTemplates[template, 2];
            draftLogoAccent = 0;
            RefreshAll();
        }

        private void BuildCompanyPanel()
        {
            companyPanel = ModalCard("Company", new Vector2(760f, 1120f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 505f), new Vector2(720f, 100f));
            ModalLabel("companyTitle", new Vector2(0f, 505f), new Vector2(640f, 65f), 37, Color.white, card);
            companyLogoParts = LogoArt.Compose(LogoBox("Company logo preview", card, new Vector2(0.5f, 0.5f), new Vector2(0f, 337f), 228f), 228f);
            System.Array.Copy(LogoArt.Compose(LogoBox("HUD badge preview", card, new Vector2(0.5f, 0.5f), new Vector2(-245f, 332f), 80f), 80f), companyHudPreview, 4);
            System.Array.Copy(LogoArt.Compose(LogoBox("Icon preview", card, new Vector2(0.5f, 0.5f), new Vector2(245f, 332f), 101f), 101f), companyIconPreview, 4);
            ModalLabel("companyHudCaption", new Vector2(-245f, 262f), new Vector2(165f, 38f), 20, Road, card);
            ModalLabel("companyIconCaption", new Vector2(245f, 262f), new Vector2(165f, 38f), 20, Road, card);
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
            companyInput.onValueChanged.AddListener(_ => RefreshCompanyUi());
            ModalLabel("companyPreview", new Vector2(0f, 68f), new Vector2(680f, 36f), 22, Navy, card);

            for (int i = 0; i < 4; i++)
            {
                int tab = i;
                MakeButton("companyTab" + i, "", new Vector2(-255f + i * 170f, 14f), new Vector2(156f, 58f),
                    () => { companyAdvanced = tab != 3; companyTab = tab; RefreshCompanyUi(); }, false, Navy, false, card);
            }
            for (int i = 0; i < LogoArt.ShapeCount; i++)
            {
                int choice = i;
                Button shapeButton = MakeButton("logoShape" + i, "", new Vector2(-275f + (i % 6) * 110f, -83f - (i / 6) * 99f), new Vector2(88f, 88f), () => { draftLogoShape = choice; RefreshAll(); }, false, Color.white, false, card);
                logoShapeIcons[i] = LogoChoiceImage(shapeButton.transform, "Shape", null, Vector2.zero, new Vector2(54f, 54f), LogoColors[0]);
                logoShapeRings[i] = LogoSelectRing(shapeButton.transform, 2, 90f);
            }

            for (int i = 0; i < LogoColors.Length; i++)
            {
                int choice = i;
                // Two rows of five round two-tone swatches.
                Button swatch = MakeButton("logoColor" + i, "", new Vector2(-220f + (i % 5) * 110f, -86f - (i / 5) * 100f), new Vector2(78f, 78f), () => { if (companyAccentMode) draftLogoAccent = choice + 1; else draftLogoColor = choice; RefreshAll(); }, false, LogoArt.EdgeColor(i), false, card);
                Image swatchImage = swatch.GetComponent<Image>();
                swatchImage.sprite = LogoArt.Base(0);
                swatchImage.type = Image.Type.Simple;
                LogoChoiceImage(swatch.transform, "Face", LogoArt.Face(0), Vector2.zero, new Vector2(56f, 56f), LogoColors[i]);
                logoColorRings[i] = LogoSelectRing(swatch.transform, 0, 70f);
            }

            for (int i = 0; i < LogoArt.EmblemCount; i++)
            {
                int choice = i;
                Button iconButton = MakeButton("logoIcon" + i, "", new Vector2(-275f + (i % 6) * 110f, -72f - (i / 6) * 92f), new Vector2(88f, 84f), () => { draftLogoIcon = choice; RefreshAll(); }, false, Navy, false, card);
                LogoChoiceImage(iconButton.transform, "Icon", null, Vector2.zero, new Vector2(44f, 44f), Color.white);
                logoIconRings[i] = LogoSelectRing(iconButton.transform, 2, 80f);
            }

            for (int i = 0; i < CompanyTemplates.GetLength(0); i++)
            {
                int preset = i;
                string key = "companyPreset" + i;
                Button choice = MakeButton(key, "", new Vector2(-255f + (i % 4) * 170f, -102f - (i / 4) * 144f),
                    new Vector2(150f, 132f), () => ChooseCompanyTemplate(preset), false, Cream, false, card);
                companyPresetArt[i] = LogoArt.Compose(LogoBox("Template preview", choice.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), 75f), 75f);
                labels[key].color = Navy;
                labels[key].resizeTextMinSize = 20;
                labels[key].resizeTextMaxSize = 24;
                labels[key].rectTransform.offsetMax = new Vector2(-10f, -91f);
                labels[key].rectTransform.offsetMin = new Vector2(10f, 7f);
            }
            MakeButton("companyAdvanced", "", new Vector2(0f, 14f), new Vector2(404f, 55f), () =>
            {
                companyAdvanced = true;
                companyTab = 0;
                RefreshCompanyUi();
            }, false, Navy, false, card);
            MakeButton("companyAccent", "", new Vector2(-156f, -305f), new Vector2(285f, 65f),
                () => { companyAccentMode = !companyAccentMode; RefreshCompanyUi(); }, false, Navy, false, card);
            MakeButton("companyAccentReset", "", new Vector2(156f, -305f), new Vector2(285f, 65f),
                () => { draftLogoAccent = 0; RefreshCompanyUi(); }, false, Teal, false, card);
            MakeButton("companyRandom", "", new Vector2(0f, -338f), new Vector2(330f, 65f), () =>
            {
                draftLogoShape = UnityEngine.Random.Range(0, LogoArt.ShapeCount);
                draftLogoColor = UnityEngine.Random.Range(0, LogoColors.Length);
                draftLogoIcon = UnityEngine.Random.Range(0, LogoArt.EmblemCount);
                RefreshCompanyUi();
            }, false, Navy, false, card);
            MakeButton("companyDone", "", new Vector2(0f, -479f), new Vector2(570f, 66f), CloseCompanyPanel, false, Teal, false, card);
            MakeButton("companyCancel", "", new Vector2(-235f, -479f), new Vector2(230f, 66f), CancelCompanyPanel, false, Coral, false, card);
        }

        private bool CheckCompanyLogo()
        {
            int oldShape = draftLogoShape, oldIcon = draftLogoIcon, oldAccent = draftLogoAccent;
            draftLogoShape = LogoArt.ShapeCount - 1;
            draftLogoIcon = LogoArt.EmblemCount - 1;
            draftLogoAccent = 6;
            RefreshCompanyUi();
            Texture2D texture = LogoArt.RenderToTexture(draftLogoShape, draftLogoColor, draftLogoIcon, 96, draftLogoAccent);
            bool painted = texture != null && companyLogoParts[3].sprite == LogoArt.Emblem(draftLogoIcon);
            bool visible = buttons["logoIcon" + draftLogoIcon].gameObject.activeInHierarchy;
            save.diamonds = 20;
            int before = save.diamonds;
            string rememberedName = "Repair Town";
            companyInput.SetTextWithoutNotify(rememberedName);
            companyWasSet = true;
            save.companyName = rememberedName;
            bool costsTen = CompanyChangeCost() == RelogoDiamonds;
            CloseCompanyPanel();
            bool charged = save.diamonds == before - RelogoDiamonds && save.logoIcon == LogoArt.EmblemCount - 1;
            Destroy(texture);
            OpenCompanyPanel();
            draftLogoShape = oldShape;
            draftLogoIcon = oldIcon;
            draftLogoAccent = oldAccent;
            companyAdvanced = true;
            companyTab = 2;
            RefreshCompanyUi();
            bool passed = painted && visible && costsTen && charged;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity company logo test: preview=" + painted + " visible=" + visible + " cost=" + costsTen + " charged=" + charged);
            return passed;
        }

        private void OpenCompanyPanel()
        {
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            companyInput.SetTextWithoutNotify(save.companyName);
            draftLogoShape = save.logoShape;
            draftLogoColor = save.logoColor;
            draftLogoIcon = save.logoIcon;
            draftLogoAccent = save.logoAccent;
            companyAccentMode = false;
            companyAdvanced = false;
            companyWasSet = !string.IsNullOrEmpty(save.companyName);
            companyTab = 3;
            companyWizardStep = companyWasSet ? 1 : 0;
            companyPanel.SetActive(true);
            RefreshAll();
        }

        private System.Collections.IEnumerator RunMenuTest()
        {
            string folder = System.IO.Path.Combine(System.Environment.CurrentDirectory, "Artifacts", "Screenshots", "v37-menus");
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;

            OpenCompanyPanel();
            companyWizardStep = 1;
            RefreshCompanyUi();
            int presets = 0;
            for (int i = 0; i < CompanyTemplates.GetLength(0); i++)
                if (buttons["companyPreset" + i].gameObject.activeInHierarchy) presets++;
            bool logo = presets == 8 && !buttons["companyTab0"].gameObject.activeInHierarchy
                && buttons["companyAdvanced"].gameObject.activeInHierarchy && !buttons["logoShape0"].gameObject.activeInHierarchy;
            buttons["companyPreset5"].onClick.Invoke();
            logo &= draftLogoIcon == CompanyTemplates[5, 2] && draftLogoShape == CompanyTemplates[5, 0];
            yield return new WaitForEndOfFrame();
            bool frames = CaptureFrame(System.IO.Path.Combine(folder, "logo-templates.png"));
            buttons["companyAdvanced"].onClick.Invoke();
            logo &= buttons["companyTab0"].gameObject.activeInHierarchy && buttons["logoShape0"].gameObject.activeInHierarchy
                && !buttons["companyPreset0"].gameObject.activeInHierarchy;
            yield return new WaitForEndOfFrame();
            frames &= CaptureFrame(System.IO.Path.Combine(folder, "logo-customize.png"));
            buttons["companyTab3"].onClick.Invoke();
            logo &= buttons["companyPreset0"].gameObject.activeInHierarchy && !buttons["companyTab0"].gameObject.activeInHierarchy;
            companyPanel.SetActive(false);

            GameObject[] panels = { settingsPanel, workerPanel, shopPanel != null ? shopPanel : storePanel };
            string[] names = { "settings", "workers", "store" };
            bool columns = true;
            for (int i = 0; i < panels.Length; i++)
            {
                if (i == 0) ToggleSettings();
                else if (i == 1) OpenWorkers();
                else if (shopPanel != null) OpenShopPanel();
                else OpenStore();
                yield return new WaitForSecondsRealtime(0.40f);
                yield return new WaitForEndOfFrame();
                columns &= panels[i].activeInHierarchy && WidestButtonRow(panels[i]) <= 8;
                frames &= CaptureFrame(System.IO.Path.Combine(folder, names[i] + ".png"));
                panels[i].SetActive(false);
            }
            bool pass = logo && columns && frames && Screen.height > Screen.width;
            Debug.Log((pass ? "PASS" : "FAIL") + " menu-test: presets=" + presets + " logo=" + logo
                + " rows=" + columns + " frames=" + frames);
            Application.Quit(pass ? 0 : 1);
        }

        private static int WidestButtonRow(GameObject panel)
        {
            Button[] visible = panel.GetComponentsInChildren<Button>();
            int max = 0;
            foreach (Button button in visible)
            {
                float y = button.transform.position.y;
                int row = 0;
                foreach (Button other in visible)
                    if (Mathf.Abs(other.transform.position.y - y) < 0.02f) row++;
                max = Mathf.Max(max, row);
            }
            return max;
        }

        private int CompanyChangeCost()
        {
            if (!companyWasSet) return 0;
            bool renamed = SanitizeName(companyInput.text) != save.companyName;
            bool relogo = draftLogoShape != save.logoShape || draftLogoColor != save.logoColor || draftLogoIcon != save.logoIcon || draftLogoAccent != save.logoAccent;
            return (renamed ? RenameDiamonds : 0) + (relogo ? RelogoDiamonds : 0);
        }

        private void CloseCompanyPanel()
        {
            if (!companyWasSet && companyWizardStep < 2)
            {
                companyWizardStep++;
                RefreshCompanyUi();
                return;
            }
            int cost = CompanyChangeCost();
            if (cost > save.diamonds)
            {
                Notice(T("notEnoughDiamonds"));
                if (PurchaseService.Ready) { companyPanel.SetActive(false); OpenStore(); }
                return;
            }
            save.diamonds -= cost;
            string name = SanitizeName(companyInput.text);
            if (string.IsNullOrEmpty(name)) name = save.language == "tr" ? "Mahalle Ustası" : "Town Workshop";
            save.companyName = name;
            save.logoShape = draftLogoShape;
            save.logoColor = draftLogoColor;
            save.logoIcon = draftLogoIcon;
            save.logoAccent = draftLogoAccent;
            ApplyCompanyIdentity();
            RefreshAdSurfaces(true);
            companyPanel.SetActive(false);
            if (!companyWasSet) Celebrate();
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
            LogoArt.Paint(hudLogoParts, save.logoShape, save.logoColor, save.logoIcon, save.logoAccent);
            placedLogos.RemoveAll(parts => parts[0] == null);
            foreach (Image[] parts in placedLogos) LogoArt.Paint(parts, save.logoShape, save.logoColor, save.logoIcon, save.logoAccent);
            if (workerNameInput != null && !workerNameInput.isFocused && workerPanel.activeSelf)
                workerNameInput.text = WorkerName(selectedShop, selectedWorker);
            if (!companyPanel.activeSelf) return;
            LogoArt.Paint(companyLogoParts, draftLogoShape, draftLogoColor, draftLogoIcon, draftLogoAccent);
            LogoArt.Paint(companyHudPreview, draftLogoShape, draftLogoColor, draftLogoIcon, draftLogoAccent);
            LogoArt.Paint(companyIconPreview, draftLogoShape, draftLogoColor, draftLogoIcon, draftLogoAccent);
            bool tr = save.language == "tr";
            bool choosing = companyWizardStep == 1;
            bool advanced = choosing && companyAdvanced;
            bool templates = choosing && !companyAdvanced;
            bool nameStep = companyWasSet || companyWizardStep == 0;
            companyInput.gameObject.SetActive(nameStep);
            labels["companyNameLabel"].gameObject.SetActive(nameStep);
            labels["companyHudCaption"].text = tr ? "Üst çubuk" : "HUD badge";
            labels["companyIconCaption"].text = tr ? "Uygulama ikonu" : "App icon";
            labels["companyAdvanced"].text = tr ? "Özelleştir" : "Customize";
            buttons["companyAdvanced"].gameObject.SetActive(templates);
            string[] tabs = tr ? new[] { "Şekil", "Renk", "Amblem", "Şablonlar" } : new[] { "Shape", "Color", "Emblem", "Templates" };
            for (int i = 0; i < tabs.Length; i++)
            {
                labels["companyTab" + i].text = tabs[i];
                buttons["companyTab" + i].gameObject.SetActive(advanced);
                buttons["companyTab" + i].GetComponent<Image>().color = companyTab == i ? Teal : Navy;
            }
            string[] names = tr ? new[] { "Usta", "Sanayi", "Mahalle", "Fırtına", "Yıldız", "Atölye", "Cep", "Ekran" }
                : new[] { "Craft", "Works", "Home", "Storm", "Star", "Bench", "Pocket", "Signal" };
            for (int i = 0; i < names.Length; i++)
            {
                string key = "companyPreset" + i;
                labels[key].text = names[i];
                Button choice = buttons[key];
                choice.gameObject.SetActive(templates);
                if (templates)
                {
                    int shape = CompanyTemplates[i, 0], color = CompanyTemplates[i, 1], icon = CompanyTemplates[i, 2];
                    LogoArt.Paint(companyPresetArt[i], shape, color, icon, 0);
                    choice.image.color = shape == draftLogoShape && color == draftLogoColor && icon == draftLogoIcon && draftLogoAccent == 0
                        ? new Color(0.72f, 0.89f, 0.83f) : Color.white;
                }
            }
            labels["companyAccent"].text = companyAccentMode ? (tr ? "Amblem rengi" : "Emblem color") : (tr ? "Zemin rengi" : "Badge color");
            labels["companyAccentReset"].text = tr ? "Beyaz amblem" : "White emblem";
            buttons["companyAccent"].gameObject.SetActive(advanced && companyTab == 1);
            buttons["companyAccentReset"].gameObject.SetActive(advanced && companyTab == 1);
            labels["companyRandom"].text = tr ? "Rastgele logo" : "Random logo";
            buttons["companyRandom"].gameObject.SetActive(advanced && companyTab == 0);
            labels["companyTitle"].text = T("companyTitle");
            if (labels.ContainsKey("companyLanguage")) labels["companyLanguage"].text = save.language == "tr" ? "TR | en" : "tr | EN";
            labels["companyNameLabel"].text = T("companyNameLabel");
            string draftName = SanitizeName(companyInput.text);
            labels["companyPreview"].text = choosing && string.IsNullOrEmpty(draftName)
                ? (tr ? "Şirketinin tabelasında görünecek logoyu seç" : "Choose the logo for your workshop signs")
                : string.IsNullOrEmpty(draftName) ? T("companyEmptyHint") : draftName + " · " + T(shops[0].titleKey);
            CultureInfo culture = save.language == "tr" ? TurkishCulture : CultureInfo.InvariantCulture;
            labels["companyRibbonName"].text = string.IsNullOrEmpty(draftName) ? LT("companyRibbonEmpty") : draftName.ToUpper(culture);
            companyRibbon.color = LogoArt.EdgeColor(draftLogoColor);
            int cost = companyPanel.activeSelf ? CompanyChangeCost() : 0;
            labels["companyDone"].text = cost > 0 ? T("companySaveFor") + " " + DiamondCount(cost) : companyWasSet ? T("companySave") : companyWizardStep < 2 ? (tr ? "İleri" : "Next") : T("companyDone");
            labels["companyCancel"].text = T("companyCancel");
            buttons["companyCancel"].gameObject.SetActive(companyWasSet);
            // With Cancel shown, Done moves right to share the bottom row.
            RectTransform done = buttons["companyDone"].GetComponent<RectTransform>();
            done.anchoredPosition = new Vector2(companyWasSet ? 115f : 0f, -479f);
            done.sizeDelta = new Vector2(companyWasSet ? 440f : 570f, 66f);
            for (int i = 0; i < logoShapeRings.Length; i++)
            {
                bool show = advanced && companyTab == 0;
                buttons["logoShape" + i].gameObject.SetActive(show);
                if (show && logoShapeIcons[i].sprite == null) logoShapeIcons[i].sprite = LogoArt.Base(i);
                logoShapeRings[i].SetActive(draftLogoShape == i);
                logoShapeIcons[i].color = LogoArt.MainColor(draftLogoColor);
            }
            for (int i = 0; i < logoColorRings.Length; i++)
            {
                buttons["logoColor" + i].gameObject.SetActive(advanced && companyTab == 1);
                logoColorRings[i].SetActive(companyAccentMode ? draftLogoAccent == i + 1 : draftLogoColor == i);
            }
            for (int i = 0; i < logoIconRings.Length; i++)
            {
                bool show = advanced && companyTab == 2;
                Button option = buttons["logoIcon" + i];
                option.gameObject.SetActive(show);
                Image icon = option.transform.Find("Icon").GetComponent<Image>();
                if (show && icon.sprite == null) icon.sprite = LogoArt.Emblem(i);
                logoIconRings[i].SetActive(draftLogoIcon == i);
                buttons["logoIcon" + i].GetComponent<Image>().color = draftLogoIcon == i ? Teal : Navy;
            }
        }
    }
}
