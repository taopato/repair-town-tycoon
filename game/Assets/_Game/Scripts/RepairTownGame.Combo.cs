using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private enum ComboAction { Box, Repair, Till }

        private float comboValue;
        private float comboLastAction;
        private float fireUntil;
        private GameObject comboHud;
        private Image comboFill;
        private Text comboText;
        private Renderer comboRing;
        private Vector3 comboRingScale;
        private Color comboRingColor;

        private bool FireActive { get { return Time.time < fireUntil; } }

        private void BuildComboHud(Renderer ring)
        {
            comboRing = ring;
            if (ring != null) { comboRingScale = ring.transform.localScale; comboRingColor = ring.material.color; }
            comboHud = new GameObject("Mastery fire HUD", typeof(RectTransform), typeof(Image));
            comboHud.transform.SetParent(safeRoot, false);
            RectTransform root = comboHud.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -148f);
            root.sizeDelta = new Vector2(350f, 48f);
            Image background = comboHud.GetComponent<Image>();
            background.sprite = RoundedUiSprite();
            background.type = Image.Type.Sliced;
            background.color = new Color(0.09f, 0.17f, 0.24f, 0.94f);
            background.raycastTarget = false;

            GameObject fillObject = new GameObject("Combo fill", typeof(RectTransform), typeof(Image));
            fillObject.transform.SetParent(root, false);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(8f, 7f);
            fillRect.offsetMax = new Vector2(-8f, -7f);
            comboFill = fillObject.GetComponent<Image>();
            comboFill.sprite = RoundedUiSprite();
            comboFill.type = Image.Type.Filled;
            comboFill.fillMethod = Image.FillMethod.Horizontal;
            comboFill.fillOrigin = 0;
            comboFill.color = new Color(1f, 0.63f, 0.16f);
            comboFill.raycastTarget = false;

            GameObject labelObject = new GameObject("Combo label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(root, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            comboText = labelObject.GetComponent<Text>();
            comboText.font = buttonFont != null ? buttonFont : font;
            comboText.fontSize = 23;
            comboText.alignment = TextAnchor.MiddleCenter;
            comboText.color = Color.white;
            comboText.raycastTarget = false;
            Outline outline = labelObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.13f, 0.18f, 0.23f);
            outline.effectDistance = new Vector2(2f, -2f);
            comboHud.SetActive(false);
        }

        private void RecordCombo(ComboAction action)
        {
            if (ustaShop < 0 || FireActive) return;
            comboValue = action == ComboAction.Box ? ComboRules.GainBox(comboValue)
                : action == ComboAction.Repair ? ComboRules.GainRepair(comboValue) : ComboRules.GainTill(comboValue);
            comboLastAction = Time.time;
            if (comboValue < ComboRules.Full) return;
            comboValue = 0f;
            fireUntil = Time.time + ComboRules.FireSeconds;
            Notice(save.language == "tr" ? "USTALIK ATEŞİ! 20 sn boyunca gelir ×2" : "MASTERY FIRE! Double income for 20 sec");
            PlaySound(rewardSound);
            Haptics.Success();
        }

        private void TickCombo(float dt)
        {
            if (!FireActive && comboValue > 0f)
                comboValue = ComboRules.Decay(comboValue, Time.time - comboLastAction, dt);
            // Shown only while the meter is filling or burning, with what it is for (an empty bar read as clutter).
            bool show = ustaShop >= 0 && usta != null && usta.activeSelf && !AnyPanelOpen() && (FireActive || comboValue > 0.02f);
            if (comboHud != null)
            {
                if (comboHud.activeSelf != show) comboHud.SetActive(show);
                if (show)
                {
                    float left = Mathf.Max(0f, fireUntil - Time.time);
                    comboFill.fillAmount = FireActive ? 1f : comboValue;
                    comboFill.color = FireActive ? new Color(1f, 0.34f, 0.09f) : new Color(1f, 0.68f, 0.19f);
                    comboText.text = FireActive ? (save.language == "tr" ? "ATEŞ  " : "FIRE  ") + Mathf.CeilToInt(left) + "s  ×2"
                        : (save.language == "tr" ? "Ustalık ateşi %" : "Mastery fire ") + Mathf.FloorToInt(comboValue * 100f) + (save.language == "tr" ? " · dolunca ×2" : "% · full = ×2");
                }
            }
            if (comboRing == null) return;
            comboRing.material.color = FireActive ? new Color(1f, 0.39f, 0.07f) : comboRingColor;
            comboRing.transform.localScale = comboRingScale * (FireActive ? 1.10f + 0.12f * Mathf.Sin(Time.time * 12f) : 1f);
        }

        private long ApplyFireIncome(long reward) { return FireActive ? ComboRules.DoubleIncome(reward) : reward; }
    }
}
