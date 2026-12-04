using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Workshop Corner timing dial and the seven-day login calendar.
    public sealed partial class RepairTownGame
    {
        private GameObject loginPanel;
        private static readonly System.Globalization.CultureInfo TrCulture = new System.Globalization.CultureInfo("tr-TR");
        private Button workshopCornerHud;
        private static Sprite gamepadSprite, ratingStarSprite, checkSprite;

        private string AT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "login": return tr ? "Günlük Ödül" : "Daily Reward";
                case "taken": return tr ? "Alındı" : "Taken";
                case "perfect": return tr ? "MÜKEMMEL!" : "PERFECT!";
                case "good": return tr ? "GÜZEL!" : "NICE!";
                case "miss": return tr ? "KAÇTI" : "MISSED";
                case "day": return tr ? ". Gün" : "Day ";
                case "today": return tr ? "BUGÜN" : "TODAY";
                case "collect": return tr ? "Topla" : "Collect";
                case "loginHint": return tr ? "Her gün gel; bir gün kaçarsa takvim baştan başlar." : "Come every day; miss a day and the week starts again.";
                default: return key;
            }
        }

        // ---------- building blocks ----------

        private Text CardText(Transform parent, string key, Vector2 position, Vector2 size, int fontSize, Color color, bool bold)
        {
            Text text = UiText(key, parent, position, size, fontSize, color);
            text.font = bold ? buttonFont : font;
            Shadow shadow = text.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = color == Color.white;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = fontSize;
            labels[key] = text;
            return text;
        }

        private void PanelHeader(Transform card, string key, float y, Color color)
        {
            AddModalHeader(card, new Vector2(0f, y), new Vector2(card.GetComponent<RectTransform>().sizeDelta.x - 40f, 96f));
            StyleRibbonHeader(card, color);
            ModalLabel(key, new Vector2(-20f, y), new Vector2(560f, 62f), 38, Color.white, card);
        }

        private void BuildArcade()
        {
            workshopCornerHud = MakeButton("arcadeHud", "", Vector2.zero, new Vector2(96f, 96f), OpenMiniGame, false, Teal);
            RectTransform hud = workshopCornerHud.GetComponent<RectTransform>();
            hud.anchorMin = hud.anchorMax = Vector2.zero;
            hud.pivot = new Vector2(0.5f, 0.5f);
            hud.anchoredPosition = new Vector2(62f, bottomCardTop + 224f);
            Image face = workshopCornerHud.GetComponent<Image>();
            face.sprite = DiscSprite();
            face.type = Image.Type.Simple;
            UiPart("Workshop Corner rim", hud, Vector2.zero, hud.sizeDelta, RingSprite(), new Color(1f, 1f, 1f, 0.85f));
            UiPart("Gamepad", hud, Vector2.zero, new Vector2(62f, 62f), GamepadSprite(), Color.white);
        }

        private bool ArcadePanelOpen()
        {
            return (miniGamePanel != null && miniGamePanel.activeSelf) || (loginPanel != null && loginPanel.activeSelf);
        }

        private void TickWorkshopCornerHud()
        {
            if (workshopCornerHud == null) return;
            bool visible = !TutorialActive && !AnyPanelOpen();
            if (workshopCornerHud.gameObject.activeSelf != visible) workshopCornerHud.gameObject.SetActive(visible);
            if (!visible) return;
            bool ready = MiniGameRules.FreePlaysLeft(save, DateTime.UtcNow) > 0;
            workshopCornerHud.image.color = ready ? Color.Lerp(Teal, Gold, 0.2f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f)) : Teal;
        }

        // ---------- Quick Fix as a dial ----------

        private RectTransform dialNeedle;
        private Image dialZone, dialPerfect;
        private RectTransform dialDevice;
        private Text dialFeedback;
        private float dialFeedbackAt = -10f;
        private int miniPerfects;
        private const float DialStart = 120f, DialSweep = 240f;
        private static readonly int[] WheelDevices = { TradeGlyphs.Appliance, TradeGlyphs.Television, TradeGlyphs.Phone, TradeGlyphs.Bicycle };

        private void BuildQuickFixDial()
        {
            Transform card = miniGamePanel.transform.GetChild(0);
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(800f, 1160f);
            foreach (Transform child in card)
            {
                RectTransform rect = child.GetComponent<RectTransform>();
                if (child.name == "Modal header") rect.anchoredPosition = new Vector2(0f, 520f);
                else if (child.name == "Quick fix bar") child.gameObject.SetActive(false);
            }
            Move("miniTitle", new Vector2(0f, 520f), new Vector2(640f, 65f));
            Move("miniHint", new Vector2(0f, 438f), new Vector2(720f, 60f));
            Move("miniResult", new Vector2(0f, -290f), new Vector2(720f, 60f));
            MoveButton("miniTap", new Vector2(0f, -190f), new Vector2(520f, 116f));
            MoveButton("miniPlay", new Vector2(0f, -380f), new Vector2(580f, 76f));
            MoveButton("miniClose", new Vector2(0f, -475f), new Vector2(580f, 70f));
            for (int i = 0; i < miniDots.Length; i++)
            {
                RectTransform dot = miniDots[i].rectTransform;
                dot.anchoredPosition = new Vector2(-80f + i * 80f, -78f);
                dot.sizeDelta = new Vector2(66f, 66f);
                miniDots[i].sprite = RatingStarSprite();
            }

            RectTransform dial = UiPart("Dial", card, new Vector2(0f, 175f), new Vector2(420f, 420f), DiscSprite(), new Color(0.13f, 0.20f, 0.28f));
            UiPart("Dial rim", dial, Vector2.zero, new Vector2(420f, 420f), RingSprite(), new Color(1f, 1f, 1f, 0.18f));
            Arc(dial, "Dial track", 0f, 1f, new Color(1f, 1f, 1f, 0.16f));
            dialZone = Arc(dial, "Dial zone", 0f, 0.2f, new Color(0.30f, 0.82f, 0.50f));
            dialPerfect = Arc(dial, "Dial perfect", 0f, 0.06f, new Color(1f, 0.82f, 0.25f));
            dialDevice = UiPart("Dial device", dial, new Vector2(0f, -10f), new Vector2(150f, 150f), TradeArt.Badge(TradeGlyphs.Phone, new Color(0.22f, 0.69f, 0.67f)), Color.white);
            GameObject needle = new GameObject("Dial needle", typeof(RectTransform), typeof(Image));
            needle.transform.SetParent(dial, false);
            dialNeedle = needle.GetComponent<RectTransform>();
            dialNeedle.anchorMin = dialNeedle.anchorMax = new Vector2(0.5f, 0.5f);
            dialNeedle.pivot = new Vector2(0.5f, 0f);
            dialNeedle.sizeDelta = new Vector2(14f, 176f);
            Image needleImage = needle.GetComponent<Image>();
            needleImage.sprite = RoundedUiSprite();
            needleImage.type = Image.Type.Sliced;
            needleImage.color = Color.white;
            needleImage.raycastTarget = false;
            dialNeedle.localRotation = Quaternion.Euler(0f, 0f, DialStart);
            UiPart("Dial hub", dial, Vector2.zero, new Vector2(44f, 44f), DiscSprite(), new Color(1f, 0.82f, 0.25f));
            dialFeedback = UiText("Dial feedback", card, new Vector2(0f, -10f), new Vector2(600f, 70f), 46, new Color(1f, 0.82f, 0.25f));
            dialFeedback.text = "";
        }

        // A ring arc from value 'from' covering 'width' of the dial's 240° sweep.
        private Image Arc(Transform dial, string name, float from, float width, Color color)
        {
            Image arc = UiPart(name, dial, Vector2.zero, new Vector2(380f, 380f), ThickRingSprite(), color).GetComponent<Image>();
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = true;
            SetArc(arc, from, width);
            return arc;
        }

        private static void SetArc(Image arc, float from, float width)
        {
            arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, DialStart - from * DialSweep);
            arc.fillAmount = Mathf.Clamp01(width * DialSweep / 360f);
        }

        private static Sprite thickRing;
        private static Sprite ThickRingSprite()
        {
            if (thickRing != null) return thickRing;
            thickRing = SmoothSprite(128, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f));
                return d <= 62f && d >= 44f;
            });
            return thickRing;
        }

        private void DialSetZone()
        {
            if (dialZone == null) return;
            float width = MiniGameRules.ZoneWidth(miniRound);
            SetArc(dialZone, miniZoneStart, width);
            SetArc(dialPerfect, miniZoneStart + width * 0.35f, width * 0.3f);
            // A different broken device each round.
            int kind = WheelDevices[(miniDeviceSeed + miniRound) % WheelDevices.Length];
            dialDevice.GetComponent<Image>().sprite = TradeArt.Badge(kind, kind < shops.Length ? shops[kind].color : Teal);
        }

        private void DialTick()
        {
            if (dialNeedle == null) return;
            dialNeedle.localRotation = Quaternion.Euler(0f, 0f, DialStart - miniMarkerValue * DialSweep);
            float age = Time.unscaledTime - dialFeedbackAt;
            dialFeedback.transform.localScale = Vector3.one * (age < 0.15f ? Mathf.Lerp(0.6f, 1.15f, age / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((age - 0.15f) / 0.2f)));
            dialFeedback.color = new Color(dialFeedback.color.r, dialFeedback.color.g, dialFeedback.color.b, Mathf.Clamp01(1.6f - age));
            dialDevice.localRotation = Quaternion.Euler(0f, 0f, age < 0.4f ? Mathf.Sin(age * 60f) * 8f * (1f - age / 0.4f) : 0f);
        }

        private void DialFeedback(bool hit, bool perfect)
        {
            if (dialFeedback == null) return;
            dialFeedbackAt = Time.unscaledTime;
            dialFeedback.text = perfect ? AT("perfect") : hit ? AT("good") : AT("miss");
            if (miniSeries > 1) dialFeedback.text += "  ×" + miniSeries;
            dialFeedback.color = perfect ? new Color(1f, 0.82f, 0.25f) : hit ? new Color(0.30f, 0.82f, 0.50f) : new Color(0.93f, 0.44f, 0.33f);
            if (perfect) { miniPerfects++; Haptics.Success(); }
            else Haptics.Tap();
        }

        // ---------- 7-day login calendar ----------

        private readonly Image[] loginTiles = new Image[LoginCalendar.Days];
        private readonly GameObject[] loginChecks = new GameObject[LoginCalendar.Days];
        private readonly GameObject[] loginToday = new GameObject[LoginCalendar.Days];

        private void BuildLoginCalendar()
        {
            loginPanel = ModalCard("Daily reward", new Vector2(820f, 980f), out Transform card);
            PanelHeader(card, "loginTitle", 430f, new Color(0.50f, 0.42f, 0.78f));
            ModalLabel("loginHint", new Vector2(0f, 352f), new Vector2(740f, 50f), 23, Road, card);
            for (int i = 0; i < LoginCalendar.Days; i++)
            {
                bool last = i == LoginCalendar.Days - 1;
                Vector2 at = i < 4 ? new Vector2(-288f + i * 192f, 190f) : new Vector2(-200f + (i - 4) * 200f, -60f);
                Vector2 size = last ? new Vector2(200f, 230f) : new Vector2(176f, 230f);
                RectTransform tile = UiPart("Login day", card, at, size, RoundedUiSprite(), new Color(1f, 0.99f, 0.95f));
                tile.GetComponent<Image>().type = Image.Type.Sliced;
                loginTiles[i] = tile.GetComponent<Image>();
                CardText(tile, "loginDay" + i, new Vector2(0f, 88f), new Vector2(size.x - 16f, 36f), 24, Navy, true);
                int kind = LoginCalendar.Kind[i];
                if (kind == LoginCalendar.Chest)
                {
                    int chest = LoginCalendar.Amount[i];
                    UiPart("Chest body", tile, new Vector2(0f, -6f), new Vector2(118f, 74f), ChestArt.Body(chest), Color.white);
                    UiPart("Chest lid", tile, new Vector2(0f, 41f), new Vector2(118f, 52f), ChestArt.Lid(chest), Color.white);
                }
                else UiPart("Login icon", tile, new Vector2(0f, 14f), new Vector2(92f, 92f), kind == LoginCalendar.Gold ? CoinSprite() : GemSprite(), kind == LoginCalendar.Gold ? Color.white : new Color(0.55f, 0.85f, 1f));
                CardText(tile, "loginAmount" + i, new Vector2(0f, -78f), new Vector2(size.x - 14f, 40f), 22, Road, true);
                RectTransform check = UiPart("Login taken", tile, Vector2.zero, size, RoundedUiSprite(), new Color(0.10f, 0.18f, 0.25f, 0.55f));
                check.GetComponent<Image>().type = Image.Type.Sliced;
                UiPart("Login check", check, new Vector2(0f, 6f), new Vector2(90f, 90f), CheckSprite(), new Color(0.40f, 0.90f, 0.55f));
                loginChecks[i] = check.gameObject;
                RectTransform today = UiPart("Login today", tile, new Vector2(0f, size.y * 0.5f), new Vector2(130f, 34f), CandyButtonSprite(), new Color(0.86f, 0.25f, 0.30f));
                today.GetComponent<Image>().type = Image.Type.Sliced;
                CardText(today, "loginToday" + i, Vector2.zero, new Vector2(126f, 30f), 19, Color.white, true);
                loginToday[i] = today.gameObject;
            }
            MakeButton("loginClaim", "", new Vector2(0f, -270f), new Vector2(560f, 92f), ClaimLogin, false, Gold, false, card);
            MakeButton("loginClose", "", new Vector2(0f, -380f), new Vector2(560f, 70f), () => loginPanel.SetActive(false), false, Navy, false, card);
            loginPanel.SetActive(false);
        }

        private void OpenLoginCalendar()
        {
            loginPanel.SetActive(true);
            loginPanel.transform.SetAsLastSibling();
            RefreshLoginCalendar();
        }

        private void RefreshLoginCalendar()
        {
            if (loginPanel == null || !loginPanel.activeSelf) return;
            DateTime now = DateTime.UtcNow;
            int today = LoginCalendar.TodayIndex(save, now);
            int collected = LoginCalendar.CollectedThisWeek(save, now);
            labels["loginTitle"].text = AT("login").ToUpper(save.language == "tr" ? TrCulture : System.Globalization.CultureInfo.InvariantCulture);
            labels["loginHint"].text = AT("loginHint");
            for (int i = 0; i < LoginCalendar.Days; i++)
            {
                labels["loginDay" + i].text = save.language == "tr" ? (i + 1) + AT("day") : AT("day") + (i + 1);
                labels["loginAmount" + i].text = LoginRewardText(i);
                bool taken = today >= 0 ? i < today : i < collected;
                loginChecks[i].SetActive(taken);
                loginToday[i].SetActive(i == today);
                labels["loginToday" + i].text = AT("today");
                loginTiles[i].color = i == today ? new Color(1f, 0.93f, 0.70f) : new Color(1f, 0.99f, 0.95f);
            }
            labels["loginClaim"].text = today >= 0 ? AT("collect") : AT("taken");
            buttons["loginClaim"].interactable = today >= 0;
            labels["loginClose"].text = T("continue");
        }

        private string LoginRewardText(int day)
        {
            int kind = LoginCalendar.Kind[day], amount = LoginCalendar.Amount[day];
            if (kind == LoginCalendar.Gold) return "+" + Math.Max(50, TimeSkipCoins(amount * 60d)).ToString("N0");
            if (kind == LoginCalendar.Diamonds) return "+" + amount + " " + T("diamonds");
            return ChestName(amount) + (save.language == "tr" ? " sandık" : " chest");
        }

        private void ClaimLogin()
        {
            DateTime now = DateTime.UtcNow;
            int day = LoginCalendar.Claim(save, now);
            if (day < 0) return;
            int kind = LoginCalendar.Kind[day], amount = LoginCalendar.Amount[day];
            Debug.Log("[Giriş ödülü] Gün " + (day + 1));
            if (kind == LoginCalendar.Chest)
            {
                AddChest(amount);
                Celebrate();
                Save();
                RefreshAll();
                RefreshLoginCalendar();
                return;
            }
            if (kind == LoginCalendar.Gold) PlayerProfileStats.CreditCoins(save, Math.Max(50, TimeSkipCoins(amount * 60d)));
            else save.diamonds += amount;
            PlaySound(purchaseSound);
            Celebrate();
            Save();
            RefreshAll();
            RefreshLoginCalendar();
        }

        // Shows the calendar once a day, after the start-up windows are gone.
        private IEnumerator ShowLoginWhenFree()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            float waited = 0f;
            while ((AnyPanelOpen() || ArcadePanelOpen() || TutorialActive) && waited < 120f) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            if (LoginCalendar.TodayIndex(save, DateTime.UtcNow) >= 0 && !AnyPanelOpen() && !TutorialActive) OpenLoginCalendar();
        }

        private void TickArcade(float dt)
        {
            TickWorkshopCornerHud();
            TickShopTabBadge();
            if (miniGamePanel != null && miniGamePanel.activeSelf) DialTick();
        }

        private void RefreshArcadeUi()
        {
            RefreshLoginCalendar();
        }

        // ---------- icons ----------

        private static Sprite GamepadSprite()
        {
            if (gamepadSprite != null) return gamepadSprite;
            gamepadSprite = SmoothSprite(96, (x, y) =>
            {
                float lx = x - 30f, ly = y - 44f, rx = x - 66f, ry = y - 44f;
                bool grips = lx * lx / 400f + ly * ly / 324f <= 1f || rx * rx / 400f + ry * ry / 324f <= 1f;
                bool bridge = x >= 30f && x <= 66f && y >= 32f && y <= 60f;
                bool dpad = (Mathf.Abs(x - 30f) < 3.5f && Mathf.Abs(y - 47f) < 10f) || (Mathf.Abs(y - 47f) < 3.5f && Mathf.Abs(x - 30f) < 10f);
                bool buttonA = (x - 70f) * (x - 70f) + (y - 52f) * (y - 52f) < 16f;
                bool buttonB = (x - 61f) * (x - 61f) + (y - 42f) * (y - 42f) < 16f;
                return (grips || bridge) && !dpad && !buttonA && !buttonB;
            });
            return gamepadSprite;
        }

        private static Sprite RatingStarSprite()
        {
            if (ratingStarSprite != null) return ratingStarSprite;
            Vector2[] star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? 44f : 19f;
                star[i] = new Vector2(48f + Mathf.Cos(angle) * radius, 46f + Mathf.Sin(angle) * radius);
            }
            ratingStarSprite = SmoothSprite(96, (x, y) => InPolygon(star, x, y));
            return ratingStarSprite;
        }

        private static Sprite CheckSprite()
        {
            if (checkSprite != null) return checkSprite;
            checkSprite = SmoothSprite(96, (x, y) =>
            {
                bool shortArm = DistanceToSegment(x, y, 20f, 50f, 40f, 28f) < 7f;
                bool longArm = DistanceToSegment(x, y, 40f, 28f, 78f, 70f) < 7f;
                return shortArm || longArm;
            });
            return checkSprite;
        }

        private static float DistanceToSegment(float x, float y, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy));
            float dx = x - (ax + vx * t), dy = y - (ay + vy * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
