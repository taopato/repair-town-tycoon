using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // v20 look: a dark navy bottom bar, larger text everywhere, a sectioned settings screen, a city overview whose
    // rows take you to the store instead of buying at once, a small card for each second-hand store, and the
    // manager row in the workshop upgrades.
    public sealed partial class RepairTownGame
    {
        private static readonly Color BarNavy = new Color(0.11f, 0.20f, 0.29f);
        private static readonly Color BarNavyLight = new Color(0.17f, 0.29f, 0.40f);
        private GameObject resalePanel;
        private bool settingsRestyled;
        private int resalePanelStore = -1;

        private bool ResalePanelOpen() { return resalePanel != null && resalePanel.activeSelf; }

        // Last start-up step: new colours and layouts, then larger text over everything already built.
        private void RestyleV20()
        {
            RestyleCityPanel();
            if (UsePortraitLayout) RestyleBottomBar();
            RestyleSettings();
            EnlargeSmallText();
            ExtendSettings();
            BuildSupportPanel();
            SoftenWindows();
            FitWindowsToScreen();
        }

        // A window taller than the screen is scaled down to fit (with a 40-unit margin).
        private void FitWindowsToScreen()
        {
            Canvas.ForceUpdateCanvases();
            float height = safeRoot.rect.height;
            if (height <= 0f) return;
            foreach (Transform backdrop in safeRoot)
            {
                RectTransform full = backdrop as RectTransform;
                if (full == null || full.anchorMin != Vector2.zero || full.anchorMax != Vector2.one || backdrop.childCount == 0) continue;
                RectTransform card = backdrop.GetChild(0) as RectTransform;
                if (card == null || card.anchorMin != card.anchorMax) continue;
                float tall = card.sizeDelta.y * card.localScale.y;
                if (tall + 40f > height) card.localScale = Vector3.one * card.localScale.y * (height - 40f) / tall;
            }
        }

        // Every large card gets a soft drop shadow and a thin warm edge, so windows float above the town.
        private void SoftenWindows()
        {
            Sprite rounded = RoundedUiSprite();
            foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
            {
                if (image == null || image.sprite != rounded) continue;
                Vector2 size = image.rectTransform.rect.size;
                if (size.x < 560f || size.y < 360f || image.GetComponent<Outline>() != null) continue;
                if (image.rectTransform.anchorMin != image.rectTransform.anchorMax) continue; // full-screen backdrops
                Shadow shadow = image.GetComponent<Shadow>();
                if (shadow == null) shadow = image.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.06f, 0.10f, 0.30f);
                shadow.effectDistance = new Vector2(0f, -12f);
                Outline edge = image.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0.78f, 0.68f, 0.50f, 0.55f);
                edge.effectDistance = new Vector2(2f, -2f);
            }
        }

        // ---------- bottom bar ----------

        private void RestyleBottomBar()
        {
            Transform trayTransform = safeRoot.Find("Mobile navigation tray");
            if (trayTransform == null) return;
            Image tray = trayTransform.GetComponent<Image>();
            tray.color = BarNavy;
            // A lighter line along the top edge of the tray.
            RectTransform edge = UiPart("Tray edge", trayTransform, Vector2.zero, Vector2.zero, null, BarNavyLight);
            edge.anchorMin = new Vector2(0f, 1f);
            edge.anchorMax = new Vector2(1f, 1f);
            edge.pivot = new Vector2(0.5f, 1f);
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = new Vector2(0f, 4f);
            foreach (string key in new[] { "mobileMap", "mobileGoals", "mobileShop", "mobileRewards" })
            {
                if (!labels.ContainsKey(key)) continue;
                Text caption = labels[key];
                caption.color = new Color(0.97f, 0.93f, 0.82f);
                caption.fontSize = 23;
                caption.resizeTextMaxSize = 23;
                caption.rectTransform.sizeDelta = new Vector2(170f, 32f);
            }
            if (labels.ContainsKey("mobileManage")) { labels["mobileManage"].fontSize = 22; labels["mobileManage"].resizeTextMaxSize = 22; }
            // The shop card above the bar: warm cream with a coloured edge instead of plain white.
            if (mobileStatusPill != null)
            {
                Image card = mobileStatusPill.GetComponent<Image>();
                card.color = new Color(0.99f, 0.96f, 0.88f, 0.98f);
                RectTransform stripe = UiPart("Status stripe", mobileStatusPill.transform, Vector2.zero, Vector2.zero, RoundedUiSprite(), Teal);
                stripe.GetComponent<Image>().type = Image.Type.Sliced;
                stripe.anchorMin = new Vector2(0f, 0f);
                stripe.anchorMax = new Vector2(0f, 1f);
                stripe.pivot = new Vector2(0f, 0.5f);
                stripe.anchoredPosition = new Vector2(0f, 0f);
                stripe.sizeDelta = new Vector2(10f, -12f);
                stripe.SetAsFirstSibling();
            }
            if (labels.ContainsKey("selected")) { labels["selected"].fontSize = Math.Max(labels["selected"].fontSize, 30); labels["selected"].resizeTextMaxSize = labels["selected"].fontSize; }
            if (labels.ContainsKey("stats")) { labels["stats"].fontSize = 23; labels["stats"].resizeTextMaxSize = 23; labels["stats"].color = new Color(0.25f, 0.33f, 0.38f); }
        }

        // ---------- text size ----------

        // Small UI text was hard to read on a phone: every caption under 26 grows, best-fit still shrinks it where
        // there is no room. Run once after every panel is built.
        private void EnlargeSmallText()
        {
            foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
            {
                if (text == null || text.font == symbolFont) continue;
                int size = text.fontSize;
                if (size >= 26) continue;
                int bigger = size <= 18 ? size + 5 : size <= 22 ? size + 4 : size + 3;
                text.fontSize = bigger;
                if (text.resizeTextForBestFit)
                {
                    text.resizeTextMaxSize = Math.Max(text.resizeTextMaxSize, bigger);
                    text.resizeTextMinSize = Math.Min(Math.Max(text.resizeTextMinSize, 19), bigger);
                }
            }
        }

        // ---------- settings ----------

        private void RestyleSettings()
        {
            Transform card = settingsPanel.transform.GetChild(0);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(800f, 1180f);
            cardRect.anchoredPosition = new Vector2(0f, 40f);
            Transform header = card.Find("Settings header");
            if (header != null)
            {
                RectTransform h = header.GetComponent<RectTransform>();
                h.anchoredPosition = new Vector2(0f, 520f);
                h.sizeDelta = new Vector2(770f, 118f);
                header.GetComponent<Image>().sprite = RibbonSprite();
                header.GetComponent<Image>().color = new Color(0.22f, 0.42f, 0.60f);
            }
            // Card top is at +590: header 463..581, then five sections, close button at the bottom.
            Transform mascot = card.Find("Repair Town mascot");
            if (mascot != null) mascot.GetComponent<RectTransform>().anchoredPosition = new Vector2(-312f, 522f);
            Move("settingsTitle", new Vector2(40f, 542f), new Vector2(560f, 56f));
            Move("settingsHint", new Vector2(40f, 496f), new Vector2(560f, 40f));

            SettingsSection(card, "settingsSectionProfile", 330f, 240f);
            Move("cityNameLabel", new Vector2(-190f, 422f), new Vector2(330f, 34f));
            Move("nicknameLabel", new Vector2(190f, 422f), new Vector2(330f, 34f));
            if (cityInput != null) PlaceInput(cityInput.GetComponent<RectTransform>(), new Vector2(-190f, 370f));
            if (nicknameInput != null) PlaceInput(nicknameInput.GetComponent<RectTransform>(), new Vector2(190f, 370f));
            labels["cityNameLabel"].alignment = labels["nicknameLabel"].alignment = TextAnchor.MiddleLeft;
            MoveButton("settingsProfile", new Vector2(0f, 270f), new Vector2(720f, 72f));

            SettingsSection(card, "settingsSectionLanguage", 140f, 110f);
            Move("settingsLanguageLabel", new Vector2(-250f, 140f), new Vector2(210f, 40f));
            labels["settingsLanguageLabel"].alignment = TextAnchor.MiddleLeft;
            // Both buttons stay inside the 760-wide section (English used to stick out of the right edge).
            MoveButton("settingsTurkish", new Vector2(12f, 140f), new Vector2(214f, 66f));
            MoveButton("settingsEnglish", new Vector2(246f, 140f), new Vector2(214f, 66f));

            bool haptics = Haptics.Supported || Application.isEditor;
            SettingsSection(card, "settingsSectionSound", -25f, 190f);
            MoveButton("settingsSound", new Vector2(haptics ? -180f : 0f, 34f), new Vector2(haptics ? 340f : 720f, 60f));
            MoveButton("settingsHaptics", new Vector2(180f, 34f), new Vector2(340f, 60f));
            foreach (string key in new[] { "musicVolume", "effectsVolume" })
            {
                float x = key == "musicVolume" ? -180f : 180f;
                Move(key, new Vector2(x, -23f), new Vector2(300f, 32f));
                Transform slider = card.Find(key + " slider");
                if (slider != null) ((RectTransform)slider).anchoredPosition = new Vector2(x, -76f);
            }

            SettingsSection(card, "settingsSectionGame", -230f, 190f);
            MoveButton("settingsDay", new Vector2(0f, -183f), new Vector2(720f, 76f));
            MoveButton("settingsPhoto", new Vector2(0f, -275f), new Vector2(720f, 76f));

            SettingsSection(card, "settingsSectionAccount", -390f, 100f);
            MoveButton("settingsPrivacy", new Vector2(0f, -390f), new Vector2(720f, 76f));
            MoveButton("settingsTutorial", new Vector2(-185f, -500f), new Vector2(344f, 78f));
            MoveButton("settingsClose", new Vector2(185f, -500f), new Vector2(344f, 78f));
            settingsRestyled = true;
            foreach (string key in new[] { "settingsProfile", "settingsSound", "settingsHaptics", "settingsDay", "settingsPhoto", "settingsPrivacy" })
            {
                labels[key].fontSize = 28;
                labels[key].resizeTextMaxSize = 28;
                buttons[key].transform.SetAsLastSibling();
            }
            buttons["settingsTutorial"].transform.SetAsLastSibling();
            buttons["settingsClose"].transform.SetAsLastSibling();
        }

        private void SettingsSection(Transform card, string key, float y, float height)
        {
            GameObject section = new GameObject(key, typeof(RectTransform), typeof(Image));
            section.transform.SetParent(card, false);
            RectTransform rect = section.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(750f, height);
            Image image = section.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 0.99f, 0.96f, 0.9f);
            image.raycastTarget = false;
            section.transform.SetSiblingIndex(1);
        }

        private void Move(string key, Vector2 position, Vector2 size)
        {
            if (!labels.ContainsKey(key)) return;
            RectTransform rect = labels[key].rectTransform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void MoveButton(string key, Vector2 position, Vector2 size)
        {
            if (!buttons.ContainsKey(key)) return;
            RectTransform rect = buttons[key].GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void PlaceInput(RectTransform input, Vector2 position)
        {
            input.anchoredPosition = position;
            input.sizeDelta = new Vector2(340f, 64f);
        }

        // ---------- workshop upgrades: manager row ----------

        private void AddManagerRow()
        {
            RectTransform card = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            const float extra = 92f;
            card.sizeDelta += new Vector2(0f, extra);
            foreach (RectTransform child in card)
                child.anchoredPosition += new Vector2(0f, extra * 0.5f);
            float lowest = buttons["night"].GetComponent<RectTransform>().anchoredPosition.y;
            MakeButton("manager", "", new Vector2(0f, lowest - 90f), new Vector2(680f, 82f), HireManager, false, new Color(0.20f, 0.55f, 0.40f), false, card);
            StyleUpgradeRow("manager", 8, new Color(0.20f, 0.55f, 0.40f));
            if (labels.ContainsKey("upgradeHint"))
                labels["upgradeHint"].rectTransform.anchoredPosition = new Vector2(0f, lowest - 168f);
        }

        private void RefreshManagerRow()
        {
            if (!buttons.ContainsKey("manager")) return;
            bool workshop = selectedResaleStore < 0 && selectedShop >= 0 && selectedShop < shops.Length;
            if (buttons["manager"].gameObject.activeSelf != workshop) buttons["manager"].gameObject.SetActive(workshop);
            if (!workshop) return;
            EnsureTillArrays();
            bool hired = save.managers[selectedShop];
            long price = RegisterRules.ManagerPrice(selectedShop, save.cityIndex);
            bool tr = save.language == "tr";
            labels["manager"].text = hired
                ? VT("managerOn") + "\n" + (tr ? "Kasayı otomatik toplar" : "Collects the till automatically")
                : VT("manager") + "  " + price.ToString("N0") + " " + (tr ? "altın" : "gold") +
                  "\n" + (tr ? "Kasayı toplar, çevrimdışıyken kazandırır" : "Collects coins, earns while away");
            buttons["manager"].interactable = !hired && shops[selectedShop].state.unlocked && save.coins >= price;
        }

        // ---------- city overview and second-hand store card ----------

        private void RestyleCityPanel()
        {
            foreach (string key in new[] { "cityStoreOneUpgrade", "cityStoreTwoUpgrade" })
            {
                int store = key == "cityStoreOneUpgrade" ? 0 : 1;
                Button row = buttons[key];
                row.onClick.RemoveAllListeners();
                row.onClick.AddListener(() => GoToResaleStore(store));
            }
            // Two-line row buttons: shrink to the row instead of spilling over its edges.
            foreach (string key in new[] { "cityStoreOneUpgrade", "cityStoreTwoUpgrade", "cityFinal" })
            {
                if (!labels.ContainsKey(key)) continue;
                labels[key].resizeTextMaxSize = Math.Min(labels[key].fontSize, 24);
                labels[key].resizeTextMinSize = 16;
                labels[key].resizeTextForBestFit = true;
                labels[key].verticalOverflow = VerticalWrapMode.Truncate;
                labels[key].lineSpacing = 0.9f;
            }
            foreach (string key in new[] { "cityStoreOne", "cityStoreTwo", "cityFinalHint", "nextCity", "cityRequirements" })
            {
                if (!labels.ContainsKey(key)) continue;
                labels[key].fontSize = Math.Max(labels[key].fontSize, 26);
                labels[key].resizeTextMaxSize = labels[key].fontSize;
                labels[key].color = Navy;
            }
            // Coloured section cards instead of plain white boxes.
            Transform card = cityPanel.transform.GetChild(0);
            Color[] tints = { new Color(0.86f, 0.95f, 0.93f), new Color(0.99f, 0.90f, 0.86f), new Color(0.99f, 0.94f, 0.80f) };
            int n = 0;
            foreach (Transform child in card)
            {
                if (child.name != "Modal section") continue;
                child.GetComponent<Image>().color = tints[Mathf.Min(n, tints.Length - 1)];
                n++;
            }
        }

        // From the city overview: close it, glide to the store and show its own card; nothing is bought yet.
        private void GoToResaleStore(int store)
        {
            cityPanel.SetActive(false);
            FocusResaleStore(store);
            cameraController.ZoomToShop(ResaleCenter(store));
            OpenResalePanel(store);
        }

        private void BuildResalePanel()
        {
            resalePanel = ModalCard("Resale store", new Vector2(800f, 560f), out Transform card);
            // The card sits low so the store stays visible above it.
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.pivot = new Vector2(0.5f, 0f);
            cardRect.anchoredPosition = new Vector2(0f, 40f);
            resalePanel.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.13f, 0.30f);
            AddModalHeader(card, new Vector2(0f, 226f), new Vector2(760f, 86f));
            StyleRibbonHeader(card, Teal);
            ModalLabel("resaleTitle", new Vector2(-30f, 226f), new Vector2(600f, 56f), 34, Color.white, card);
            MakeButton("resaleX", "×", new Vector2(330f, 226f), new Vector2(64f, 56f), CloseResalePanel, false, Coral, false, card);
            ModalLabel("resaleIncome", new Vector2(0f, 150f), new Vector2(720f, 44f), 28, Navy, card);
            string[] parts = { "resaleShelves", "resaleStorage", "resaleSales" };
            for (int i = 0; i < parts.Length; i++)
            {
                ModalLabel(parts[i], new Vector2(-240f + i * 240f, 82f), new Vector2(230f, 70f), 24, Navy, card);
                RectTransform chip = UiPart("Resale chip", card, new Vector2(-240f + i * 240f, 82f), new Vector2(226f, 74f), RoundedUiSprite(), new Color(1f, 0.99f, 0.95f));
                chip.GetComponent<Image>().type = Image.Type.Sliced;
                chip.SetSiblingIndex(1);
            }
            MakeButton("resaleUpgrade", "", new Vector2(0f, -40f), new Vector2(720f, 92f), () => { if (resalePanelStore >= 0) UpgradeResaleStore(resalePanelStore); }, false, Teal, false, card);
            StyleUpgradeRow("resaleUpgrade", 7, Teal);
            ModalLabel("resaleHint", new Vector2(0f, -109f), new Vector2(720f, 40f), 22, new Color(0.30f, 0.36f, 0.42f), card);
            MakeButton("resaleClose", "", new Vector2(0f, -170f), new Vector2(560f, 76f), CloseResalePanel, false, Navy, false, card);
            resalePanel.SetActive(false);
        }

        private void OpenResalePanel(int store)
        {
            if (resalePanel == null) { cityPanel.SetActive(true); RefreshAll(); return; }
            resalePanelStore = store;
            resalePanel.SetActive(true);
            resalePanel.transform.SetAsLastSibling();
            RefreshResalePanel();
        }

        private void CloseResalePanel()
        {
            resalePanel.SetActive(false);
            RefreshAll();
        }

        private void RefreshResalePanel()
        {
            if (resalePanel == null || !resalePanel.activeSelf || resalePanelStore < 0) return;
            bool tr = save.language == "tr";
            ResaleStoreSave store = resalePanelStore == 0 ? save.city.electronics : save.city.furnishings;
            labels["resaleTitle"].text = T(resalePanelStore == 0 ? "electronicsStore" : "furnishingsStore").ToUpper(tr ? new System.Globalization.CultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture);
            labels["resaleIncome"].text = store.unlocked
                ? (tr ? "Gelir: +" : "Income: +") + CityRules.Compact(ResaleIncomeScaled(resalePanelStore)) + (tr ? " / 20 sn" : " / 20 s")
                : (tr ? "Henüz açılmadı" : "Not open yet");
            labels["resaleHint"].text = tr ? "Atölyelerde tamir edilen eşyaları satar; her yükseltme geliri artırır."
                : "Sells the goods your workshops repair; every upgrade raises the income.";
            labels["resaleShelves"].text = (tr ? "Raflar\n" : "Shelves\n") + store.shelves + "/3";
            labels["resaleStorage"].text = (tr ? "Depo\n" : "Storage\n") + store.storage + "/3";
            labels["resaleSales"].text = (tr ? "Satış\n" : "Sales\n") + store.sales + "/3";
            labels["resaleUpgrade"].text = ResaleUpgradeLabel(store, resalePanelStore);
            bool maxed = store.unlocked && store.shelves >= 3 && store.storage >= 3 && store.sales >= 3;
            buttons["resaleUpgrade"].interactable = !maxed && save.computers.unlocked;
            labels["resaleClose"].text = T("continue");
        }
    }
}
