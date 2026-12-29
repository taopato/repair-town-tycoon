using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RepairTown
{
    // V42 settings: separate music / sound effect switches and a "Support and data" window with restore purchases,
    // support mail, rating, the privacy policy and a two-step "delete progress on this device".
    public sealed partial class RepairTownGame
    {
        private const string AppStoreId = "6837311580";
        private const string SupportEmail = "destek@takosware.com";
        private GameObject supportPanel;
        private bool wipeConfirmArmed;
        private bool progressWiped;
        private string supportStatus;

        private bool MusicOn => save.soundEnabled && !save.musicOff;
        private bool EffectsOn => save.soundEnabled && !save.effectsOff;

        // Saves from before V42 had one sound switch; an "off" there now means both music and effects off.
        private void MigrateSoundSwitches()
        {
            if (save.soundEnabled) return;
            save.soundEnabled = true;
            save.musicOff = true;
            save.effectsOff = true;
        }

        private void ToggleMusic()
        {
            save.musicOff = !save.musicOff;
            Save(); RefreshAll();
        }

        private void ToggleEffects()
        {
            save.effectsOff = !save.effectsOff;
            if (!save.effectsOff) PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        // Runs after RestyleSettings: three switches in the sound section, two rows in the account section.
        private void ExtendSettings()
        {
            Transform card = settingsPanel.transform.GetChild(0);
            bool haptics = Haptics.Supported || Application.isEditor;
            MakeButton("settingsEffects", "", Vector2.zero, new Vector2(230f, 60f), ToggleEffects, false, new Color(0.93f, 0.55f, 0.30f), false, card);
            StyleUpgradeRow("settingsEffects", 10, new Color(0.93f, 0.55f, 0.30f));
            if (haptics)
            {
                MoveButton("settingsSound", new Vector2(-247f, 34f), new Vector2(236f, 60f));
                MoveButton("settingsEffects", new Vector2(0f, 34f), new Vector2(236f, 60f));
                MoveButton("settingsHaptics", new Vector2(247f, 34f), new Vector2(236f, 60f));
            }
            else
            {
                MoveButton("settingsSound", new Vector2(-180f, 34f), new Vector2(340f, 60f));
                MoveButton("settingsEffects", new Vector2(180f, 34f), new Vector2(340f, 60f));
            }
            foreach (string key in new[] { "settingsSound", "settingsEffects", "settingsHaptics" })
            {
                if (!labels.ContainsKey(key)) continue;
                // Three switches share the row: smaller badge offset and text so "Effects: On" fits.
                labels[key].fontSize = 24;
                labels[key].resizeTextMaxSize = 24;
                labels[key].resizeTextMinSize = 16;
                RectTransform caption = labels[key].rectTransform;
                caption.offsetMin = new Vector2(haptics ? 86f : 105f, 5f);
                caption.offsetMax = new Vector2(-10f, -5f);
                Transform badge = buttons[key].transform.Find("Upgrade icon badge");
                if (badge != null && haptics)
                {
                    RectTransform badgeRect = (RectTransform)badge;
                    badgeRect.anchoredPosition = new Vector2(14f, 0f);
                    badgeRect.sizeDelta = new Vector2(56f, 56f);
                }
                buttons[key].transform.SetAsLastSibling();
            }

            MakeButton("settingsSupport", "", Vector2.zero, new Vector2(344f, 76f), OpenSupportPanel, false, Teal, false, card);
            StyleUpgradeRow("settingsSupport", 2, Teal);
            MoveButton("settingsPrivacy", new Vector2(-185f, -390f), new Vector2(350f, 76f));
            MoveButton("settingsSupport", new Vector2(185f, -390f), new Vector2(350f, 76f));
            foreach (string key in new[] { "settingsPrivacy", "settingsSupport" })
            {
                labels[key].fontSize = 25;
                labels[key].resizeTextMaxSize = 25;
                labels[key].resizeTextMinSize = 16;
                buttons[key].transform.SetAsLastSibling();
            }

            // Game section: day cycle and photo mode share the first row, share and rate the second.
            MakeButton("settingsShare", "", Vector2.zero, new Vector2(350f, 76f), ShareGame, false, Teal, false, card);
            StyleUpgradeRow("settingsShare", 2, new Color(0.24f, 0.62f, 0.50f));
            ReplaceRowIcon("settingsShare", ShareIcon());
            MakeButton("settingsRate", "", Vector2.zero, new Vector2(350f, 76f), RateFromSupport, false, Gold, false, card);
            StyleUpgradeRow("settingsRate", 0, new Color(0.93f, 0.62f, 0.16f));
            ReplaceRowIcon("settingsRate", StarSprite());
            MoveButton("settingsDay", new Vector2(-185f, -183f), new Vector2(350f, 76f));
            MoveButton("settingsPhoto", new Vector2(185f, -183f), new Vector2(350f, 76f));
            MoveButton("settingsShare", new Vector2(-185f, -275f), new Vector2(350f, 76f));
            MoveButton("settingsRate", new Vector2(185f, -275f), new Vector2(350f, 76f));
            foreach (string key in new[] { "settingsDay", "settingsPhoto", "settingsShare", "settingsRate" })
            {
                labels[key].fontSize = 25;
                labels[key].resizeTextMaxSize = 25;
                labels[key].resizeTextMinSize = 16;
                buttons[key].transform.SetAsLastSibling();
            }
            buttons["settingsTutorial"].transform.SetAsLastSibling();
            buttons["settingsClose"].transform.SetAsLastSibling();
        }

        private void RefreshSettingsSwitches()
        {
            bool tr = save.language == "tr";
            string on = T("on"), off = T("off");
            if (labels.ContainsKey("settingsSound")) labels["settingsSound"].text = (tr ? "Müzik" : "Music") + ": " + (MusicOn ? on : off);
            if (labels.ContainsKey("settingsEffects")) labels["settingsEffects"].text = (tr ? "Efektler" : "Effects") + ": " + (EffectsOn ? on : off);
            if (labels.ContainsKey("settingsHaptics")) labels["settingsHaptics"].text = (tr ? "Titreşim" : "Haptics") + ": " + (!save.hapticsOff ? on : off);
            if (labels.ContainsKey("settingsPrivacy")) labels["settingsPrivacy"].text = tr ? "Gizlilik ve hesap" : "Privacy and account";
            if (labels.ContainsKey("settingsSupport")) labels["settingsSupport"].text = tr ? "Destek ve veriler" : "Support and data";
            if (labels.ContainsKey("settingsShare")) labels["settingsShare"].text = tr ? "Oyunu paylaş" : "Share the game";
            if (labels.ContainsKey("settingsRate")) labels["settingsRate"].text = tr ? "Oyunu değerlendir" : "Rate the game";
        }

        // ---------- support and data window ----------

        private void BuildSupportPanel()
        {
            supportPanel = ModalCard("Support and data", new Vector2(760f, 980f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 420f), new Vector2(720f, 96f));
            ModalLabel("supportTitle", new Vector2(0f, 420f), new Vector2(640f, 62f), 36, Color.white, card);
            ModalLabel("supportVersion", new Vector2(0f, 340f), new Vector2(660f, 40f), 22, Road, card);
            MakeButton("supportRestore", "", new Vector2(0f, 262f), new Vector2(660f, 74f), RestorePurchasesFromSupport, false, Gold, false, card);
            StyleUpgradeRow("supportRestore", 3, Gold);
            MakeButton("supportMail", "", new Vector2(0f, 178f), new Vector2(660f, 74f), ContactSupport, false, Teal, false, card);
            StyleUpgradeRow("supportMail", 2, Teal);
            MakeButton("supportRate", "", new Vector2(0f, 94f), new Vector2(660f, 74f), RateFromSupport, false, Coral, false, card);
            StyleUpgradeRow("supportRate", 0, Coral);
            MakeButton("supportPolicy", "", new Vector2(0f, 10f), new Vector2(660f, 74f),
                () => Application.OpenURL(MonetizationConfig.PrivacyPolicyUrl), false, Navy, false, card);
            StyleUpgradeRow("supportPolicy", 2, Navy);
            ModalLabel("supportWipeInfo", new Vector2(0f, -112f), new Vector2(660f, 120f), 23, Road, card);
            MakeButton("supportWipe", "", new Vector2(0f, -232f), new Vector2(660f, 80f), RequestProgressWipe, false, Coral, false, card);
            ModalLabel("supportStatus", new Vector2(0f, -318f), new Vector2(660f, 60f), 22, Navy, card);
            MakeButton("supportClose", "", new Vector2(0f, -410f), new Vector2(560f, 74f), CloseSupportPanel, false, Teal, false, card);
            supportPanel.AddComponent<PanelPop>();
        }

        private void OpenSupportPanel()
        {
            if (supportPanel == null) return;
            wipeConfirmArmed = false;
            supportStatus = "";
            supportPanel.SetActive(true);
            PlaySound(panelSound);
            supportPanel.transform.SetAsLastSibling();
            RefreshSupportPanel();
        }

        private void CloseSupportPanel()
        {
            if (wipeConfirmArmed) { wipeConfirmArmed = false; supportStatus = ""; RefreshSupportPanel(); return; }
            supportPanel.SetActive(false);
        }

        private void RefreshSupportPanel()
        {
            if (supportPanel == null || !supportPanel.activeSelf) return;
            bool tr = save.language == "tr";
            labels["supportTitle"].text = tr ? "Destek ve veriler" : "Support and data";
            labels["supportVersion"].text = "Repair Town " + Application.version + " · Takosware";
            labels["supportRestore"].text = tr ? "Satın alımları geri yükle" : "Restore purchases";
            labels["supportMail"].text = tr ? "Destek ekibine yaz" : "Contact support";
            labels["supportRate"].text = tr ? "Oyunu değerlendir" : "Rate the game";
            labels["supportPolicy"].text = tr ? "Gizlilik politikası" : "Privacy policy";
            labels["supportWipeInfo"].text = wipeConfirmArmed
                ? (tr ? "Emin misin? Altın, elmas, dükkânlar ve ilerleme bu cihazdan kalıcı olarak silinir. Satın aldığın paketleri \"Satın alımları geri yükle\" ile geri alabilirsin."
                    : "Are you sure? Gold, diamonds, shops and progress are permanently deleted from this device. Bought packs come back with \"Restore purchases\".")
                : (tr ? "Oyunu baştan başlatmak istersen bu cihazdaki profilini ve ilerlemeni silebilirsin."
                    : "Want a fresh start? You can delete your profile and progress on this device.");
            labels["supportWipe"].text = wipeConfirmArmed
                ? (tr ? "Evet, her şeyi sil" : "Yes, delete everything")
                : (tr ? "Bu cihazdaki ilerlemeyi sil" : "Delete progress on this device");
            labels["supportClose"].text = wipeConfirmArmed ? (tr ? "Vazgeç" : "Cancel") : (tr ? "Kapat" : "Close");
            labels["supportStatus"].text = supportStatus ?? "";
            buttons["supportWipe"].GetComponent<Image>().color = wipeConfirmArmed ? new Color(0.80f, 0.22f, 0.20f) : Coral;
        }

        private void RestorePurchasesFromSupport()
        {
            supportStatus = save.language == "tr" ? "Satın alımlar kontrol ediliyor..." : "Checking purchases...";
            RefreshSupportPanel();
            PurchaseService.Restore();
        }

        private void ContactSupport()
        {
            bool tr = save.language == "tr";
            string subject = "Repair Town " + Application.version + (tr ? " - Destek" : " - Support");
            string body = (tr ? "Sorunu kısaca anlat:\n\n\nCihaz: " : "Describe the problem:\n\n\nDevice: ") + SystemInfo.deviceModel
                + "\n" + (tr ? "Sistem: " : "System: ") + SystemInfo.operatingSystem;
            Application.OpenURL("mailto:" + SupportEmail + "?subject=" + Uri.EscapeDataString(subject) + "&body=" + Uri.EscapeDataString(body));
            supportStatus = tr ? "E-posta açılmazsa " + SupportEmail + " adresine yaz." : "If mail does not open, write to " + SupportEmail + ".";
            RefreshSupportPanel();
        }

        private void RateFromSupport()
        {
            save.ratePrompt = 2;
            MarkSaveDirty();
            OpenStoreReviewPage();
        }

        // Buttons open the store page. Apple and Google both reserve their in-app review sheet for moments the game
        // picks itself: the sheet has a quota, so a button wired to it can silently do nothing.
        private static void OpenStoreReviewPage()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Application.OpenURL("itms-apps://itunes.apple.com/app/id" + AppStoreId + "?action=write-review");
#else
            Application.OpenURL("market://details?id=" + Application.identifier);
#endif
        }

        // The game's own page: neither store lists the game publicly yet, so a store link would open an error.
        private const string ShareUrl = "https://takosware.com/repairtown/";

        private void ShareGame()
        {
            string message = (save.language == "tr"
                ? "Repair Town'da kendi tamir dükkânımı büyütüyorum. Sen de dene: "
                : "I'm growing my own repair shop in Repair Town. Give it a try: ") + ShareUrl;
#if RT_SHARE
            new NativeShare().SetSubject("Repair Town").SetText(message).Share();
#else
            GUIUtility.systemCopyBuffer = message;
#endif
        }

        private void RequestProgressWipe()
        {
            if (!wipeConfirmArmed)
            {
                wipeConfirmArmed = true;
                supportStatus = "";
                Haptics.Purchase();
                RefreshSupportPanel();
                return;
            }
            WipeLocalProgress();
        }

        // Deletes the save and its backup, then rebuilds the scene as a brand new player. Nothing is written
        // afterwards by this game object (pause/quit hooks check progressWiped).
        private void WipeLocalProgress()
        {
            progressWiped = true;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, SaveFileName);
                foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                    if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception error)
            {
                progressWiped = false;
                supportStatus = (save.language == "tr" ? "Silinemedi: " : "Could not delete: ") + error.Message;
                RefreshSupportPanel();
                return;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
