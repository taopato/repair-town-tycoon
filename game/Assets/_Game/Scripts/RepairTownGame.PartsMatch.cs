using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // "Parts Match": memory game with 12 tool cards; the pairs found in 45 seconds decide the reward.
    public sealed partial class RepairTownGame
    {
        private readonly Image[] matchPatterns = new Image[12];
        private static Sprite cardBackSprite;

        // Card back: a thin inner frame, diagonal stripes and a ring in the middle (tinted faint white).
        private static Sprite CardBackSprite()
        {
            if (cardBackSprite != null) return cardBackSprite;
            cardBackSprite = SmoothSprite(128, (x, y) =>
            {
                bool frame = (x > 8f && x < 120f && y > 8f && y < 120f) && !(x > 13f && x < 115f && y > 13f && y < 115f);
                bool inside = x > 18f && x < 110f && y > 18f && y < 110f;
                bool stripe = inside && Mathf.Repeat(x + y, 22f) < 5f;
                float d = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f));
                bool hole = d < 34f;
                return frame || (stripe && !hole);
            });
            return cardBackSprite;
        }

        private const int MatchCount = PartsMatchRules.Cards;
        private const float MatchFlipTime = 0.2f, MatchMissDelay = 0.65f, MatchPopTime = 0.5f, MatchBarWidth = 640f;
        private static readonly Color MatchBack = new Color(0.22f, 0.42f, 0.60f);
        private static readonly Color MatchFoundColor = new Color(0.84f, 0.95f, 0.86f);
        private GameObject matchPanel;
        private readonly RectTransform[] matchCards = new RectTransform[MatchCount];
        private readonly Image[] matchBacks = new Image[MatchCount];
        private readonly RectTransform[] matchIconRects = new RectTransform[MatchCount];
        private readonly Image[] matchIcons = new Image[MatchCount];
        private readonly float[] matchFlip = new float[MatchCount];
        private readonly float[] matchPop = new float[MatchCount];
        private readonly bool[] matchShown = new bool[MatchCount];
        private readonly bool[] matchFound = new bool[MatchCount];
        private int[] matchDeck = new int[MatchCount];
        private RectTransform matchTimerFill;
        private bool matchRunning;
        private float matchTimeLeft = PartsMatchRules.TimeLimit, matchMissTimer, matchFinishTimer;
        private int matchFirst = -1, matchSecond = -1, matchMoves, matchPairs, matchShownSecond = -1;
        private string matchResult = "";

        private void BuildPartsMatchPanel()
        {
            matchPanel = ModalCard("Parts match", new Vector2(760f, 1100f), out Transform card);
            matchPanel.AddComponent<PanelPop>();
            AddModalHeader(card, new Vector2(0f, 490f), new Vector2(720f, 92f));
            ModalLabel("matchTitle", new Vector2(0f, 490f), new Vector2(600f, 62f), 37, Color.white, card);
            StyleRibbonHeader(card, new Color(0.30f, 0.62f, 0.42f));
            MakeButton("matchX", "×", new Vector2(318f, 490f), new Vector2(64f, 56f), ClosePartsMatch, false, Coral, false, card);
            ModalLabel("matchHint", new Vector2(0f, 415f), new Vector2(680f, 52f), 23, Road, card);
            ModalLabel("matchTimeText", new Vector2(-225f, 360f), new Vector2(220f, 48f), 28, Navy, card);
            ModalLabel("matchPairsText", new Vector2(0f, 360f), new Vector2(220f, 48f), 28, Navy, card);
            ModalLabel("matchMovesText", new Vector2(225f, 360f), new Vector2(220f, 48f), 28, Navy, card);
            RectTransform bar = UiBlock(card, "Match timer", new Vector2(0.5f, 0.5f), new Vector2(0f, 322f), new Vector2(MatchBarWidth, 18f), new Color(0.27f, 0.36f, 0.41f, 0.25f));
            matchTimerFill = UiBlock(bar, "Match timer fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(MatchBarWidth, 18f), Teal);
            matchTimerFill.pivot = new Vector2(0f, 0.5f);
            for (int i = 0; i < MatchCount; i++)
            {
                int index = i;
                Vector2 position = new Vector2(-252f + (i % PartsMatchRules.Columns) * 168f, 205f - (i / PartsMatchRules.Columns) * 185f);
                Button button = SideTapTarget(card, "Match card", position, new Vector2(150f, 170f), () => TapMatchCard(index));
                matchCards[i] = button.GetComponent<RectTransform>();
                matchBacks[i] = button.GetComponent<Image>();
                matchBacks[i].sprite = RoundedUiSprite();
                matchBacks[i].type = Image.Type.Sliced;
                Shadow shadow = button.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.04f, 0.10f, 0.15f, 0.26f);
                shadow.effectDistance = new Vector2(0f, -4f);
                matchPatterns[i] = SideImage(button.transform, "Card back pattern", Vector2.zero, new Vector2(132f, 152f), CardBackSprite(), new Color(1f, 1f, 1f, 0.22f)).GetComponent<Image>();
                matchIconRects[i] = SideImage(button.transform, "Part", Vector2.zero, new Vector2(104f, 104f), LogoArt.Emblem(LogoArt.Gear), Color.white);
                matchIcons[i] = matchIconRects[i].GetComponent<Image>();
            }
            ModalLabel("matchRewards", new Vector2(0f, -292f), new Vector2(690f, 56f), 20, Road, card);
            ModalLabel("matchResult", new Vector2(0f, -342f), new Vector2(680f, 50f), 27, Navy, card);
            MakeButton("matchPlay", "", new Vector2(0f, -408f), new Vector2(560f, 76f), PlayPartsMatch, false, Teal, false, card);
            MakeButton("matchClose", "", new Vector2(0f, -484f), new Vector2(560f, 60f), ClosePartsMatch, false, Coral, false, card);
            ModalLabel("matchLimits", new Vector2(0f, -530f), new Vector2(680f, 30f), 19, Road, card);
            ResetMatchBoard();
        }

        private void OpenPartsMatch()
        {
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (!matchRunning)
            {
                matchResult = "";
                matchTimeLeft = PartsMatchRules.TimeLimit;
                ResetMatchBoard();
            }
            matchPanel.SetActive(true);
            matchPanel.transform.SetAsLastSibling();
            RefreshMatchUi();
        }

        // Closing mid-run pays for the pairs found so far.
        private void ClosePartsMatch()
        {
            if (matchRunning)
            {
                FinishPartsMatch();
                Notice(matchResult);
            }
            matchPanel.SetActive(false);
            RefreshAll();
        }

        private void PlayPartsMatch()
        {
            if (matchRunning) return;
            StartSidePlay(fromAd => PartsMatchRules.UsePlay(save, DateTime.UtcNow, fromAd), () => PartsMatchRules.AdPlaysLeft(save, DateTime.UtcNow), BeginPartsMatch);
        }

        private void BeginPartsMatch()
        {
            matchDeck = PartsMatchRules.Deal(UnityEngine.Random.Range(int.MinValue, int.MaxValue), LogoArt.EmblemCount);
            ResetMatchBoard();
            matchRunning = true;
            matchTimeLeft = PartsMatchRules.TimeLimit;
            matchMoves = 0;
            matchPairs = 0;
            matchMissTimer = 0f;
            matchFinishTimer = 0f;
            matchShownSecond = -1;
            matchResult = "";
            MarkSaveDirty();
            RefreshMatchUi();
        }

        private void ResetMatchBoard()
        {
            matchFirst = matchSecond = -1;
            for (int i = 0; i < MatchCount; i++)
            {
                matchFlip[i] = 0f;
                matchPop[i] = 0f;
                matchShown[i] = false;
                matchFound[i] = false;
                ApplyMatchCard(i);
            }
            matchTimerFill.sizeDelta = new Vector2(MatchBarWidth * matchTimeLeft / PartsMatchRules.TimeLimit, 18f);
        }

        private void TapMatchCard(int index)
        {
            if (!matchRunning || matchFinishTimer > 0f || matchFound[index] || matchShown[index] || matchSecond >= 0) return;
            matchShown[index] = true;
            if (matchFirst < 0) { matchFirst = index; return; }
            matchSecond = index;
            matchMoves++;
            if (PartsMatchRules.IsMatch(matchDeck, matchFirst, matchSecond))
            {
                matchFound[matchFirst] = matchFound[matchSecond] = true;
                matchPop[matchFirst] = matchPop[matchSecond] = MatchPopTime;
                matchFirst = matchSecond = -1;
                matchPairs++;
                Haptics.Tap();
                PlaySound(rewardSound);
                if (matchPairs >= PartsMatchRules.Pairs) matchFinishTimer = 0.45f;
            }
            else matchMissTimer = MatchFlipTime + MatchMissDelay;
            RefreshMatchStats();
        }

        private void FinishPartsMatch()
        {
            matchRunning = false;
            matchMissTimer = 0f;
            matchFinishTimer = 0f;
            bool all = matchPairs >= PartsMatchRules.Pairs;
            long coins = Math.Max(25, TimeSkipCoins(PartsMatchRules.RewardSeconds(matchPairs)));
            int diamonds = PartsMatchRules.RewardDiamonds(matchPairs);
            PlayerProfileStats.CreditCoins(save, coins);
            save.diamonds += diamonds;
            for (int i = 0; i < MatchCount; i++) matchShown[i] = true;
            string head = all ? GT("matchAll") : matchTimeLeft <= 0f ? GT("matchTimeUp") : GT("matchPairs") + " " + matchPairs + "/" + PartsMatchRules.Pairs;
            matchResult = head + "  " + SideRewardText(coins, diamonds);
            if (all) Celebrate();
            PlaySound(purchaseSound);
            Save();
            Debug.Log("[Yan oyun] Parça eşle bitti: " + matchPairs + " çift, " + matchMoves + " hamle, " + coins + " altın, " + diamonds + " elmas");
            RefreshMatchUi();
            RefreshAll();
        }

        private void TickPartsMatch(float dt)
        {
            for (int i = 0; i < MatchCount; i++)
            {
                float target = matchShown[i] || matchFound[i] ? 1f : 0f;
                bool changed = matchFlip[i] != target || matchPop[i] > 0f;
                matchFlip[i] = Mathf.MoveTowards(matchFlip[i], target, dt / MatchFlipTime);
                matchPop[i] = Mathf.Max(0f, matchPop[i] - dt);
                if (changed) ApplyMatchCard(i);
            }
            if (!matchRunning) return;
            if (matchFinishTimer > 0f)
            {
                matchFinishTimer -= dt;
                if (matchFinishTimer <= 0f) FinishPartsMatch();
                return;
            }
            if (matchMissTimer > 0f)
            {
                matchMissTimer -= dt;
                if (matchMissTimer <= 0f)
                {
                    matchShown[matchFirst] = matchShown[matchSecond] = false;
                    matchFirst = matchSecond = -1;
                }
            }
            matchTimeLeft = Mathf.Max(0f, matchTimeLeft - dt);
            matchTimerFill.sizeDelta = new Vector2(MatchBarWidth * matchTimeLeft / PartsMatchRules.TimeLimit, 18f);
            if (matchTimeLeft <= 0f) { FinishPartsMatch(); return; }
            int seconds = Mathf.CeilToInt(matchTimeLeft);
            if (seconds == matchShownSecond) return;
            matchShownSecond = seconds;
            RefreshMatchStats();
        }

        // Flip: width shrinks to 0, the side swaps, width grows back; a found pair also bumps once.
        private void ApplyMatchCard(int i)
        {
            float flip = matchFlip[i];
            bool face = flip >= 0.5f;
            float pop = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(matchPop[i] / 0.3f) * Mathf.PI);
            matchCards[i].localScale = new Vector3(Mathf.Abs(1f - 2f * flip) * pop, pop, 1f);
            matchBacks[i].color = face ? (matchFound[i] ? MatchFoundColor : SideCardWhite) : MatchBack;
            matchIcons[i].sprite = LogoArt.Emblem(face ? matchDeck[i] : LogoArt.Gear);
            matchIcons[i].color = face ? LogoArt.MainColor(matchDeck[i]) : new Color(1f, 1f, 1f, 0.55f);
            if (matchPatterns[i] != null) matchPatterns[i].enabled = !face;
            matchIconRects[i].sizeDelta = face ? new Vector2(104f, 104f) : new Vector2(78f, 78f);
        }

        private void RefreshMatchStats()
        {
            labels["matchTimeText"].text = GT("matchTime") + " " + Mathf.CeilToInt(matchTimeLeft);
            labels["matchPairsText"].text = GT("matchPairs") + " " + matchPairs + "/" + PartsMatchRules.Pairs;
            labels["matchMovesText"].text = GT("matchMoves") + " " + matchMoves;
        }

        private void RefreshMatchUi()
        {
            if (matchPanel == null) return;
            DateTime now = DateTime.UtcNow;
            int free = PartsMatchRules.FreePlaysLeft(save, now);
            int ads = PartsMatchRules.AdPlaysLeft(save, now);
            labels["matchTitle"].text = GT("matchTitle");
            labels["matchHint"].text = GT("matchHint");
            labels["matchRewards"].text = GT("matchRewards");
            labels["matchResult"].text = matchResult;
            labels["matchPlay"].text = SidePlayCaption(free, ads);
            buttons["matchPlay"].interactable = !matchRunning && (free > 0 || (ads > 0 && AdService.RewardedReady));
            labels["matchClose"].text = GT("close");
            labels["matchLimits"].text = GT("matchLimits");
            RefreshMatchStats();
        }
    }
}
