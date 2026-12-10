using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private const float ConveyorDuration = 45f;
        private const int ConveyorDailyFree = 3, ConveyorDailyAd = 1;
        private static readonly Color32[] ConveyorColors =
        {
            new Color32(55, 132, 155, 255), new Color32(77, 144, 110, 255), new Color32(172, 118, 57, 255)
        };
        private GameObject arcadeCornerPanel, conveyorPanel;
        private GameObject arcadeCornerModel;
        private TextMesh arcadeCornerSign;
        private Vector3 arcadeCornerSpot;
        private Renderer[] arcadeCornerSurfaces;
        private MaterialPropertyBlock arcadeCornerTint;
        private RectTransform conveyorItem, conveyorSwipeArea;
        private Image conveyorDevice, conveyorSticker;
        private readonly RectTransform[] beltRibs = new RectTransform[7];
        private readonly Image[] conveyorBins = new Image[3];
        private bool conveyorRunning, conveyorAdPending, conveyorTestMode, conveyorRankPending;
        private int conveyorPointer = int.MinValue;
        private Vector2 conveyorPress;
        private int conveyorTarget, conveyorScore, conveyorStreak, conveyorSorted;
        private float conveyorRemaining, conveyorTravel, conveyorSlide;
        private Vector2 conveyorSlideStart, conveyorSlideEnd;
        private int conveyorFlashBin = -1;
        private float conveyorFlash;
        private string conveyorResult = "", conveyorRanks = "", conveyorFeedback = "";
        private Image conveyorTimeFill;

        private string ArcadeText(string tr, string en) => save.language == "tr" ? tr : en;

        private void BuildArcadeCorner()
        {
            ShopRuntime first = shops[0];
            arcadeCornerSpot = first.center + new Vector3(3.55f, 0f, -1.55f);
            arcadeCornerModel = PlaceSizedModel("KenneyFurniture/bench", "Workshop Corner bench",
                arcadeCornerSpot + Vector3.up * 0.42f, new Vector3(1.25f, 0.88f, 0.65f), 0f,
                first.building.transform, false, 0.18f);
            arcadeCornerSurfaces = arcadeCornerModel.GetComponentsInChildren<Renderer>();
            arcadeCornerTint = new MaterialPropertyBlock();
            arcadeCornerSign = WorldText(first.building.transform, arcadeCornerSpot + Vector3.up * 1.20f,
                T("arcadeCorner"), Teal, 1.65f, 0.24f);

            arcadeCornerPanel = ModalCard("Workshop Corner", new Vector2(780f, 650f), out Transform card);
            PanelHeader(card, "cornerTitle", 260f, Teal);
            MakeButton("cornerConveyor", "", new Vector2(0f, 132f), new Vector2(680f, 125f),
                OpenConveyor, false, Teal, false, card);
            MakeButton("cornerWheel", "", new Vector2(0f, -18f), new Vector2(680f, 125f),
                OpenMiniGame, false, Navy, false, card);
            MakeButton("cornerClose", "", new Vector2(0f, -237f), new Vector2(520f, 79f),
                () => arcadeCornerPanel.SetActive(false), false, Coral, false, card);
            arcadeCornerPanel.SetActive(false);
            BuildConveyorPanel();
        }

        private bool TryOpenArcadeCorner(Vector2 screen)
        {
            if (!FeatureEnabled(Feature.Arcade) || arcadeCornerModel == null || !arcadeCornerModel.activeInHierarchy || !cameraController.ZoomedIn || selectedShop != 0) return false;
            Vector3 projected = gameCamera.WorldToScreenPoint(arcadeCornerSpot + Vector3.up * 0.70f);
            float hitRadius = Mathf.Max(28f, Screen.width * 0.067f);
            if (projected.z <= 0f || Vector2.Distance(projected, screen) > hitRadius) return false;
            OpenArcadeCorner();
            return true;
        }

        private void OpenArcadeCorner()
        {
            if (!FeatureEnabled(Feature.Arcade)) return;
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            arcadeCornerPanel.SetActive(true);
            arcadeCornerPanel.transform.SetAsLastSibling();
            RefreshConveyorUi();
        }

        private void TickArcadeCorner()
        {
            if (arcadeCornerSign == null) return;
            bool enabled = FeatureEnabled(Feature.Arcade);
            SetVisible(arcadeCornerModel, enabled);
            SetVisible(arcadeCornerSign.gameObject, enabled);
            if (!enabled) return;
            arcadeCornerSign.text = T("arcadeCorner");
            arcadeCornerSign.transform.rotation = gameCamera.transform.rotation;
            bool ready = ConveyorPlaysLeft(false) > 0 || MiniGameRules.FreePlaysLeft(save, DateTime.UtcNow) > 0;
            Color color = ready ? Color.Lerp(Teal, Gold, 0.28f + Mathf.Sin(Time.unscaledTime * 2.5f) * 0.21f) : Teal;
            arcadeCornerSign.color = color;
            arcadeCornerTint.SetColor("_BaseColor", Color.Lerp(Color.white, color, 0.5f));
            foreach (Renderer surface in arcadeCornerSurfaces) surface.SetPropertyBlock(arcadeCornerTint);
        }

        private void BuildConveyorPanel()
        {
            conveyorPanel = ModalCard("Conveyor", new Vector2(820f, 1160f), out Transform card);
            PanelHeader(card, "conveyorTitle", 520f, Teal);
            ModalLabel("conveyorHint", new Vector2(0f, 419f), new Vector2(700f, 86f), 29, Navy, card);
            ModalLabel("conveyorMeter", new Vector2(0f, 341f), new Vector2(678f, 58f), 29, Navy, card);
            RectTransform belt = UiBlock(card, "Belt", new Vector2(0.5f, 0.5f), new Vector2(0f, 61f),
                new Vector2(345f, 350f), Navy);
            for (int i = 0; i < beltRibs.Length; i++)
                beltRibs[i] = UiBlock(belt, "Belt tread", new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(308f, 11f), new Color(1f, 1f, 1f, 0.17f));

            for (int i = 0; i < conveyorBins.Length; i++)
            {
                float x = i == 0 ? -278f : i == 1 ? 278f : 0f;
                float y = i == 2 ? 272f : 47f;
                RectTransform bin = UiBlock(card, "Sorting bin " + i, new Vector2(0.5f, 0.5f),
                    new Vector2(x, y), new Vector2(182f, 97f), ConveyorColors[i]);
                conveyorBins[i] = bin.GetComponent<Image>();
                ModalLabel("conveyorBin" + i, Vector2.zero, new Vector2(174f, 74f), 24, Color.white, bin);
            }

            conveyorItem = UiBlock(card, "Conveyor parcel", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(145f, 134f), Cream);
            conveyorDevice = UiPart("Parcel device", conveyorItem, new Vector2(0f, 12f), new Vector2(80f, 80f),
                TradeArt.Badge(TradeGlyphs.Phone, Teal), Color.white).GetComponent<Image>();
            conveyorSticker = UiBlock(conveyorItem, "Classification label", new Vector2(0.5f, 0.5f),
                new Vector2(0f, -48f), new Vector2(133f, 36f), Teal).GetComponent<Image>();
            ModalLabel("conveyorItem", Vector2.zero, new Vector2(129f, 34f), 23, Color.white, conveyorSticker.transform);

            RectTransform area = UiBlock(card, "Swipe surface", new Vector2(0.5f, 0.5f), new Vector2(0f, 81f),
                new Vector2(750f, 412f), Color.clear);
            conveyorSwipeArea = area;
            area.GetComponent<Image>().raycastTarget = true;
            EventTrigger input = area.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data =>
            {
                if (!conveyorRunning || conveyorPointer != int.MinValue || !(data is PointerEventData touch)) return;
                conveyorPointer = touch.pointerId;
                conveyorPress = touch.position;
            });
            input.triggers.Add(down);
            EventTrigger.Entry up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(data =>
            {
                if (!(data is PointerEventData touch) || touch.pointerId != conveyorPointer) return;
                conveyorPointer = int.MinValue;
                ApplyConveyorSwipe(touch.position - conveyorPress, Mathf.Max(30f, Screen.width * 0.065f));
            });
            input.triggers.Add(up);

            ModalLabel("conveyorResult", new Vector2(0f, -168f), new Vector2(728f, 72f), 28, Navy, card);
            RectTransform clock = UiBlock(card, "Conveyor clock", new Vector2(0.5f, 0.5f), new Vector2(0f, -248f),
                new Vector2(568f, 26f), Color.Lerp(Navy, Cream, 0.45f));
            conveyorTimeFill = UiBlock(clock, "Conveyor time remaining", new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(552f, 16f), Teal).GetComponent<Image>();
            conveyorTimeFill.type = Image.Type.Filled;
            conveyorTimeFill.fillMethod = Image.FillMethod.Horizontal;
            ModalLabel("conveyorChestProgress", new Vector2(0f, -334f), new Vector2(680f, 67f), 25, Navy, card);
            MakeButton("conveyorPlay", "", new Vector2(0f, -255f), new Vector2(635f, 82f), StartConveyor,
                false, Teal, false, card);
            MakeButton("conveyorRank", "", new Vector2(0f, -350f), new Vector2(635f, 70f), OpenConveyorRank,
                false, Navy, false, card);
            ModalLabel("conveyorRanks", new Vector2(0f, -422f), new Vector2(725f, 66f), 24, Navy, card);
            MakeButton("conveyorClose", "", new Vector2(0f, -511f), new Vector2(520f, 68f), CloseConveyor,
                false, Coral, false, card);
            conveyorPanel.SetActive(false);
        }

        private void OpenConveyor()
        {
            arcadeCornerPanel.SetActive(false);
            conveyorPanel.SetActive(true);
            conveyorPanel.transform.SetAsLastSibling();
            conveyorResult = "";
            conveyorRanks = "";
            RefreshConveyorUi();
        }

        private void CloseConveyor()
        {
            conveyorRunning = false;
            conveyorPointer = int.MinValue;
            conveyorPanel.SetActive(false);
        }

        private int ConveyorPlaysLeft(bool ad)
        {
            int limit = ad ? ConveyorDailyAd : ConveyorDailyFree;
            if (save.conveyorPlayDay != DateTime.UtcNow.Date.Ticks) return limit;
            return Math.Max(0, limit - (ad ? save.conveyorAds : save.conveyorFree));
        }

        private bool UseConveyorPlay(bool ad)
        {
            if (ConveyorPlaysLeft(ad) <= 0) return false;
            long day = DateTime.UtcNow.Date.Ticks;
            if (save.conveyorPlayDay != day)
            {
                save.conveyorPlayDay = day;
                save.conveyorFree = save.conveyorAds = 0;
            }
            if (ad) save.conveyorAds++;
            else save.conveyorFree++;
            Save();
            return true;
        }

        private void StartConveyor()
        {
            if (conveyorRunning || conveyorAdPending) return;
            if (UseConveyorPlay(false)) { BeginConveyor(); return; }
            if (ConveyorPlaysLeft(true) <= 0 || !RewardReady) return;
            conveyorAdPending = true;
            RefreshConveyorUi();
            ShowTrackedRewardedAd(earned =>
            {
                conveyorAdPending = false;
                if (earned && UseConveyorPlay(true) && conveyorPanel.activeSelf) BeginConveyor();
                RefreshConveyorUi();
            });
        }

        private void BeginConveyor()
        {
            conveyorRunning = true;
            conveyorPointer = int.MinValue;
            conveyorRemaining = ConveyorDuration;
            conveyorScore = conveyorStreak = conveyorSorted = 0;
            conveyorFeedback = "";
            conveyorSlide = 0f;
            conveyorFlash = 0f;
            for (int i = 0; i < conveyorBins.Length; i++) conveyorBins[i].color = ConveyorColors[i];
            conveyorResult = "";
            conveyorRanks = "";
            SpawnConveyorItem();
            RefreshConveyorUi();
        }

        private void SpawnConveyorItem()
        {
            conveyorTarget = UnityEngine.Random.Range(0, ConveyorColors.Length);
            int device = WheelDevices[UnityEngine.Random.Range(0, WheelDevices.Length)];
            conveyorDevice.sprite = TradeArt.Badge(device, device < shops.Length ? shops[device].color : Teal);
            conveyorSticker.color = ConveyorColors[conveyorTarget];
            // The word helps for the first five boxes; after that only the sticker colour tells the bin.
            labels["conveyorItem"].text = conveyorSorted >= 5 ? "" : conveyorTarget == 0 ? ArcadeText("Kırık", "Broken")
                : conveyorTarget == 1 ? ArcadeText("Hurda", "Scrap") : "VIP";
            conveyorTravel = 0f;
            conveyorItem.anchoredPosition = new Vector2(0f, -88f);
        }

        private void ApplyConveyorSwipe(Vector2 delta, float threshold)
        {
            if (!conveyorRunning || conveyorSlide > 0f || delta.sqrMagnitude < threshold * threshold) return;
            int bin;
            if (delta.y > Mathf.Abs(delta.x)) bin = 2;
            else if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) bin = delta.x < 0f ? 0 : 1;
            else return;
            if (bin == conveyorTarget)
            {
                conveyorSorted++;
                conveyorStreak++;
                conveyorScore += 1 + Math.Min(3, conveyorStreak / 3);
                PlaySound(miniHitTones[Mathf.Min(2, conveyorStreak - 1)]);
                Haptics.Success();
                conveyorFeedback = ArcadeText("Doğru kutu", "Correct bin");
            }
            else
            {
                conveyorFeedback = ArcadeText("Yanlış kutu", "Wrong bin");
                conveyorStreak = 0;
                PlaySound(miniMissTone);
                Haptics.Tap();
            }
            conveyorFlashBin = bin;
            conveyorFlash = 0.25f;
            conveyorSlide = 0.17f;
            conveyorSlideStart = conveyorItem.anchoredPosition;
            conveyorSlideEnd = conveyorBins[bin].rectTransform.anchoredPosition;
            RefreshConveyorUi();
        }

        private void TickConveyor(float dt)
        {
            if (!conveyorRunning || !conveyorPanel.activeSelf) return;
            conveyorRemaining -= dt;
            if (conveyorRemaining <= 0f) { FinishConveyor(); return; }
            conveyorTimeFill.fillAmount = conveyorRemaining / ConveyorDuration;
            if (conveyorFlash > 0f)
            {
                conveyorFlash = Mathf.Max(0f, conveyorFlash - dt);
                conveyorBins[conveyorFlashBin].color = Color.Lerp(ConveyorColors[conveyorFlashBin], Color.white, conveyorFlash);
            }
            if (conveyorSlide > 0f)
            {
                conveyorSlide = Mathf.Max(0f, conveyorSlide - dt);
                conveyorItem.anchoredPosition = Vector2.Lerp(conveyorSlideEnd, conveyorSlideStart, conveyorSlide / 0.17f);
                if (conveyorSlide <= 0f) SpawnConveyorItem();
            }
            else
            {
                int pace = Mathf.Clamp(Mathf.FloorToInt((ConveyorDuration - conveyorRemaining) / 10f), 0, 4);
                conveyorTravel += dt * (0.38f + pace * 0.14f);
                if (conveyorTravel >= 1f)
                {
                    conveyorStreak = 0;
                    SpawnConveyorItem();
                }
                conveyorItem.anchoredPosition = new Vector2(0f, Mathf.Lerp(-88f, 191f, conveyorTravel));
                for (int i = 0; i < beltRibs.Length; i++)
                    beltRibs[i].anchoredPosition = new Vector2(0f, -162f + (i * 47f + conveyorTravel * 140f) % 325f);
            }
            int second = Mathf.CeilToInt(conveyorRemaining);
            if (second != conveyorShownSecond) RefreshConveyorUi();
        }

        private int conveyorShownSecond = -1;

        private static long ConveyorWeek()
        {
            DateTime day = DateTime.UtcNow.Date;
            return day.AddDays(-((6 + (int)day.DayOfWeek) % 7)).Ticks;
        }

        private void FinishConveyor()
        {
            conveyorRunning = false;
            conveyorPointer = int.MinValue;
            long reward = conveyorSorted == 0 ? 0 : Math.Max(15, TimeSkipCoins(Math.Min(240, conveyorScore * 6)));
            int diamonds = conveyorScore >= 40 ? 2 : conveyorScore >= 22 ? 1 : 0;
            PlayerProfileStats.CreditCoins(save, reward);
            save.diamonds += diamonds;
            if (conveyorScore >= 32)
            {
                save.conveyorChestParts++;
                if (save.conveyorChestParts >= 3)
                {
                    save.conveyorChestParts = 0;
                    AddChest(BoxRules.Iron, quiet: true);
                }
            }
            long week = ConveyorWeek();
            if (save.conveyorScoreWeek != week || conveyorScore > save.conveyorWeeklyBest)
            {
                save.conveyorScoreWeek = week;
                save.conveyorWeeklyBest = conveyorScore;
            }
            conveyorResult = conveyorScore + ArcadeText(" puan", " points") + "  ·  +" + reward.ToString("N0") + ArcadeText(" altın", " gold")
                + (diamonds > 0 ? "  ·  +" + DiamondCount(diamonds) : "")
                + (conveyorScore >= 32 ? ArcadeText("  ·  Sandık parçası", "  ·  Chest piece") : "");
            if (reward > 0) FlyCoins(arcadeCornerSpot + Vector3.up);
            Save();
            RefreshAll();
            RefreshConveyorUi();
        }

        private void RefreshConveyorUi()
        {
            if (conveyorPanel == null) return;
            int free = ConveyorPlaysLeft(false);
            labels["cornerTitle"].text = T("arcadeCorner");
            labels["cornerConveyor"].text = ArcadeText("Konveyör", "Conveyor") + "  ·  " + free + "/3";
            labels["cornerWheel"].text = T("miniGameRow") + "  ·  " + MiniGameRules.FreePlaysLeft(save, DateTime.UtcNow) + "/3";
            labels["cornerClose"].text = T("continue");
            labels["conveyorTitle"].text = ArcadeText("KONVEYÖR", "CONVEYOR");
            labels["conveyorHint"].text = ArcadeText("Kırığı sola, hurdayı sağa, VIP kutusunu yukarı kaydır.",
                "Swipe broken gear left, scrap right and VIP parcels up.");
            labels["conveyorBin0"].text = ArcadeText("← TAMİR", "← REPAIR");
            labels["conveyorBin1"].text = ArcadeText("HURDA →", "SCRAP →");
            labels["conveyorBin2"].text = "↑ VIP";
            conveyorShownSecond = Mathf.Max(0, Mathf.CeilToInt(conveyorRemaining));
            labels["conveyorMeter"].text = conveyorRunning ? conveyorShownSecond + ArcadeText(" sn  ·  ", " s  ·  ") + conveyorScore + ArcadeText(" puan", " pts")
                + "  ·  ×" + Mathf.Max(1, conveyorStreak)
                : ArcadeText("45 saniye · Haftalık rekor ", "45 seconds · Weekly best ") + (save.conveyorScoreWeek != ConveyorWeek() ? 0 : save.conveyorWeeklyBest);
            labels["conveyorResult"].text = conveyorRunning
                ? conveyorFeedback + (conveyorFeedback.Length > 0 ? "  ·  " : "") + conveyorSorted + ArcadeText(" eşya ayrıldı", " items sorted")
                : conveyorResult;
            conveyorTimeFill.transform.parent.gameObject.SetActive(conveyorRunning);
            labels["conveyorChestProgress"].gameObject.SetActive(conveyorRunning);
            labels["conveyorChestProgress"].text = ArcadeText("Sandık parçaları ", "Chest pieces ") + save.conveyorChestParts + "/3"
                + ArcadeText("  ·  32 puanda +1", "  ·  Earn one at 32 points");
            labels["conveyorRanks"].text = conveyorRanks;
            labels["conveyorPlay"].text = free > 0 ? ArcadeText("Oyna", "Play") + "  (" + free + ")"
                : ConveyorPlaysLeft(true) > 0 ? ArcadeText("Reklamla oyna", "Play with an ad") : T("miniNoPlays");
            buttons["conveyorPlay"].gameObject.SetActive(!conveyorRunning);
            buttons["conveyorPlay"].interactable = !conveyorAdPending && (free > 0 || ConveyorPlaysLeft(true) > 0 && RewardReady);
            labels["conveyorRank"].text = ArcadeText("Arkadaş sıralaması", "Friend rankings");
            buttons["conveyorRank"].gameObject.SetActive(!conveyorRunning);
            buttons["conveyorRank"].interactable = !conveyorRankPending;
            labels["conveyorClose"].text = T("continue");
            conveyorItem.gameObject.SetActive(conveyorRunning);
        }

        private void OpenConveyorRank()
        {
            if (conveyorRankPending) return;
            if (friendService == null || !friendService.Configured || !friendService.Registered)
            {
                conveyorRanks = ArcadeText("Sıralama için önce Arkadaşlar ekranından profil oluştur.", "Set up your profile in Friends first.");
                RefreshConveyorUi();
                return;
            }
            conveyorRankPending = true;
            conveyorRanks = ArcadeText("Yükleniyor…", "Loading…");
            RefreshConveyorUi();
            int best = save.conveyorScoreWeek == ConveyorWeek() ? save.conveyorWeeklyBest : 0;
            friendService.LoadConveyorLeaderboard(best, (ok, scores, _) =>
            {
                conveyorRankPending = false;
                List<string> rows = new List<string>();
                if (ok)
                {
                    int count = Math.Min(3, scores.scores.Count);
                    for (int i = 0; i < count; i++) rows.Add((i + 1) + ". " + scores.scores[i].name + "  " + scores.scores[i].score);
                }
                conveyorRanks = rows.Count > 0 ? string.Join("   ·   ", rows)
                    : ok ? ArcadeText("Bu hafta henüz skor yok.", "No scores this week.")
                    : ArcadeText("Sıralamaya ulaşılamadı. Tekrar dene.", "Rankings unavailable. Try again.");
                RefreshConveyorUi();
            });
        }

        private IEnumerator RunConveyorTest()
        {
            bool suite = Array.IndexOf(Environment.GetCommandLineArgs(), "--minigame-test") >= 0;
            if (suite) yield return RunWheelTest(false);
            yield return VerifyConveyor(suite);
        }

        private IEnumerator VerifyConveyor(bool suite)
        {
            save.conveyorPlayDay = 0;
            selectedShop = 0;
            cameraController.ZoomToShop(shops[0].center);
            cameraController.Snap();
            bool corner = TryOpenArcadeCorner(gameCamera.WorldToScreenPoint(arcadeCornerSpot + Vector3.up * 0.70f));
            buttons["cornerConveyor"].onClick.Invoke();
            long before = save.coins;
            buttons["conveyorPlay"].onClick.Invoke();
            bool started = conveyorRunning && ConveyorPlaysLeft(false) == 2;
            Vector2[] swipes = { Vector2.left * 100f, Vector2.right * 100f, Vector2.up * 100f };
            PointerEventData touch = new PointerEventData(EventSystem.current) { pointerId = 1 };
            for (int i = 0; i < 6; i++)
            {
                touch.position = new Vector2(310f, 440f);
                ExecuteEvents.Execute(conveyorSwipeArea.gameObject, touch, ExecuteEvents.pointerDownHandler);
                touch.position += swipes[conveyorTarget];
                ExecuteEvents.Execute(conveyorSwipeArea.gameObject, touch, ExecuteEvents.pointerUpHandler);
                TickConveyor(0.19f);
            }
            bool streak = conveyorScore == 11 && conveyorStreak == 6;
            ApplyConveyorSwipe(swipes[(conveyorTarget + 1) % 3], 30f);
            TickConveyor(0.19f);
            bool missReset = conveyorStreak == 0 && conveyorScore == 11;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            yield return new WaitForEndOfFrame();
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            bool shot = CaptureFrame(System.IO.Path.Combine(folder, "v37-conveyor.png"));
            TickConveyor(ConveyorDuration);
            bool paid = !conveyorRunning && save.coins > before && save.conveyorWeeklyBest == 11;
            bool limits = UseConveyorPlay(false) && UseConveyorPlay(false) && !UseConveyorPlay(false)
                && UseConveyorPlay(true) && !UseConveyorPlay(true);
            bool pass = corner && started && streak && missReset && paid && limits && shot && (!suite || wheelTestPassed);
            Debug.Log((pass ? "PASS" : "FAIL") + " conveyor-test: entry=" + corner + " start=" + started + " streak="
                + streak + " miss=" + missReset + " payment=" + paid + " limits=" + limits + " frame=" + shot);
            Application.Quit(pass ? 0 : 1);
        }
    }
}
