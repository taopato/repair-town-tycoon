using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // "Lucky Chests": three chests shuffle, the player picks one and keeps its prize; then the other two open too.
    public sealed partial class RepairTownGame
    {
        private enum LuckyPhase { Idle, Shuffling, Picking, Opening, Done }
        private const int LuckyCount = LuckyChestRules.ChestCount;
        private const float LuckyChestY = -10f, LuckyLidRest = 74f, LuckySwapTime = 0.6f;
        private static readonly float[] LuckySlotX = { -230f, 0f, 230f };
        private GameObject luckyPanel;
        private readonly RectTransform[] luckyChests = new RectTransform[LuckyCount];
        private readonly RectTransform[] luckyLids = new RectTransform[LuckyCount];
        private readonly RectTransform[] luckyGlows = new RectTransform[LuckyCount];
        private readonly RectTransform[] luckyPrizes = new RectTransform[LuckyCount];
        private readonly Image[] luckyBodyImages = new Image[LuckyCount];
        private readonly Image[] luckyLidImages = new Image[LuckyCount];
        private readonly Image[] luckyPrizeImages = new Image[LuckyCount];
        private readonly Text[] luckyPrizeTexts = new Text[LuckyCount];
        private readonly Button[] luckyButtons = new Button[LuckyCount];
        private readonly int[] luckySlot = new int[LuckyCount];
        private int[] luckyDeal = new int[LuckyCount];
        private LuckyPhase luckyPhase;
        private float luckyTime;
        private int luckyPicked = -1, luckySwapA, luckySwapB, luckySwaps;
        private bool luckyCheered;
        private string luckyResult = "";

        private void BuildLuckyChestsPanel()
        {
            luckyPanel = ModalCard("Lucky chests", new Vector2(760f, 1000f), out Transform card);
            luckyPanel.AddComponent<PanelPop>();
            AddModalHeader(card, new Vector2(0f, 445f), new Vector2(720f, 92f));
            ModalLabel("luckyTitle", new Vector2(0f, 445f), new Vector2(600f, 62f), 37, Color.white, card);
            StyleRibbonHeader(card, new Color(0.85f, 0.58f, 0.18f));
            MakeButton("luckyX", "×", new Vector2(318f, 445f), new Vector2(64f, 56f), CloseLuckyChests, false, Coral, false, card);
            ModalLabel("luckyHint", new Vector2(0f, 370f), new Vector2(680f, 56f), 23, Road, card);
            UiBlock(card, "Lucky odds", new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(680f, 180f), SideCardWhite);
            ModalLabel("luckyOdds", new Vector2(0f, 314f), new Vector2(640f, 34f), 20, Road, card);
            for (int prize = 0; prize < LuckyChestRules.OddsPercent.Length; prize++)
            {
                float x = -225f + prize * 225f;
                float icon = prize == LuckyChestRules.BigGold ? 66f : 54f;
                SideImage(card, "Lucky odds icon", new Vector2(x, 264f), new Vector2(icon, icon), PrizeSprite(prize), PrizeColor(prize));
                ModalLabel("luckyOdds" + prize, new Vector2(x, 202f), new Vector2(215f, 60f), 22, Navy, card);
            }
            for (int i = 0; i < LuckyCount; i++)
            {
                int index = i;
                luckyButtons[i] = SideTapTarget(card, "Lucky chest", new Vector2(LuckySlotX[i], LuckyChestY), new Vector2(215f, 220f), () => PickLuckyChest(index));
                RectTransform root = luckyButtons[i].GetComponent<RectTransform>();
                luckyChests[i] = root;
                luckyGlows[i] = SideImage(root, "Glow", new Vector2(0f, 20f), new Vector2(250f, 250f), DiscSprite(), new Color(1f, 0.85f, 0.35f, 0.45f));
                luckyBodyImages[i] = SideImage(root, "Body", new Vector2(0f, -30f), new Vector2(200f, 125f), ChestArt.Body(0), Color.white).GetComponent<Image>();
                luckyLids[i] = SideImage(root, "Lid", new Vector2(0f, LuckyLidRest), new Vector2(200f, 88f), ChestArt.Lid(0), Color.white);
                luckyLidImages[i] = luckyLids[i].GetComponent<Image>();
                luckyPrizes[i] = SideImage(root, "Prize", Vector2.zero, new Vector2(86f, 86f), CoinSprite(), Color.white);
                luckyPrizeImages[i] = luckyPrizes[i].GetComponent<Image>();
                ModalLabel("luckyPrizeText" + i, new Vector2(0f, -122f), new Vector2(225f, 52f), 24, Navy, root);
                luckyPrizeTexts[i] = labels["luckyPrizeText" + i];
            }
            ModalLabel("luckyStatus", new Vector2(0f, -195f), new Vector2(680f, 64f), 28, Navy, card);
            MakeButton("luckyPlay", "", new Vector2(0f, -285f), new Vector2(560f, 80f), PlayLuckyChests, false, Teal, false, card);
            MakeButton("luckyClose", "", new Vector2(0f, -378f), new Vector2(560f, 66f), CloseLuckyChests, false, Coral, false, card);
            ModalLabel("luckyLimits", new Vector2(0f, -452f), new Vector2(680f, 40f), 20, Road, card);
            ResetLuckyBoard();
        }

        private void OpenLuckyChests()
        {
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (!LuckyRoundLive())
            {
                luckyPhase = LuckyPhase.Idle;
                luckyResult = "";
                ResetLuckyBoard();
            }
            luckyPanel.SetActive(true);
            luckyPanel.transform.SetAsLastSibling();
            RefreshLuckyUi();
        }

        // Closing before a pick opens a random chest, so a used play is never lost.
        private void CloseLuckyChests()
        {
            if (LuckyRoundLive())
            {
                GrantLuckyPrize(UnityEngine.Random.Range(0, LuckyCount));
                Notice(luckyResult);
            }
            luckyPhase = LuckyPhase.Idle;
            luckyPanel.SetActive(false);
            RefreshAll();
        }

        private bool LuckyRoundLive() { return luckyPhase == LuckyPhase.Shuffling || luckyPhase == LuckyPhase.Picking; }

        private void PlayLuckyChests()
        {
            if (LuckyRoundLive() || luckyPhase == LuckyPhase.Opening) return;
            StartSidePlay(fromAd => LuckyChestRules.UsePlay(save, DateTime.UtcNow, fromAd), () => LuckyChestRules.AdPlaysLeft(save, DateTime.UtcNow), BeginLuckyRound);
        }

        private void BeginLuckyRound()
        {
            ResetLuckyBoard();
            luckyDeal = LuckyChestRules.Deal(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value);
            for (int i = 0; i < LuckyCount; i++)
            {
                luckyPrizeImages[i].sprite = PrizeSprite(luckyDeal[i]);
                luckyPrizeImages[i].color = PrizeColor(luckyDeal[i]);
            }
            luckyResult = "";
            luckyPicked = -1;
            luckySwaps = 0;
            luckyPhase = LuckyPhase.Shuffling;
            NextLuckySwap();
            MarkSaveDirty();
            RefreshLuckyUi();
        }

        private void ResetLuckyBoard()
        {
            for (int i = 0; i < LuckyCount; i++)
            {
                luckySlot[i] = i;
                luckyChests[i].anchoredPosition = new Vector2(LuckySlotX[i], LuckyChestY);
                luckyChests[i].localScale = Vector3.one;
                luckyChests[i].localRotation = Quaternion.identity;
                luckyBodyImages[i].color = Color.white;
                luckyLidImages[i].color = Color.white;
                luckyButtons[i].interactable = false;
                SetLuckyOpen(i, 0f, false);
            }
        }

        private void NextLuckySwap()
        {
            int a, b;
            do
            {
                a = UnityEngine.Random.Range(0, LuckyCount);
                b = (a + UnityEngine.Random.Range(1, LuckyCount)) % LuckyCount;
            }
            while (luckySwaps > 0 && ((a == luckySwapA && b == luckySwapB) || (a == luckySwapB && b == luckySwapA)));
            luckySwapA = a;
            luckySwapB = b;
            luckyTime = 0f;
        }

        private void PickLuckyChest(int index)
        {
            if (luckyPhase != LuckyPhase.Picking) return;
            Haptics.Tap();
            GrantLuckyPrize(index);
            luckyPhase = LuckyPhase.Opening;
            luckyTime = 0f;
            luckyCheered = false;
            luckyChests[index].SetAsLastSibling();
            RefreshLuckyUi();
        }

        // The prize is paid and saved at the pick; the animation only shows it.
        private void GrantLuckyPrize(int index)
        {
            luckyPicked = index;
            int prize = luckyDeal[index];
            int minutes = LuckyChestRules.PrizeGoldMinutes(prize);
            long coins = minutes > 0 ? Math.Max(25, TimeSkipCoins(minutes * 60d)) : 0;
            int diamonds = LuckyChestRules.PrizeDiamonds(prize);
            PlayerProfileStats.CreditCoins(save, coins);
            save.diamonds += diamonds;
            luckyResult = SideRewardText(coins, diamonds);
            for (int i = 0; i < LuckyCount; i++)
            {
                luckyButtons[i].interactable = false;
                luckyChests[i].localRotation = Quaternion.identity;
                luckyPrizeTexts[i].text = i == index ? luckyResult : GT("luckyPrize" + luckyDeal[i]);
                luckyPrizeTexts[i].color = i == index ? Navy : Road;
            }
            Save();
            Debug.Log("[Yan oyun] Şanslı sandık açıldı: ödül " + prize + ", " + coins + " altın, " + diamonds + " elmas");
            RefreshAll();
        }

        private void TickLuckyChests(float dt)
        {
            luckyTime += dt;
            switch (luckyPhase)
            {
                case LuckyPhase.Shuffling:
                    TickLuckyShuffle();
                    break;
                case LuckyPhase.Picking:
                    for (int i = 0; i < LuckyCount; i++)
                        luckyChests[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 5f + i * 1.7f) * 3f);
                    break;
                case LuckyPhase.Opening:
                    TickLuckyOpening();
                    break;
                case LuckyPhase.Done:
                    if (luckyPicked < 0) break;
                    luckyGlows[luckyPicked].localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 20f);
                    luckyGlows[luckyPicked].localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 3f));
                    break;
            }
        }

        // Two swaps of 0.6 s: one chest arcs over, the other ducks under.
        private void TickLuckyShuffle()
        {
            float k = Mathf.Clamp01(luckyTime / LuckySwapTime);
            float e = Mathf.SmoothStep(0f, 1f, k);
            float arc = Mathf.Sin(k * Mathf.PI);
            int from = luckySlot[luckySwapA], to = luckySlot[luckySwapB];
            luckyChests[luckySwapA].anchoredPosition = new Vector2(Mathf.Lerp(LuckySlotX[from], LuckySlotX[to], e), LuckyChestY + arc * 60f);
            luckyChests[luckySwapB].anchoredPosition = new Vector2(Mathf.Lerp(LuckySlotX[to], LuckySlotX[from], e), LuckyChestY - arc * 40f);
            if (k < 1f) return;
            luckySlot[luckySwapA] = to;
            luckySlot[luckySwapB] = from;
            luckySwaps++;
            if (luckySwaps < 2) { NextLuckySwap(); return; }
            luckyPhase = LuckyPhase.Picking;
            foreach (Button chest in luckyButtons) chest.interactable = true;
            RefreshLuckyUi();
        }

        // Picked chest shakes and pops (0-0.75 s), the other two open at 1.1-1.5 s.
        private void TickLuckyOpening()
        {
            int picked = luckyPicked;
            float shake = luckyTime < 0.35f ? Mathf.Sin(luckyTime * 60f) * 6f * (luckyTime / 0.35f) : 0f;
            luckyChests[picked].anchoredPosition = new Vector2(LuckySlotX[luckySlot[picked]] + shake, LuckyChestY);
            luckyChests[picked].localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(luckyTime / 0.35f));
            if (luckyTime >= 0.35f && !luckyCheered)
            {
                luckyCheered = true;
                Celebrate();
                PlaySound(purchaseSound);
            }
            SetLuckyOpen(picked, (luckyTime - 0.35f) / 0.4f, true);
            for (int i = 0; i < LuckyCount; i++)
                if (i != picked) SetLuckyOpen(i, (luckyTime - 1.1f) / 0.4f, false);
            if (luckyTime < 1.5f) return;
            luckyPhase = LuckyPhase.Done;
            RefreshLuckyUi();
        }

        // k: 0 closed, 1 open; the lid flies off and the prize rises out of the chest.
        private void SetLuckyOpen(int i, float k, bool picked)
        {
            k = Mathf.Clamp01(k);
            float lift = picked ? 1f : 0.75f;
            luckyLids[i].anchoredPosition = new Vector2(-45f * k * lift, LuckyLidRest + 80f * k * lift);
            luckyLids[i].localRotation = Quaternion.Euler(0f, 0f, 28f * k * lift);
            luckyPrizes[i].gameObject.SetActive(k > 0f);
            luckyPrizes[i].anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 62f, Mathf.SmoothStep(0f, 1f, k)));
            luckyPrizes[i].localScale = Vector3.one * Mathf.SmoothStep(0.2f, picked ? 1.1f : 0.85f, k);
            luckyPrizeTexts[i].gameObject.SetActive(k >= 1f);
            luckyGlows[i].gameObject.SetActive(picked && k > 0f);
            if (picked) luckyGlows[i].localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, k);
            if (picked || k <= 0f) return;
            luckyBodyImages[i].color = luckyLidImages[i].color = new Color(0.80f, 0.80f, 0.80f);
        }

        private void RefreshLuckyUi()
        {
            if (luckyPanel == null) return;
            DateTime now = DateTime.UtcNow;
            int free = LuckyChestRules.FreePlaysLeft(save, now);
            int ads = LuckyChestRules.AdPlaysLeft(save, now);
            bool tr = save.language == "tr";
            labels["luckyTitle"].text = GT("luckyTitle");
            labels["luckyHint"].text = GT("luckyHint");
            labels["luckyOdds"].text = GT("luckyOdds");
            for (int prize = 0; prize < LuckyChestRules.OddsPercent.Length; prize++)
            {
                int odds = LuckyChestRules.OddsPercent[prize];
                labels["luckyOdds" + prize].text = GT("luckyPrize" + prize) + "\n" + (tr ? "%" + odds : odds + "%");
            }
            labels["luckyStatus"].text = luckyPhase == LuckyPhase.Shuffling ? GT("luckyShuffle") : luckyPhase == LuckyPhase.Picking ? GT("luckyPick") : luckyResult;
            labels["luckyPlay"].text = SidePlayCaption(free, ads);
            bool busy = LuckyRoundLive() || luckyPhase == LuckyPhase.Opening;
            buttons["luckyPlay"].interactable = !busy && (free > 0 || (ads > 0 && AdService.RewardedReady));
            labels["luckyClose"].text = GT("close");
            labels["luckyLimits"].text = GT("luckyLimits");
        }
    }
}
