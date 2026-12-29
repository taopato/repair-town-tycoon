using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private GameObject exitPanel;

        private bool ExitPanelOpen() { return exitPanel != null && exitPanel.activeSelf; }

        // Android's back button arrives as Escape. Order: photo mode, bazaar editing, the topmost window,
        // the hourglass tray, and only on the bare town screen the "leave the game?" question.
        private void TickBackButton()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (photoMode) { ExitPhotoMode(); return; }
            if (bazaarEditing) { BackInBazaar(); return; }
            Transform window = TopmostWindow();
            if (window != null)
            {
                // A window without a close button (brand opening, first company setup) keeps the press to itself.
                Press(TopmostDismissButton(window));
                return;
            }
            if (skipTray != null && skipTray.activeSelf) { ToggleSkipTray(); return; }
            Button loose = TopmostDismissButton(null);
            if (loose != null) { Press(loose); return; }
            OpenExitPanel();
        }

        private void BackInBazaar()
        {
            foreach (string key in new[] { "bzCancel", "bzCardClose", "bzDone" })
                if (buttons.TryGetValue(key, out Button button) && button.IsActive() && button.IsInteractable()) { Press(button); return; }
        }

        private static void Press(Button button)
        {
            if (button != null) button.onClick.Invoke();
        }

        // Windows are full-screen backdrops directly under the safe area; the last active one is drawn on top.
        private Transform TopmostWindow()
        {
            for (int i = safeRoot.childCount - 1; i >= 0; i--)
            {
                RectTransform child = safeRoot.GetChild(i) as RectTransform;
                if (child == null || !child.gameObject.activeSelf || child.anchorMin != Vector2.zero || child.anchorMax != Vector2.one) continue;
                Image backdrop = child.GetComponent<Image>();
                if (backdrop != null && backdrop.raycastTarget) return child;
            }
            return null;
        }

        private Button TopmostDismissButton(Transform window)
        {
            Button top = null;
            int topDepth = -1;
            foreach (var pair in buttons)
            {
                Button button = pair.Value;
                if (!BackButtonRules.Dismisses(pair.Key)) continue;
                if (button == null || !button.IsActive() || !button.IsInteractable() || button.targetGraphic == null) continue;
                if (window != null && !button.transform.IsChildOf(window)) continue;
                int depth = button.targetGraphic.depth;
                if (depth <= topDepth) continue;
                topDepth = depth;
                top = button;
            }
            return top;
        }

        // ---------- "leave the game?" ----------

        private void BuildExitPanel()
        {
            exitPanel = ModalCard("Leave the game", new Vector2(680f, 470f), out Transform card);
            card.GetComponent<Image>().sprite = CardSprite();
            AddShadow(card.gameObject, new Vector2(0f, -12f), new Color(0.02f, 0.05f, 0.09f, 0.45f));
            AddModalHeader(card, new Vector2(0f, 177f), new Vector2(620f, 92f));
            ModalLabel("exitTitle", new Vector2(0f, 177f), new Vector2(580f, 60f), 36, Color.white, card);
            ModalLabel("exitBody", new Vector2(0f, 72f), new Vector2(580f, 84f), 26, Navy, card);
            MakeButton("exitStay", "", new Vector2(0f, -40f), new Vector2(520f, 84f), () => exitPanel.SetActive(false), false, Teal, false, card);
            MakeButton("exitLeave", "", new Vector2(0f, -145f), new Vector2(520f, 72f), LeaveGame, false, Coral, false, card);
            exitPanel.AddComponent<PanelPop>();
        }

        private void OpenExitPanel()
        {
#if UNITY_IOS && !UNITY_EDITOR
            // iPhone apps do not close themselves; Escape can only come from a hardware keyboard there.
#else
            if (exitPanel == null) return;
            bool tr = save.language == "tr";
            labels["exitTitle"].text = tr ? "Oyundan çıkılsın mı?" : "Leave the game?";
            labels["exitBody"].text = tr ? "İlerlemen kaydedilir. Dükkânların sen yokken de kazanmaya devam eder."
                : "Your progress is saved. Your shops keep earning while you are away.";
            labels["exitStay"].text = tr ? "Oyuna dön" : "Keep playing";
            labels["exitLeave"].text = tr ? "Çık" : "Leave";
            exitPanel.transform.SetAsLastSibling();
            exitPanel.SetActive(true);
            PlaySound(panelSound);
#endif
        }

        private void LeaveGame()
        {
            // OnApplicationQuit saves again and schedules the reminders; this one runs even if Android cuts the quit short.
            Save();
            Application.Quit();
        }
    }
}
