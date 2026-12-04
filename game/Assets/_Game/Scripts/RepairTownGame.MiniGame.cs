using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // "Quick Fix": three taps against a sweeping marker; the reward is a time skip in coins.
    public sealed partial class RepairTownGame
    {
        private const float MiniBarWidth = 600f;
        private GameObject miniGamePanel;
        private RectTransform miniZone;
        private RectTransform miniMarker;
        private readonly Image[] miniDots = new Image[MiniGameRules.Rounds];
        private bool miniRunning;
        private bool miniAdPending;
        private int miniRewardMultiplier = 1;
        private int miniRound;
        private int miniHits;
        private int miniSeries;
        private int miniScore;
        private int miniDeviceSeed;
        private float miniRoundSeconds;
        private bool wheelTestMode;
        private bool wheelTestPassed;
        private AudioClip miniMissTone;
        private readonly AudioClip[] miniHitTones = new AudioClip[MiniGameRules.Rounds];
        private float miniTime;
        private float miniZoneStart;
        private float miniMarkerValue;
        private string miniResult = "";

        private void BuildMiniGamePanel()
        {
            miniMissTone = CreateTone("Wheel miss", 170f, 100f, 0.16f);
            for (int i = 0; i < miniHitTones.Length; i++)
                miniHitTones[i] = CreateTone("Wheel hit " + i, 520f + i * 110f, 780f + i * 130f, 0.18f);
            miniGamePanel = ModalCard("Master wheel", new Vector2(760f, 800f), out Transform card);
            AddModalHeader(card, new Vector2(0f, 330f), new Vector2(720f, 100f));
            ModalLabel("miniTitle", new Vector2(0f, 330f), new Vector2(640f, 65f), 37, Color.white, card);
            ModalLabel("miniHint", new Vector2(0f, 240f), new Vector2(680f, 70f), 23, Road, card);
            RectTransform bar = UiBlock(card, "Quick fix bar", new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(MiniBarWidth, 60f), Navy);
            miniZone = UiBlock(bar, "Green zone", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(100f, 52f), new Color(0.30f, 0.80f, 0.52f));
            miniZone.pivot = new Vector2(0f, 0.5f);
            miniMarker = UiBlock(bar, "Marker", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(14f, 86f), Color.white);
            for (int i = 0; i < miniDots.Length; i++)
            {
                RectTransform dot = UiBlock(card, "Round dot", new Vector2(0.5f, 0.5f), new Vector2(-60f + i * 60f, 50f), new Vector2(38f, 38f), new Color(0.80f, 0.78f, 0.70f));
                miniDots[i] = dot.GetComponent<Image>();
                miniDots[i].sprite = MobileIconFactory.Circle();
            }
            MakeButton("miniTap", "", new Vector2(0f, -70f), new Vector2(480f, 110f), MiniTap, false, Gold, false, card);
            ModalLabel("miniResult", new Vector2(0f, -170f), new Vector2(680f, 60f), 27, Navy, card);
            MakeButton("miniPlay", "", new Vector2(0f, -250f), new Vector2(560f, 72f), StartMiniGame, false, Teal, false, card);
            MakeButton("miniClose", "", new Vector2(0f, -340f), new Vector2(560f, 64f), () => { miniRunning = false; miniGamePanel.SetActive(false); }, false, Coral, false, card);
        }

        private static RectTransform UiBlock(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            GameObject block = new GameObject(name, typeof(RectTransform), typeof(Image));
            block.transform.SetParent(parent, false);
            RectTransform rect = block.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = block.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private void OpenMiniGame()
        {
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (arcadeCornerPanel != null) arcadeCornerPanel.SetActive(false);
            miniRunning = false;
            miniResult = "";
            miniGamePanel.SetActive(true);
            RefreshAll();
        }

        private void StartMiniGame()
        {
            if (miniRunning || miniAdPending) return;
            DateTime now = DateTime.UtcNow;
            if (MiniGameRules.UsePlay(save, now, false)) { miniRewardMultiplier = 1; Save(); BeginMiniRun(); return; }
            if (MiniGameRules.AdPlaysLeft(save, now) <= 0) { Notice(T("miniNoPlays")); return; }
            miniAdPending = true;
            RefreshMiniGameUi();
            ShowTrackedRewardedAd(earned =>
            {
                miniAdPending = false;
                if (!earned) Notice(T("adNoReward"));
                else if (MiniGameRules.UsePlay(save, DateTime.UtcNow, true))
                {
                    miniRewardMultiplier = 2;
                    Save();
                    miniGamePanel.SetActive(true);
                    miniGamePanel.transform.SetAsLastSibling();
                    BeginMiniRun();
                }
                RefreshMiniGameUi();
            });
        }

        private void BeginMiniRun()
        {
            miniRunning = true;
            miniRound = 0;
            miniHits = 0;
            miniSeries = 0;
            miniScore = 0;
            miniDeviceSeed = UnityEngine.Random.Range(0, WheelDevices.Length);
            miniPerfects = 0;
            miniTime = 0f;
            miniResult = "";
            foreach (Image dot in miniDots) dot.color = new Color(0.80f, 0.78f, 0.70f);
            NewMiniZone();
            MarkSaveDirty();
            RefreshAll();
        }

        private void NewMiniZone()
        {
            float width = MiniGameRules.ZoneWidth(miniRound);
            miniZoneStart = UnityEngine.Random.Range(0.08f, 0.92f - width);
            miniZone.anchoredPosition = new Vector2(miniZoneStart * MiniBarWidth, 0f);
            miniZone.sizeDelta = new Vector2(width * MiniBarWidth, 52f);
            miniTime = UnityEngine.Random.value;
            miniMarkerValue = Mathf.PingPong(miniTime, 1f);
            miniRoundSeconds = MiniGameRules.SecondsPerRound;
            DialSetZone();
        }

        private void MiniTap() => ScoreWheelRound(false);

        private void ScoreWheelRound(bool timedOut)
        {
            if (!miniRunning) return;
            bool hit = !timedOut && MiniGameRules.Hit(miniMarkerValue, miniZoneStart, miniRound);
            float zone = MiniGameRules.ZoneWidth(miniRound);
            bool perfect = hit && Mathf.Abs(miniMarkerValue - (miniZoneStart + zone * 0.5f)) <= zone * 0.15f;
            if (hit)
            {
                miniHits++;
                miniSeries++;
                miniScore += miniSeries * (perfect ? 2 : 1);
                PlaySound(miniHitTones[miniSeries - 1]);
                if (perfect) Celebrate();
            }
            else
            {
                miniSeries = 0;
                PlaySound(miniMissTone);
            }
            DialFeedback(hit, perfect);
            miniDots[miniRound].color = perfect ? new Color(1f, 0.80f, 0.20f) : hit ? new Color(0.30f, 0.80f, 0.52f) : new Color(0.93f, 0.44f, 0.33f);
            miniRound++;
            if (miniRound >= MiniGameRules.Rounds) FinishMiniRun();
            else
            {
                NewMiniZone();
                RefreshMiniGameUi();
            }
        }

        private void FinishMiniRun()
        {
            miniRunning = false;
            long coins = Math.Max(25, TimeSkipCoins(MiniGameRules.RewardSeconds(miniHits))) * miniRewardMultiplier;
            coins += coins * Math.Max(0, miniScore - miniHits) / 16;
            // Three perfect hits add a diamond.
            int diamonds = (MiniGameRules.RewardDiamonds(miniHits) + (miniPerfects >= MiniGameRules.Rounds ? 1 : 0)) * miniRewardMultiplier;
            PlayerProfileStats.CreditCoins(save, coins);
            save.diamonds += diamonds;
            PlaySound(purchaseSound);
            miniResult = miniScore + (save.language == "tr" ? " PUAN" : " POINTS") + "  ·  +" + coins.ToString("N0") + " " + T("coins") + (diamonds > 0 ? "  +" + diamonds + " " + T("diamonds") : "");
            if (miniPerfects >= 2 && UnityEngine.Random.value < 0.20f)
            {
                AddChest(BoxRules.Iron, quiet: true);
                miniResult += save.language == "tr" ? "  ·  Demir sandık" : "  ·  Iron chest";
            }
            FlyCoins(shops[0].center + Vector3.up * 1.6f);
            Save();
            RefreshAll();
        }

        // Coins the shops would earn live in this many seconds. Not capped like offline income: a "5 hours of gold"
        // chest or a 24-hour gold pack pays its full time.
        private long TimeSkipCoins(double seconds)
        {
            if (seconds <= 0d) return 0;
            EnsureOfflineTuning();
            ShopSave[] states = { save.appliances, save.phones, save.computers, save.bicycles };
            double perSecond = 0d;
            for (int i = 0; i < states.Length; i++) perSecond += RegisterRules.IncomePerSecond(i, states[i], offlineTuning[i]);
            return CityRules.ScaleReward((long)Math.Floor(perSecond * seconds), save.cityIndex);
        }

        private void TickMiniGame(float dt)
        {
            if (!miniRunning || miniGamePanel == null || !miniGamePanel.activeSelf) return;
            miniRoundSeconds -= dt;
            if (miniRoundSeconds <= 0f) { ScoreWheelRound(true); return; }
            miniTime += dt * MiniGameRules.Speed(miniRound);
            miniMarkerValue = Mathf.PingPong(miniTime, 1f);
            miniMarker.anchoredPosition = new Vector2(miniMarkerValue * MiniBarWidth, 0f);
        }

        private System.Collections.IEnumerator RunWheelTest(bool quit = true)
        {
            DateTime now = DateTime.UtcNow;
            save.miniGameDayUtcTicks = 0;
            long startCoins = save.coins;
            int startDiamonds = save.diamonds;
            OpenMiniGame();
            buttons["miniPlay"].onClick.Invoke();
            bool started = miniRunning && MiniGameRules.FreePlaysLeft(save, now) == 2;
            Sprite first = dialDevice.GetComponent<Image>().sprite;
            miniMarkerValue = miniZoneStart + MiniGameRules.ZoneWidth(0) * 0.5f;
            buttons["miniTap"].onClick.Invoke();
            Sprite second = dialDevice.GetComponent<Image>().sprite;
            miniMarkerValue = miniZoneStart + MiniGameRules.ZoneWidth(1) * 0.5f;
            buttons["miniTap"].onClick.Invoke();
            Sprite third = dialDevice.GetComponent<Image>().sprite;
            bool devices = first != second && second != third && first != third;

            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            yield return new WaitForEndOfFrame();
            bool shot = CaptureFrame(System.IO.Path.Combine(folder, "v37-master-wheel.png"));

            miniMarkerValue = miniZoneStart + MiniGameRules.ZoneWidth(2) * 0.5f;
            buttons["miniTap"].onClick.Invoke();
            bool paid = !miniRunning && miniScore == 12 && save.coins > startCoins && save.diamonds >= startDiamonds + 3;
            long paidCoins = save.coins;
            MiniTap();
            paid &= save.coins == paidCoins;
            bool limits = MiniGameRules.UsePlay(save, now, false) && MiniGameRules.UsePlay(save, now, false)
                && !MiniGameRules.UsePlay(save, now, false) && MiniGameRules.UsePlay(save, now, true)
                && !MiniGameRules.UsePlay(save, now, true) && MiniGameRules.FreePlaysLeft(save, now.AddDays(1)) == 3;
            bool pass = started && devices && paid && limits && shot;
            Debug.Log((pass ? "PASS" : "FAIL") + " wheel-test: started=" + started + " different devices=" + devices
                + " payment=" + paid + " limits=" + limits + " frame=" + shot);
            wheelTestPassed = pass;
            miniGamePanel.SetActive(false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            if (quit) Application.Quit(pass ? 0 : 1);
        }

        private void RefreshMiniGameUi()
        {
            if (miniGamePanel == null) return;
            DateTime now = DateTime.UtcNow;
            int free = MiniGameRules.FreePlaysLeft(save, now);
            int ads = MiniGameRules.AdPlaysLeft(save, now);
            labels["miniGameLink"].text = T("arcadeCorner");
            labels["miniTitle"].text = T("miniTitle");
            labels["miniHint"].text = T("miniHint");
            labels["miniTap"].text = T("miniTap");
            buttons["miniTap"].interactable = miniRunning;
            labels["miniResult"].text = miniRunning
                ? (save.language == "tr" ? "Seri ×" : "Streak ×") + Mathf.Max(1, miniSeries) + "  ·  " + miniScore
                : miniResult;
            labels["miniPlay"].text = free > 0 ? T("miniPlayFree") + "  (" + free + ")" : ads > 0 ? T("miniPlayAd") : T("miniNoPlays");
            buttons["miniPlay"].interactable = !miniRunning && !miniAdPending && (free > 0 || (ads > 0 && AdService.RewardedReady));
            labels["miniClose"].text = T("continue");
        }
    }
}
