using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RepairTown
{
    // v21 arcade: a games hall (six cards), Quick Fix as a dial with a "perfect" zone and stars, two new games
    // (Screw Rush, Wire Connect), the 7-day login calendar and a gamepad button on the town screen.
    public sealed partial class RepairTownGame
    {
        private GameObject arcadePanel, screwPanel, wirePanel, loginPanel;
        private static readonly System.Globalization.CultureInfo TrCulture = new System.Globalization.CultureInfo("tr-TR");
        private int arcadeFreeShown;
        private Button arcadeHud;
        private Text arcadeBadgeText;
        private GameObject arcadeBadge;
        private static Sprite gaugeSprite, screwSprite, plugSprite, cardsSprite, calendarSprite, gamepadSprite, ratingStarSprite, checkSprite;
        private static readonly Color[] WireColors = { new Color(0.93f, 0.33f, 0.30f), new Color(0.98f, 0.78f, 0.20f), new Color(0.30f, 0.75f, 0.40f), new Color(0.30f, 0.55f, 0.95f) };

        private string AT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "hall": return tr ? "OYUN SALONU" : "GAME HALL";
                case "hallHint": return tr ? "Her gün ücretsiz oyna, altın ve elmas kazan" : "Play free every day, win gold and diamonds";
                case "quick": return tr ? "Hızlı Tamir" : "Quick Fix";
                case "quickSub": return tr ? "İbreyi yeşilde durdur" : "Stop the needle on green";
                case "screw": return tr ? "Vida Avı" : "Screw Rush";
                case "screwSub": return tr ? "Çıkan vidaları sök" : "Pull the screws that pop up";
                case "wire": return tr ? "Kablo Bağla" : "Wire Connect";
                case "wireSub": return tr ? "Renkleri eşleştir" : "Match the colours";
                case "lucky": return tr ? "Şanslı Sandıklar" : "Lucky Chests";
                case "luckySub": return tr ? "Doğru sandığı seç" : "Pick the right chest";
                case "match": return tr ? "Parça Eşle" : "Parts Match";
                case "matchSub": return tr ? "Eşleri bul" : "Find the pairs";
                case "login": return tr ? "Günlük Ödül" : "Daily Reward";
                case "loginSub": return tr ? "7. gün elmas sandık" : "Diamond chest on day 7";
                case "free": return tr ? "Ücretsiz" : "Free";
                case "ad": return tr ? "▶ Reklamla" : "▶ With an ad";
                case "tomorrow": return tr ? "Yarın" : "Tomorrow";
                case "ready": return tr ? "Hazır!" : "Ready!";
                case "taken": return tr ? "Alındı" : "Taken";
                case "perfect": return tr ? "MÜKEMMEL!" : "PERFECT!";
                case "good": return tr ? "GÜZEL!" : "NICE!";
                case "miss": return tr ? "KAÇTI" : "MISSED";
                case "screwHint": return tr ? "Çıkan vidalara dokun! Altın vida 3 puan." : "Tap the screws that pop up! Gold screws are worth 3.";
                case "wireHint": return tr ? "Önce soldaki fişe, sonra aynı renk prize dokun." : "Tap a plug on the left, then the socket of the same colour.";
                case "time": return tr ? "Süre" : "Time";
                case "score": return tr ? "Puan" : "Score";
                case "best": return tr ? "En iyi" : "Best";
                case "board": return tr ? "Pano" : "Board";
                case "start": return tr ? "Başla" : "Start";
                case "noPlays": return tr ? "Bugünlük haklar bitti, yarın yine gel" : "No plays left today, come back tomorrow";
                case "day": return tr ? ". Gün" : "Day ";
                case "today": return tr ? "BUGÜN" : "TODAY";
                case "collect": return tr ? "Topla" : "Collect";
                case "loginHint": return tr ? "Her gün gel; bir gün kaçarsa takvim baştan başlar." : "Come every day; miss a day and the week starts again.";
                case "iron": return tr ? "Metal sandık" : "Iron chest";
                case "silver": return tr ? "Gümüş sandık" : "Silver chest";
                case "gold": return tr ? "Altın sandık" : "Gold chest";
                default: return key;
            }
        }

        // ---------- building blocks ----------

        private Button SpriteButton(Transform parent, string name, Vector2 position, Vector2 size, Sprite sprite, Color color, UnityAction action)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            Button button = obj.GetComponent<Button>();
            button.onClick.AddListener(action);
            obj.AddComponent<ButtonPressFeedback>();
            return button;
        }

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

        // ---------- games hall ----------

        private void BuildArcade()
        {
            arcadePanel = ModalCard("Game hall", new Vector2(840f, 1300f), out Transform card);
            PanelHeader(card, "hallTitle", 585f, new Color(0.45f, 0.32f, 0.70f));
            MakeButton("hallX", "×", new Vector2(355f, 585f), new Vector2(66f, 58f), () => arcadePanel.SetActive(false), false, Coral, false, card);
            ModalLabel("hallHint", new Vector2(0f, 505f), new Vector2(760f, 44f), 24, Road, card);
            string[] keys = { "hallQuick", "hallScrew", "hallWire", "hallLucky", "hallMatch", "hallLogin" };
            Color[] tops = { new Color(0.93f, 0.44f, 0.33f), new Color(0.55f, 0.60f, 0.68f), new Color(0.30f, 0.55f, 0.95f), new Color(0.98f, 0.70f, 0.24f), new Color(0.22f, 0.69f, 0.67f), new Color(0.50f, 0.42f, 0.78f) };
            Sprite[] icons = { GaugeSprite(), ScrewSprite(), PlugSprite(), null, CardsSprite(), CalendarSprite() };
            UnityAction[] actions =
            {
                () => { arcadePanel.SetActive(false); OpenMiniGame(); },
                () => { arcadePanel.SetActive(false); OpenScrewRush(); },
                () => { arcadePanel.SetActive(false); OpenWireConnect(); },
                () => { arcadePanel.SetActive(false); OpenLuckyChests(); },
                () => { arcadePanel.SetActive(false); OpenPartsMatch(); },
                () => { arcadePanel.SetActive(false); OpenLoginCalendar(); },
            };
            for (int i = 0; i < keys.Length; i++)
            {
                Vector2 at = new Vector2(i % 2 == 0 ? -200f : 200f, 300f - (i / 2) * 330f);
                Button cardButton = SpriteButton(card, keys[i], at, new Vector2(380f, 310f), RoundedUiSprite(), new Color(1f, 0.995f, 0.975f), actions[i]);
                cardButton.GetComponent<Image>().type = Image.Type.Sliced;
                Shadow shadow = cardButton.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.05f, 0.10f, 0.15f, 0.22f);
                shadow.effectDistance = new Vector2(0f, -5f);
                buttons[keys[i]] = cardButton;
                RectTransform band = UiPart("Card top", cardButton.transform, new Vector2(0f, 62f), new Vector2(356f, 166f), RoundedUiSprite(), tops[i]);
                band.GetComponent<Image>().type = Image.Type.Sliced;
                if (icons[i] != null) UiPart("Card icon", band, Vector2.zero, new Vector2(120f, 120f), icons[i], Color.white);
                else
                {
                    UiPart("Chest body", band, new Vector2(0f, -16f), new Vector2(150f, 94f), ChestArt.Body(BoxRules.Gold), Color.white);
                    UiPart("Chest lid", band, new Vector2(0f, 44f), new Vector2(150f, 66f), ChestArt.Lid(BoxRules.Gold), Color.white);
                }
                CardText(cardButton.transform, keys[i] + "Title", new Vector2(0f, -54f), new Vector2(350f, 40f), 30, Navy, true);
                CardText(cardButton.transform, keys[i] + "Sub", new Vector2(0f, -88f), new Vector2(350f, 30f), 21, Road, false);
                RectTransform chip = UiPart("Plays chip", cardButton.transform, new Vector2(0f, -126f), new Vector2(240f, 40f), CandyButtonSprite(), Teal);
                chip.GetComponent<Image>().type = Image.Type.Sliced;
                CardText(chip, keys[i] + "Plays", Vector2.zero, new Vector2(230f, 36f), 22, Color.white, true);
            }
            MakeButton("hallClose", "", new Vector2(0f, -585f), new Vector2(560f, 76f), () => arcadePanel.SetActive(false), false, Coral, false, card);
            arcadePanel.SetActive(false);
            if (buttons.ContainsKey("miniGameLink"))
            {
                buttons["miniGameLink"].onClick.RemoveAllListeners();
                buttons["miniGameLink"].onClick.AddListener(OpenArcade);
            }

            // Gamepad button on the town screen, opposite the hourglass, with a badge for free plays.
            arcadeHud = MakeButton("arcadeHud", "", Vector2.zero, new Vector2(96f, 96f), OpenArcade, false, new Color(0.93f, 0.44f, 0.33f));
            RectTransform hud = arcadeHud.GetComponent<RectTransform>();
            hud.anchorMin = hud.anchorMax = new Vector2(0f, 0f);
            hud.pivot = new Vector2(0.5f, 0.5f);
            hud.anchoredPosition = new Vector2(14f + 48f, bottomCardTop + 176f + 48f);
            Image face = arcadeHud.GetComponent<Image>();
            face.sprite = DiscSprite();
            face.type = Image.Type.Simple;
            UiPart("Gamepad rim", arcadeHud.transform, Vector2.zero, new Vector2(96f, 96f), RingSprite(), new Color(1f, 1f, 1f, 0.85f));
            UiPart("Gamepad", arcadeHud.transform, Vector2.zero, new Vector2(62f, 62f), GamepadSprite(), Color.white);
            labels["arcadeHud"].text = "";
            RectTransform badge = UiPart("Plays badge", arcadeHud.transform, new Vector2(34f, 34f), new Vector2(38f, 38f), DiscSprite(), new Color(0.86f, 0.18f, 0.22f));
            arcadeBadge = badge.gameObject;
            arcadeBadgeText = UiText("Plays badge count", badge, Vector2.zero, new Vector2(36f, 34f), 22, Color.white);
            arcadeBadgeText.font = buttonFont;
        }

        private void OpenArcade()
        {
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            arcadePanel.SetActive(true);
            arcadePanel.transform.SetAsLastSibling();
            RefreshArcade();
        }

        private bool ArcadePanelOpen()
        {
            return (arcadePanel != null && arcadePanel.activeSelf) || (screwPanel != null && screwPanel.activeSelf)
                || (wirePanel != null && wirePanel.activeSelf) || (loginPanel != null && loginPanel.activeSelf);
        }

        private int FreePlaysEverywhere()
        {
            DateTime now = DateTime.UtcNow;
            return MiniGameRules.FreePlaysLeft(save, now) + ArcadeRules.FreeLeft(save, ArcadeRules.Screw, now) + ArcadeRules.FreeLeft(save, ArcadeRules.Wire, now)
                + LuckyChestRules.FreePlaysLeft(save, now) + PartsMatchRules.FreePlaysLeft(save, now) + (LoginCalendar.TodayIndex(save, now) >= 0 ? 1 : 0);
        }

        private string PlaysText(int free, int ads)
        {
            return free > 0 ? AT("free") + " " + free : ads > 0 ? AT("ad") : AT("tomorrow");
        }

        private void RefreshArcade()
        {
            if (arcadePanel == null) return;
            DateTime now = DateTime.UtcNow;
            labels["hallTitle"].text = AT("hall");
            labels["hallHint"].text = AT("hallHint");
            labels["hallClose"].text = T("continue");
            SetHallCard("hallQuick", AT("quick"), AT("quickSub"), PlaysText(MiniGameRules.FreePlaysLeft(save, now), MiniGameRules.AdPlaysLeft(save, now)));
            SetHallCard("hallScrew", AT("screw"), AT("screwSub"), PlaysText(ArcadeRules.FreeLeft(save, ArcadeRules.Screw, now), ArcadeRules.AdLeft(save, ArcadeRules.Screw, now)));
            SetHallCard("hallWire", AT("wire"), AT("wireSub"), PlaysText(ArcadeRules.FreeLeft(save, ArcadeRules.Wire, now), ArcadeRules.AdLeft(save, ArcadeRules.Wire, now)));
            SetHallCard("hallLucky", AT("lucky"), AT("luckySub"), PlaysText(LuckyChestRules.FreePlaysLeft(save, now), LuckyChestRules.AdPlaysLeft(save, now)));
            SetHallCard("hallMatch", AT("match"), AT("matchSub"), PlaysText(PartsMatchRules.FreePlaysLeft(save, now), PartsMatchRules.AdPlaysLeft(save, now)));
            SetHallCard("hallLogin", AT("login"), AT("loginSub"), LoginCalendar.TodayIndex(save, now) >= 0 ? AT("ready") : AT("tomorrow"));
        }

        private void SetHallCard(string key, string title, string sub, string plays)
        {
            labels[key + "Title"].text = title;
            labels[key + "Sub"].text = sub;
            labels[key + "Plays"].text = plays;
            bool open = plays != AT("tomorrow");
            labels[key + "Plays"].transform.parent.GetComponent<Image>().color = open ? (plays.StartsWith("▶") ? Gold : Teal) : new Color(0.62f, 0.66f, 0.68f);
        }

        private void TickArcadeHud()
        {
            if (arcadeHud == null) return;
            bool hide = AnyPanelOpen() || ArcadePanelOpen();
            if (arcadeHud.gameObject.activeSelf == hide) arcadeHud.gameObject.SetActive(!hide);
            if (hide) return;
            // A small wobble while free plays wait.
            arcadeHud.transform.localRotation = Quaternion.Euler(0f, 0f, arcadeFreeShown > 0 ? Mathf.Sin(Time.unscaledTime * 3f) * 6f : 0f);
            if (Time.frameCount % 30 != 0) return;
            int free = FreePlaysEverywhere();
            arcadeFreeShown = free;
            if (arcadeBadge.activeSelf != free > 0) arcadeBadge.SetActive(free > 0);
            arcadeBadgeText.text = free > 9 ? "9+" : free.ToString();
        }

        private void StartArcadeGame(int game, Action begin)
        {
            DateTime now = DateTime.UtcNow;
            if (ArcadeRules.UsePlay(save, game, now, false)) { MarkSaveDirty(); begin(); return; }
            if (ArcadeRules.AdLeft(save, game, now) <= 0 || !AdService.RewardedReady) { Notice(AT("noPlays")); return; }
            AdService.ShowRewarded(ok =>
            {
                if (!ok) { Notice(T("adNoReward")); return; }
                if (ArcadeRules.UsePlay(save, game, DateTime.UtcNow, true)) { MarkSaveDirty(); begin(); }
            });
        }

        private void PayArcade(double seconds, int diamonds, out string line)
        {
            long coins = Math.Max(25, TimeSkipCoins(seconds));
            PlayerProfileStats.CreditCoins(save, coins);
            save.diamonds += diamonds;
            PlaySound(purchaseSound);
            Celebrate();
            line = "+" + coins.ToString("N0") + " " + T("coins") + (diamonds > 0 ? "  +" + diamonds + " " + T("diamonds") : "");
            Save();
            RefreshAll();
        }

        // ---------- Quick Fix as a dial ----------

        private RectTransform dialNeedle;
        private Image dialZone, dialPerfect;
        private RectTransform dialDevice;
        private Text dialFeedback;
        private float dialFeedbackAt = -10f;
        private int miniPerfects;
        private const float DialStart = 120f, DialSweep = 240f;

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
            int kind = (miniRound + (int)(miniZoneStart * 10f)) % 4;
            dialDevice.GetComponent<Image>().sprite = TradeArt.Badge(kind, shops != null && kind < shops.Length ? shops[kind].color : Teal);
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
            dialFeedback.color = perfect ? new Color(1f, 0.82f, 0.25f) : hit ? new Color(0.30f, 0.82f, 0.50f) : new Color(0.93f, 0.44f, 0.33f);
            if (perfect) { miniPerfects++; Haptics.Success(); }
            else if (hit) Haptics.Tap();
        }

        // ---------- Screw Rush ----------

        private const int Holes = 9;
        private readonly Button[] screws = new Button[Holes];
        private readonly float[] screwUntil = new float[Holes];
        private readonly float[] screwBorn = new float[Holes];
        private readonly bool[] screwGold = new bool[Holes];
        private bool screwRunning;
        private float screwElapsed, nextScrewSpawn;
        private int screwScore;
        private string screwResult = "";
        private Text screwPop;
        private float screwPopAt = -10f;

        private void BuildScrewRush()
        {
            screwPanel = ModalCard("Screw rush", new Vector2(800f, 1160f), out Transform card);
            PanelHeader(card, "screwTitle", 520f, new Color(0.40f, 0.46f, 0.55f));
            ModalLabel("screwHint", new Vector2(0f, 440f), new Vector2(720f, 50f), 24, Road, card);
            ModalLabel("screwStatus", new Vector2(0f, 384f), new Vector2(720f, 46f), 28, Navy, card);
            RectTransform plate = UiPart("Screw plate", card, new Vector2(0f, 60f), new Vector2(630f, 620f), RoundedUiSprite(), new Color(0.66f, 0.70f, 0.74f));
            plate.GetComponent<Image>().type = Image.Type.Sliced;
            RectTransform inner = UiPart("Screw plate inner", plate, Vector2.zero, new Vector2(590f, 580f), RoundedUiSprite(), new Color(0.74f, 0.78f, 0.82f));
            inner.GetComponent<Image>().type = Image.Type.Sliced;
            for (int i = 0; i < Holes; i++)
            {
                int hole = i;
                Vector2 at = new Vector2(-190f + (i % 3) * 190f, 190f - (i / 3) * 190f);
                UiPart("Screw hole", plate, at, new Vector2(118f, 118f), DiscSprite(), new Color(0.26f, 0.30f, 0.34f));
                UiPart("Screw hole shine", plate, at + new Vector2(0f, -6f), new Vector2(104f, 104f), RingSprite(), new Color(1f, 1f, 1f, 0.18f));
                screws[i] = SpriteButton(plate, "Screw", at, new Vector2(112f, 112f), ScrewSprite(), new Color(0.88f, 0.90f, 0.93f), () => TapScrew(hole));
                UiPart("Screw shine", screws[i].transform, new Vector2(-14f, 16f), new Vector2(40f, 22f), DiscSprite(), new Color(1f, 1f, 1f, 0.45f));
                screws[i].gameObject.SetActive(false);
            }
            screwPop = UiText("Screw pop", plate, Vector2.zero, new Vector2(160f, 60f), 40, new Color(1f, 0.82f, 0.25f));
            screwPop.text = "";
            ModalLabel("screwResult", new Vector2(0f, -300f), new Vector2(720f, 60f), 27, Navy, card);
            MakeButton("screwPlay", "", new Vector2(0f, -385f), new Vector2(580f, 80f), () => StartArcadeGame(ArcadeRules.Screw, BeginScrewRun), false, Teal, false, card);
            MakeButton("screwClose", "", new Vector2(0f, -480f), new Vector2(580f, 70f), () => { screwRunning = false; screwPanel.SetActive(false); RefreshAll(); }, false, Coral, false, card);
            screwPanel.SetActive(false);
        }

        private void OpenScrewRush()
        {
            screwRunning = false;
            screwResult = "";
            foreach (Button s in screws) s.gameObject.SetActive(false);
            screwPanel.SetActive(true);
            screwPanel.transform.SetAsLastSibling();
            RefreshScrewRush();
        }

        private void BeginScrewRun()
        {
            screwRunning = true;
            screwElapsed = 0f;
            screwScore = 0;
            nextScrewSpawn = 0.4f;
            screwResult = "";
            foreach (Button s in screws) s.gameObject.SetActive(false);
            RefreshScrewRush();
        }

        private void TapScrew(int hole)
        {
            if (!screwRunning || !screws[hole].gameObject.activeSelf) return;
            int points = screwGold[hole] ? ArcadeRules.GoldScrewPoints : 1;
            screwScore += points;
            screws[hole].gameObject.SetActive(false);
            screwPop.text = "+" + points;
            screwPop.rectTransform.anchoredPosition = screws[hole].GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, 60f);
            screwPopAt = Time.unscaledTime;
            PlaySound(rewardSound);
            Haptics.Tap();
        }

        private void TickScrewRush(float dt)
        {
            if (screwPanel == null || !screwPanel.activeSelf) return;
            float popAge = Time.unscaledTime - screwPopAt;
            screwPop.color = new Color(1f, 0.82f, 0.25f, Mathf.Clamp01(1f - popAge * 1.6f));
            screwPop.rectTransform.anchoredPosition += new Vector2(0f, dt * 60f);
            if (!screwRunning) return;
            screwElapsed += dt;
            float now = Time.unscaledTime;
            for (int i = 0; i < Holes; i++)
            {
                if (!screws[i].gameObject.activeSelf) continue;
                if (now >= screwUntil[i]) { screws[i].gameObject.SetActive(false); continue; }
                float age = now - screwBorn[i];
                float k = Mathf.Clamp01(age / 0.12f);
                screws[i].transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, k);
                screws[i].transform.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * 120f);
            }
            if (screwElapsed >= nextScrewSpawn)
            {
                nextScrewSpawn = screwElapsed + ArcadeRules.ScrewSpawnSeconds(screwElapsed);
                int start = UnityEngine.Random.Range(0, Holes);
                for (int step = 0; step < Holes; step++)
                {
                    int i = (start + step) % Holes;
                    if (screws[i].gameObject.activeSelf) continue;
                    screwGold[i] = UnityEngine.Random.value < ArcadeRules.GoldScrewChance;
                    screws[i].GetComponent<Image>().color = screwGold[i] ? new Color(1f, 0.80f, 0.25f) : new Color(0.88f, 0.90f, 0.93f);
                    screwBorn[i] = now;
                    screwUntil[i] = now + ArcadeRules.ScrewUpSeconds(screwElapsed);
                    screws[i].gameObject.SetActive(true);
                    break;
                }
            }
            if (screwElapsed >= ArcadeRules.ScrewSeconds) FinishScrewRun();
            else if (Time.frameCount % 6 == 0) RefreshScrewRush();
        }

        private void FinishScrewRun()
        {
            screwRunning = false;
            foreach (Button s in screws) s.gameObject.SetActive(false);
            save.bestScrew = Math.Max(save.bestScrew, screwScore);
            PayArcade(ArcadeRules.ScrewRewardSeconds(screwScore), ArcadeRules.ScrewRewardDiamonds(screwScore), out string line);
            screwResult = AT("score") + " " + screwScore + "  •  " + line;
            Debug.Log("[Oyun salonu] Vida Avı: " + screwScore);
            RefreshScrewRush();
        }

        private void RefreshScrewRush()
        {
            if (screwPanel == null || !screwPanel.activeSelf) return;
            DateTime now = DateTime.UtcNow;
            labels["screwTitle"].text = AT("screw").ToUpper(save.language == "tr" ? TrCulture : System.Globalization.CultureInfo.InvariantCulture);
            labels["screwHint"].text = AT("screwHint");
            float left = Mathf.Max(0f, ArcadeRules.ScrewSeconds - screwElapsed);
            labels["screwStatus"].text = AT("time") + " " + Mathf.CeilToInt(screwRunning ? left : ArcadeRules.ScrewSeconds) + "  •  " + AT("score") + " " + screwScore + "  •  " + AT("best") + " " + save.bestScrew;
            labels["screwResult"].text = screwResult;
            int free = ArcadeRules.FreeLeft(save, ArcadeRules.Screw, now), ads = ArcadeRules.AdLeft(save, ArcadeRules.Screw, now);
            labels["screwPlay"].text = AT("start") + "  (" + PlaysText(free, ads) + ")";
            buttons["screwPlay"].interactable = !screwRunning && (free > 0 || (ads > 0 && AdService.RewardedReady));
            labels["screwClose"].text = T("continue");
        }

        // ---------- Wire Connect ----------

        private readonly Button[] plugs = new Button[ArcadeRules.WireColors];
        private readonly Button[] sockets = new Button[ArcadeRules.WireColors];
        private readonly Image[] wireLines = new Image[ArcadeRules.WireColors];
        private readonly bool[] plugDone = new bool[ArcadeRules.WireColors];
        private readonly bool[] socketDone = new bool[ArcadeRules.WireColors];
        private int[] socketColors = { 0, 1, 2, 3 };
        private int selectedPlug = -1, wireBoards, wireLinked;
        private bool wireRunning;
        private float wireElapsed, wireFlashAt = -10f, wireNextBoardAt = -1f;
        private int wireFlashSocket = -1;
        private string wireResult = "";
        private readonly System.Random wireRandom = new System.Random();
        private const float PlugX = 230f;

        private float WireY(int row) { return 225f - row * 150f; }

        private void BuildWireConnect()
        {
            wirePanel = ModalCard("Wire connect", new Vector2(800f, 1160f), out Transform card);
            PanelHeader(card, "wireTitle", 520f, new Color(0.25f, 0.45f, 0.80f));
            ModalLabel("wireHint", new Vector2(0f, 440f), new Vector2(720f, 50f), 24, Road, card);
            ModalLabel("wireStatus", new Vector2(0f, 384f), new Vector2(720f, 46f), 28, Navy, card);
            RectTransform board = UiPart("Wire board", card, new Vector2(0f, 40f), new Vector2(660f, 640f), RoundedUiSprite(), new Color(0.16f, 0.22f, 0.30f));
            board.GetComponent<Image>().type = Image.Type.Sliced;
            for (int i = 0; i < wireLines.Length; i++)
            {
                RectTransform line = UiPart("Wire", board, Vector2.zero, new Vector2(10f, 18f), RoundedUiSprite(), Color.white);
                line.GetComponent<Image>().type = Image.Type.Sliced;
                wireLines[i] = line.GetComponent<Image>();
                RectTransform head = UiPart("Wire head", line, Vector2.zero, new Vector2(34f, 30f), RoundedUiSprite(), new Color(0.12f, 0.14f, 0.18f));
                head.anchorMin = head.anchorMax = new Vector2(1f, 0.5f);
                head.GetComponent<Image>().type = Image.Type.Sliced;
                line.gameObject.SetActive(false);
            }
            for (int i = 0; i < ArcadeRules.WireColors; i++)
            {
                int row = i;
                plugs[i] = SpriteButton(board, "Plug", new Vector2(-PlugX, WireY(i)), new Vector2(116f, 116f), DiscSprite(), WireColors[i], () => TapPlug(row));
                UiPart("Plug icon", plugs[i].transform, Vector2.zero, new Vector2(70f, 70f), PlugSprite(), Color.white);
                sockets[i] = SpriteButton(board, "Socket", new Vector2(PlugX, WireY(i)), new Vector2(116f, 116f), ThickRingSprite(), WireColors[i], () => TapSocket(row));
                UiPart("Socket hole", sockets[i].transform, Vector2.zero, new Vector2(56f, 56f), DiscSprite(), new Color(0.08f, 0.10f, 0.14f));
            }
            ModalLabel("wireResult", new Vector2(0f, -300f), new Vector2(720f, 60f), 27, Navy, card);
            MakeButton("wirePlay", "", new Vector2(0f, -385f), new Vector2(580f, 80f), () => StartArcadeGame(ArcadeRules.Wire, BeginWireRun), false, Teal, false, card);
            MakeButton("wireClose", "", new Vector2(0f, -480f), new Vector2(580f, 70f), () => { wireRunning = false; wirePanel.SetActive(false); RefreshAll(); }, false, Coral, false, card);
            wirePanel.SetActive(false);
        }

        private void OpenWireConnect()
        {
            wireRunning = false;
            wireResult = "";
            NewWireBoard();
            wirePanel.SetActive(true);
            wirePanel.transform.SetAsLastSibling();
            RefreshWireConnect();
        }

        private void BeginWireRun()
        {
            wireRunning = true;
            wireElapsed = 0f;
            wireBoards = 0;
            wireResult = "";
            NewWireBoard();
            RefreshWireConnect();
        }

        private void NewWireBoard()
        {
            socketColors = ArcadeRules.ShuffledSockets(wireRandom);
            selectedPlug = -1;
            wireLinked = 0;
            wireNextBoardAt = -1f;
            for (int i = 0; i < ArcadeRules.WireColors; i++)
            {
                plugDone[i] = socketDone[i] = false;
                wireLines[i].gameObject.SetActive(false);
                sockets[i].GetComponent<Image>().color = WireColors[socketColors[i]];
                plugs[i].transform.localScale = Vector3.one;
            }
        }

        private void TapPlug(int row)
        {
            if (!wireRunning || plugDone[row] || wireNextBoardAt > 0f) return;
            selectedPlug = row;
            for (int i = 0; i < plugs.Length; i++) plugs[i].transform.localScale = Vector3.one * (i == row ? 1.18f : 1f);
            Haptics.Tap();
        }

        private void TapSocket(int row)
        {
            if (!wireRunning || selectedPlug < 0 || socketDone[row] || wireNextBoardAt > 0f) return;
            if (socketColors[row] != selectedPlug)
            {
                wireElapsed += ArcadeRules.WirePenaltySeconds;
                wireFlashSocket = row;
                wireFlashAt = Time.unscaledTime;
                return;
            }
            plugDone[selectedPlug] = socketDone[row] = true;
            DrawWire(wireLines[selectedPlug], new Vector2(-PlugX + 58f, WireY(selectedPlug)), new Vector2(PlugX - 58f, WireY(row)), WireColors[selectedPlug]);
            plugs[selectedPlug].transform.localScale = Vector3.one;
            selectedPlug = -1;
            wireLinked++;
            PlaySound(rewardSound);
            Haptics.Tap();
            if (wireLinked < ArcadeRules.WireColors) return;
            wireBoards++;
            Celebrate();
            if (wireBoards >= ArcadeRules.WireBoards) { FinishWireRun(); return; }
            wireNextBoardAt = Time.unscaledTime + 0.5f;
        }

        private static void DrawWire(Image line, Vector2 from, Vector2 to, Color color)
        {
            Vector2 d = to - from;
            RectTransform rect = line.rectTransform;
            rect.anchoredPosition = (from + to) * 0.5f;
            rect.sizeDelta = new Vector2(d.magnitude, 18f);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            line.color = color;
            line.gameObject.SetActive(true);
        }

        private void TickWireConnect(float dt)
        {
            if (wirePanel == null || !wirePanel.activeSelf) return;
            for (int i = 0; i < sockets.Length; i++)
            {
                Color baseColor = WireColors[socketColors[i]];
                bool flash = i == wireFlashSocket && Time.unscaledTime - wireFlashAt < 0.4f;
                sockets[i].GetComponent<Image>().color = flash ? (Mathf.Repeat(Time.unscaledTime * 10f, 1f) < 0.5f ? Color.white : new Color(0.93f, 0.33f, 0.30f)) : baseColor;
            }
            if (!wireRunning) return;
            wireElapsed += dt;
            if (wireNextBoardAt > 0f && Time.unscaledTime >= wireNextBoardAt) NewWireBoard();
            if (wireElapsed >= ArcadeRules.WireSeconds) FinishWireRun();
            else if (Time.frameCount % 6 == 0) RefreshWireConnect();
        }

        private void FinishWireRun()
        {
            wireRunning = false;
            save.bestWire = Math.Max(save.bestWire, wireBoards);
            PayArcade(ArcadeRules.WireRewardSeconds(wireBoards), ArcadeRules.WireRewardDiamonds(wireBoards), out string line);
            wireResult = AT("board") + " " + wireBoards + "/" + ArcadeRules.WireBoards + "  •  " + line;
            Debug.Log("[Oyun salonu] Kablo Bağla: " + wireBoards);
            RefreshWireConnect();
        }

        private void RefreshWireConnect()
        {
            if (wirePanel == null || !wirePanel.activeSelf) return;
            DateTime now = DateTime.UtcNow;
            labels["wireTitle"].text = AT("wire").ToUpper(save.language == "tr" ? TrCulture : System.Globalization.CultureInfo.InvariantCulture);
            labels["wireHint"].text = AT("wireHint");
            float left = Mathf.Max(0f, ArcadeRules.WireSeconds - wireElapsed);
            labels["wireStatus"].text = AT("time") + " " + Mathf.CeilToInt(wireRunning ? left : ArcadeRules.WireSeconds) + "  •  " + AT("board") + " " + wireBoards + "/" + ArcadeRules.WireBoards + "  •  " + AT("best") + " " + save.bestWire;
            labels["wireResult"].text = wireResult;
            int free = ArcadeRules.FreeLeft(save, ArcadeRules.Wire, now), ads = ArcadeRules.AdLeft(save, ArcadeRules.Wire, now);
            labels["wirePlay"].text = AT("start") + "  (" + PlaysText(free, ads) + ")";
            buttons["wirePlay"].interactable = !wireRunning && (free > 0 || (ads > 0 && AdService.RewardedReady));
            labels["wireClose"].text = T("continue");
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
            while ((AnyPanelOpen() || ArcadePanelOpen()) && waited < 120f) { waited += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            if (LoginCalendar.TodayIndex(save, DateTime.UtcNow) >= 0 && !AnyPanelOpen()) OpenLoginCalendar();
        }

        private void TickArcade(float dt)
        {
            TickArcadeHud();
            TickShopTabBadge();
            TickScrewRush(dt);
            TickWireConnect(dt);
            if (miniGamePanel != null && miniGamePanel.activeSelf) DialTick();
        }

        private void RefreshArcadeUi()
        {
            RefreshArcade();
            RefreshScrewRush();
            RefreshWireConnect();
            RefreshLoginCalendar();
            if (labels.ContainsKey("miniGameLink")) labels["miniGameLink"].text = AT("hall") + "  •  " + FreePlaysEverywhere() + " " + AT("free").ToLowerInvariant();
        }

        // ---------- icons ----------

        private static Sprite GaugeSprite()
        {
            if (gaugeSprite != null) return gaugeSprite;
            gaugeSprite = SmoothSprite(96, (x, y) =>
            {
                float dx = x - 48f, dy = y - 42f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                bool arc = d >= 30f && d <= 40f && (angle > -30f || angle < -150f);
                float t = Mathf.Clamp01((dx * 0.55f + dy * 0.83f) / 30f);
                float nx = x - (48f + 0.55f * 30f * t), ny = y - (42f + 0.83f * 30f * t);
                bool needle = nx * nx + ny * ny < 16f;
                return arc || needle || d < 7f;
            });
            return gaugeSprite;
        }

        private static Sprite ScrewSprite()
        {
            if (screwSprite != null) return screwSprite;
            screwSprite = SmoothSprite(96, (x, y) =>
            {
                float dx = x - 48f, dy = y - 48f, d = Mathf.Sqrt(dx * dx + dy * dy);
                bool head = d <= 44f;
                bool slotA = Mathf.Abs(dx) < 5f && d < 28f;
                bool slotB = Mathf.Abs(dy) < 5f && d < 28f;
                bool rim = d > 38f && d < 40.5f;
                return head && !slotA && !slotB && !rim;
            });
            return screwSprite;
        }

        private static Sprite PlugSprite()
        {
            if (plugSprite != null) return plugSprite;
            plugSprite = SmoothSprite(96, (x, y) =>
            {
                bool body = x >= 26f && x <= 70f && y >= 24f && y <= 62f && !(Mathf.Abs(x - 48f) > 16f && y < 32f);
                bool prongs = y >= 62f && y <= 84f && (Mathf.Abs(x - 38f) < 4f || Mathf.Abs(x - 58f) < 4f);
                bool cable = x >= 44f && x <= 52f && y >= 6f && y < 24f;
                return body || prongs || cable;
            });
            return plugSprite;
        }

        private static Sprite CardsSprite()
        {
            if (cardsSprite != null) return cardsSprite;
            cardsSprite = SmoothSprite(96, (x, y) =>
            {
                bool back = x >= 14f && x <= 56f && y >= 22f && y <= 80f && !(x >= 19f && x <= 51f && y >= 27f && y <= 75f);
                bool front = x >= 40f && x <= 82f && y >= 14f && y <= 72f;
                bool mark = (x - 61f) * (x - 61f) + (y - 43f) * (y - 43f) < 64f;
                return back || (front && !mark);
            });
            return cardsSprite;
        }

        private static Sprite CalendarSprite()
        {
            if (calendarSprite != null) return calendarSprite;
            calendarSprite = SmoothSprite(96, (x, y) =>
            {
                bool frame = x >= 14f && x <= 82f && y >= 12f && y <= 76f;
                bool inner = x >= 20f && x <= 76f && y >= 18f && y <= 60f;
                bool rings = (Mathf.Abs(x - 32f) < 4f || Mathf.Abs(x - 64f) < 4f) && y >= 68f && y <= 86f;
                bool cells = inner && ((int)((x - 20f) / 14f) + (int)((y - 18f) / 14f)) % 2 == 0;
                return (frame && !inner) || rings || cells;
            });
            return calendarSprite;
        }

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
