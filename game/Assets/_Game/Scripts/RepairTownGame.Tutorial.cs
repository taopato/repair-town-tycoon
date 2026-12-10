using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private const int TutorialFinished = 10;
        private RectTransform tutorialRoot, guideRing, guideArrow, tutorialTarget, tutorialMessageCard;
        private Material tutorialShade;
        private Text tutorialTapLabel;
        private readonly Vector3[] tutorialCorners = new Vector3[4];
        private Button tutorialAction, tutorialSkip;
        private Text tutorialPrompt, tutorialActionText, tutorialSkipText;
        private RectTransform tutorialFundingTrack;
        private Image tutorialFundingFill;
        private System.Action tutorialClick;
        private bool tutorialTestMode;
        private int tutorialLastStep = -1;
        private bool tutorialChestRevealing;
        private float tutorialStepStarted;
        private static Sprite ringSprite, arrowSprite;

        private bool TutorialActive => tutorialRoot != null && save.tutorialStep < TutorialFinished;
        private bool OnboardingPause => TutorialActive || companyPanel != null && companyPanel.activeSelf;
        private bool TutorialRepairReady => TutorialActive && save.tutorialStep == 2 && tutorialRoot.gameObject.activeSelf;

        private void BuildGuide()
        {
            if ((smokeMode || renderMode) && !tutorialTestMode) return;
#if UNITY_EDITOR
            if (File.Exists(TourFlag)) return;
#endif
            if (!save.tutorialInitialized)
            {
                save.tutorialInitialized = true;
                if (save.guideDone || save.appliances.stations > 1 || save.phones.unlocked)
                {
                    save.tutorialStep = TutorialFinished;
                    save.tutorialRewardClaimed = true;
                }
            }
            save.tutorialStep = Mathf.Clamp(save.tutorialStep, 0, TutorialFinished);
            tutorialRoot = TutorialRect("Tutorial overlay", safeRoot);
            tutorialRoot.anchorMin = Vector2.zero;
            tutorialRoot.anchorMax = Vector2.one;
            tutorialRoot.offsetMin = tutorialRoot.offsetMax = Vector2.zero;
            RectTransform shade = TutorialRect("Tutorial shade", tutorialRoot);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            Image dimmer = shade.gameObject.AddComponent<Image>();
            dimmer.color = new Color(0.025f, 0.055f, 0.085f, 0.73f);
            Shader spotlight = Resources.Load<Shader>("TutorialSpotlight");
            if (spotlight != null)
            {
                tutorialShade = new Material(spotlight);
                dimmer.material = tutorialShade;
            }
            else dimmer.color = Color.clear;
            guideRing = TutorialMark("Tutorial focus", RingSprite());
            guideArrow = TutorialMark("Tutorial arrow", ArrowSprite());
            tutorialTapLabel = UiText("Repair tap label", guideArrow, new Vector2(0f, 51f), new Vector2(190f, 48f), 36, Color.white);
            Outline labelOutline = tutorialTapLabel.gameObject.AddComponent<Outline>();
            labelOutline.effectColor = Navy;
            labelOutline.effectDistance = new Vector2(2f, -2f);
            tutorialTapLabel.raycastTarget = false;
            tutorialMessageCard = TutorialRect("Tutorial instruction", tutorialRoot);
            Image card = tutorialMessageCard.gameObject.AddComponent<Image>();
            card.sprite = RoundedUiSprite();
            card.type = Image.Type.Sliced;
            card.color = Navy;
            card.raycastTarget = false;
            tutorialPrompt = UiText("Tutorial sentence", tutorialMessageCard, Vector2.zero, new Vector2(620, 95), 32, Color.white);
            tutorialPrompt.resizeTextForBestFit = true;
            tutorialPrompt.resizeTextMinSize = 22;
            tutorialPrompt.resizeTextMaxSize = 32;
            tutorialFundingTrack = UiImage("Upgrade funding track", tutorialMessageCard, new Vector2(0f, -43f),
                new Vector2(500f, 12f), RoundedUiSprite(), new Color(1f, 1f, 1f, 0.24f));
            RectTransform fundingFill = UiImage("Upgrade funding progress", tutorialFundingTrack, Vector2.zero,
                new Vector2(500f, 12f), RoundedUiSprite(), Gold);
            tutorialFundingFill = fundingFill.GetComponent<Image>();
            tutorialFundingFill.type = Image.Type.Filled;
            tutorialFundingFill.fillMethod = Image.FillMethod.Horizontal;
            tutorialFundingFill.raycastTarget = false;
            tutorialFundingTrack.GetComponent<Image>().raycastTarget = false;
            tutorialFundingTrack.gameObject.SetActive(false);
            tutorialAction = MakeButton("tutorialAction", "", Vector2.zero, new Vector2(320, 82), () => tutorialClick?.Invoke(), false, Teal, false, tutorialRoot);
            tutorialTarget = (RectTransform)tutorialAction.transform;
            tutorialActionText = labels["tutorialAction"];
            tutorialSkip = MakeButton("tutorialSkip", "", Vector2.zero, new Vector2(150, 62), FinishTutorial, false, Navy, false, tutorialRoot);
            tutorialSkipText = labels["tutorialSkip"];
            tutorialRoot.gameObject.SetActive(false);
        }

        private static RectTransform TutorialRect(string title, Transform parent)
        {
            RectTransform rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private RectTransform TutorialMark(string title, Sprite sprite)
        {
            RectTransform rect = TutorialRect(title, tutorialRoot);
            Image mark = rect.gameObject.AddComponent<Image>();
            mark.sprite = sprite;
            mark.color = new Color(1f, 0.82f, 0.27f);
            mark.raycastTarget = false;
            return rect;
        }

        private void TickGuide()
        {
            if (tutorialRoot == null) return;
            bool blocked = (companyPanel != null && companyPanel.activeSelf)
                || (splashOverlay != null && splashOverlay.activeSelf)
                || (offlinePanel != null && offlinePanel.activeSelf)
                || (loginPanel != null && loginPanel.activeSelf);
            bool shown = TutorialActive && !blocked;
            if (tutorialRoot.gameObject.activeSelf != shown) tutorialRoot.gameObject.SetActive(shown);
            if (!shown) return;
            tutorialRoot.SetAsLastSibling();

            int step = save.tutorialStep;
            bool entering = tutorialLastStep != step;
            if (entering)
            {
                tutorialLastStep = step;
                tutorialStepStarted = Time.unscaledTime;
                if (step <= 3 || step == 7)
                {
                    SelectShop(0);
                    cameraController.ZoomToShop(shops[0].center);
                }
                if (step == 5)
                {
                    if (!upgradesPanel.activeSelf) ToggleUpgrades();
                    SelectUpgradePage(0);
                }
            }

            bool tr = save.language == "tr";
            RectTransform focus = null;
            Vector3? worldFocus = null;
            string caption;
            string actionLabel = tr ? "Devam et" : "Continue";
            bool actionEnabled = true;
            bool useWorldTarget = false;
            float fundingProgress = -1f;
            tutorialClick = AdvanceTutorial;
            ShopRuntime shop = shops[0];
            switch (step)
            {
                case 0:
                    caption = tr ? "Kasabanın tamircisi sensin!" : "You’re the town’s new repair expert!";
                    break;
                case 1:
                    caption = tr ? "Müşteri bozuk bir eşya getirdi." : "A customer has brought in a broken item.";
                    if (shop.queue.Count > 0) worldFocus = shop.queue.Peek().body.transform.position + Vector3.up;
                    else if (shop.stations[0].customer != null) worldFocus = shop.stations[0].customer.body.transform.position + Vector3.up;
                    break;
                case 2:
                    StationController station = shop.stations.Find(candidate => candidate.customer != null
                        && candidate.customer.phase == CustomerPhase.Repairing && !candidate.activeBoosted);
                    caption = station == null ? (tr ? "Usta yeni tamire hazırlanıyor…" : "Your technician is setting up the next repair…")
                        : (tr ? "Parlayan tezgâha dokun. Tamir iki kat hızlanır!" : "Tap the glowing bench to double repair speed!");
                    actionEnabled = station != null;
                    if (station != null)
                    {
                        worldFocus = station.position + Vector3.up * 0.8f;
                        useWorldTarget = true;
                        tutorialClick = () =>
                        {
                            if (TryTapActiveRepair(shop, station.position))
                            {
                                tutorialRepairCustomer = station.customer;
                                AdvanceTutorial();
                            }
                        };
                    }
                    break;
                case 3:
                    caption = tr ? "Altın kendiliğinden hesabına gelir." : "Gold goes straight into your balance.";
                    focus = coinText.rectTransform;
                    actionEnabled = tutorialRepairCustomer == null || tutorialRepairCustomer.phase == CustomerPhase.Leaving;
                    tutorialClick = () =>
                    {
                        tutorialRepairCustomer = null;
                        AdvanceTutorial();
                    };
                    break;
                case 4:
                    caption = tr ? "Atölyeni büyütmek için Yönet’e dokun." : "Tap Manage to grow your workshop.";
                    focus = TutorialButtonRect(UsePortraitLayout ? "mobileManage" : "upgrades");
                    tutorialClick = () => { if (!upgradesPanel.activeSelf) ToggleUpgrades(); AdvanceTutorial(); };
                    break;
                case 5:
                    caption = tr ? "İlk yükseltmeni al." : "Buy your first upgrade.";
                    Button upgrade = null;
                    foreach (string key in new[] { "station", "speed", "queue" })
                        if (buttons.TryGetValue(key, out Button candidate) && candidate.gameObject.activeInHierarchy && candidate.interactable)
                        { upgrade = candidate; break; }
                    if (upgrade != null)
                    {
                        focus = (RectTransform)upgrade.transform;
                        tutorialClick = () =>
                        {
                            long before = save.coins;
                            upgrade.onClick.Invoke();
                            if (save.coins < before || upgradePurchasesWhileOpen > 0)
                            {
                                upgradesPanel.SetActive(false);
                                AdvanceTutorial();
                            }
                        };
                    }
                    else if (save.tutorialRewardClaimed || save.appliances.stations > 1 || save.appliances.speedLevel > 0)
                        tutorialClick = () => { upgradesPanel.SetActive(false); AdvanceTutorial(); };
                    else
                    {
                        caption = tr ? "Biraz bekle, altın geliyor." : "Gold is on its way.";
                        int minimum = Mathf.Min(shop.stationCosts[0], Mathf.Min(shop.speedCosts[0], shop.queueCosts[0]));
                        fundingProgress = Mathf.Clamp01(save.coins / (float)Mathf.Max(1, minimum));
                        actionEnabled = false;
                    }
                    break;
                case 6:
                    caption = tr ? "Atölyenin hedefleri burada." : "See your workshop goals here.";
                    focus = TutorialButtonRect("mobileGoals");
                    tutorialClick = () => { ToggleGoalsPanel(); AdvanceTutorial(); };
                    break;
                case 7:
                    caption = tr ? "Halka müşterinin sabrını gösterir. Yeni tezgâh sırayı kısaltır." : "The ring shows patience. Add a bench to shorten the queue.";
                    if (goalsPanel.activeSelf)
                    {
                        caption = tr ? "Hedeflerin burada durur. Şimdi oyuna dön." : "Your goals live here. Now head back to the game.";
                        focus = TutorialButtonRect("goalsClose");
                        tutorialClick = () => ToggleGoalsPanel();
                    }
                    else if (patienceBadge != null && patienceBadge.gameObject.activeSelf) focus = patienceBadge;
                    else if (shop.queue.Count > 0)
                        worldFocus = shop.queue.Peek().body.transform.position + Vector3.up;
                    break;
                case 8:
                    caption = tr ? "İlk sandığın hazır." : "Your first chest is ready.";
                    actionLabel = tr ? "Sandığı aç" : "Open chest";
                    tutorialClick = () =>
                    {
                        if (!save.tutorialRewardClaimed)
                        {
                            save.tutorialRewardClaimed = true;
                            tutorialChestRevealing = true;
                            RevealChest(BoxRules.Free);
                        }
                        else AdvanceTutorial();
                    };
                    if (tutorialChestRevealing)
                    {
                        caption = tr ? "Ödülünü al!" : "Collect your reward!";
                        focus = TutorialButtonRect("chestCollect");
                        actionEnabled = focus != null;
                        tutorialClick = () =>
                        {
                            buttons["chestCollect"].onClick.Invoke();
                            tutorialChestRevealing = false;
                            AdvanceTutorial();
                        };
                    }
                    break;
                default:
                    caption = tr ? "İlk vardiyan hazır: tezgâhlara dokunup 20 tamiri hızlandır!" : "Your first shift is ready: tap benches to speed up 20 repairs!";
                    actionLabel = tr ? "Başla" : "Start";
                    tutorialClick = () => { FinishTutorial(); StartShift(); };
                    break;
            }

            Rect bounds = tutorialRoot.rect;
            Rect hole = default;
            if (focus != null)
            {
                focus.GetWorldCorners(tutorialCorners);
                Vector2 low = tutorialRoot.InverseTransformPoint(tutorialCorners[0]);
                Vector2 high = tutorialRoot.InverseTransformPoint(tutorialCorners[2]);
                hole = Rect.MinMaxRect(low.x - 8, low.y - 8, high.x + 8, high.y + 8);
            }
            else if (worldFocus.HasValue)
            {
                Vector3 screen = gameCamera.WorldToScreenPoint(worldFocus.Value);
                if (screen.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(tutorialRoot, screen, null, out Vector2 local))
                    {
                    float minimumHit = Mathf.Max(184f, MinimumRepairHitPixels / canvas.scaleFactor);
                    Vector2 size = Vector2.one * minimumHit;
                    hole = new Rect(local - size * 0.5f, size);
                }
            }
            bool targetVisible = actionEnabled && hole.width > 0 && bounds.Contains(hole.center);
            if (!targetVisible || !actionEnabled) hole = new Rect(bounds.center, Vector2.zero);
            hole = Rect.MinMaxRect(Mathf.Clamp(hole.xMin, bounds.xMin, bounds.xMax), Mathf.Clamp(hole.yMin, bounds.yMin, bounds.yMax),
                Mathf.Clamp(hole.xMax, bounds.xMin, bounds.xMax), Mathf.Clamp(hole.yMax, bounds.yMin, bounds.yMax));

            if (tutorialShade != null)
            {
                tutorialShade.SetVector("_Frame", new Vector4(bounds.width, bounds.height,
                    hole.center.x - bounds.xMin, hole.center.y - bounds.yMin));
                tutorialShade.SetVector("_Focus", new Vector4(hole.width * 0.5f, hole.height * 0.5f,
                    useWorldTarget ? 1f : 0f, targetVisible ? 1f : 0f));
            }
            bool direct = actionEnabled && targetVisible && (focus != null || useWorldTarget);
            tutorialAction.gameObject.SetActive(actionEnabled);
            tutorialAction.interactable = actionEnabled;
            tutorialActionText.text = direct ? "" : actionLabel;
            tutorialAction.targetGraphic.color = direct ? Color.clear : Teal;
            CanvasGroup hitGroup = tutorialAction.GetComponent<CanvasGroup>();
            if (hitGroup == null) hitGroup = tutorialAction.gameObject.AddComponent<CanvasGroup>();
            hitGroup.alpha = direct ? 0f : 1f;
            SetTutorialRect(tutorialTarget, direct ? hole : new Rect(-165f, bounds.yMin + 150f, 330f, 82f));
            float messageY = targetVisible && hole.center.y > bounds.yMax - 420f ? bounds.yMin + 325f : bounds.yMax - 225f;
            SetTutorialRect(tutorialMessageCard, new Rect(-342f, messageY - 64f, 684f, 128f));
            tutorialPrompt.text = caption;
            tutorialFundingTrack.gameObject.SetActive(fundingProgress >= 0f);
            if (fundingProgress >= 0f) tutorialFundingFill.fillAmount = fundingProgress;
            tutorialSkip.gameObject.SetActive(!tutorialChestRevealing);
            tutorialSkipText.text = tr ? "Atla" : "Skip";
            // Bottom-left, clear of the coin and diamond counters and of the centred action button.
            SetTutorialRect((RectTransform)tutorialSkip.transform, new Rect(bounds.xMin + 24f, bounds.yMin + 160f, 150f, 62f));
            guideRing.gameObject.SetActive(targetVisible && useWorldTarget);
            tutorialTapLabel.gameObject.SetActive(step == 2 && targetVisible);
            tutorialTapLabel.text = tr ? "DOKUN" : "TAP";
            guideArrow.gameObject.SetActive(targetVisible);
            float pulse = 1f + (Time.unscaledTime - tutorialStepStarted > 20f ? 0.14f : 0.07f) * Mathf.Sin(Time.unscaledTime * 6f);
            Vector2 ringSize = hole.size * pulse * 0.84f;
            SetTutorialRect(guideRing, new Rect(hole.center - ringSize * 0.5f, ringSize));
            float arrowY = Mathf.Min(bounds.yMax - 116f, hole.yMax + 8f + 9f * Mathf.Sin(Time.unscaledTime * 5f));
            SetTutorialRect(guideArrow, new Rect(hole.center.x - 36f, arrowY, 72f, 76f));
        }

        private CustomerAgent tutorialRepairCustomer;

        private RectTransform TutorialButtonRect(string key)
        {
            return buttons.TryGetValue(key, out Button button) && button.gameObject.activeInHierarchy
                ? (RectTransform)button.transform : null;
        }

        private static void SetTutorialRect(RectTransform target, Rect rect)
        {
            target.anchoredPosition = rect.center;
            target.sizeDelta = rect.size;
        }

        private void AdvanceTutorial()
        {
            save.tutorialStep++;
            save.tutorialFurthestStep = Mathf.Max(save.tutorialFurthestStep, save.tutorialStep);
            tutorialClick = null;
            PlaySound(purchaseSound);
            Haptics.Tap();
            Save();
        }

        private void FinishTutorial()
        {
            if (upgradesPanel.activeSelf) upgradesPanel.SetActive(false);
            if (goalsPanel.activeSelf) goalsPanel.SetActive(false);
            save.guideDone = true;
            save.tutorialStep = TutorialFinished;
            if (save.tutorialFurthestStep == TutorialFinished - 1) save.tutorialFurthestStep = TutorialFinished;
            tutorialRepairCustomer = null;
            tutorialClick = null;
            tutorialRoot.gameObject.SetActive(false);
            Celebrate();
            Save();
            RefreshAll();
        }

        private void ReplayTutorial()
        {
            if (tutorialRoot == null) return;
            if (settingsPanel.activeSelf) ToggleSettings();
            save.tutorialStep = 0;
            tutorialLastStep = -1;
            tutorialRepairCustomer = null;
            tutorialChestRevealing = false;
            Save();
        }

        private IEnumerator RunTutorialTest()
        {
            float deadline = Time.realtimeSinceStartup + 165f;
            float openingTime = Time.time;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Screenshots/v36-tutorial"));
            Directory.CreateDirectory(dir);
            int photographed = -1;
            int actions = 0;
            var hits = new System.Collections.Generic.List<RaycastResult>();
            SeedOpeningQueue();
            while (save.tutorialStep < TutorialFinished && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (!tutorialRoot.gameObject.activeInHierarchy || !tutorialAction.gameObject.activeInHierarchy || !tutorialAction.interactable) continue;
                Canvas.ForceUpdateCanvases();
                int step = save.tutorialStep;
                if (step == 2)
                {
                    Vector2 hitSize = tutorialTarget.rect.size * canvas.scaleFactor;
                    if (hitSize.x < MinimumRepairHitPixels - 0.5f || hitSize.y < MinimumRepairHitPixels - 0.5f) break;
                }
                Vector2 point = RectTransformUtility.WorldToScreenPoint(null, tutorialTarget.position);
                var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != tutorialTarget.gameObject) continue;
                // A click near the left edge must reach the tutorial shade.
                var outside = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null, tutorialRoot.TransformPoint(
                        new Vector2(tutorialRoot.rect.xMin + 4f, tutorialRoot.rect.center.y)))
                };
                var outsideHits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(outside, outsideHits);
                if (outsideHits.Count == 0 || !outsideHits[0].gameObject.transform.IsChildOf(tutorialRoot)) break;
                if (photographed != step)
                {
                    yield return new WaitForEndOfFrame();
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = gameCamera;
                        canvas.planeDistance = 1f;
                        Canvas.ForceUpdateCanvases();
                        CaptureFrame(Path.Combine(dir, (step + 1).ToString("00") + ".png"));
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                    photographed = step;
                }
                ExecuteEvents.Execute(tutorialTarget.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                actions++;
                Debug.Log("[Tutorial test] step=" + step + " next=" + save.tutorialStep + " sec=" + (Time.time - openingTime).ToString("F1"));
                yield return new WaitForSecondsRealtime(0.35f);
                if (step == 4 && save.tutorialStep == 5)
                {
                    string path = Path.Combine(Application.temporaryCachePath, "repair-town-v35-tutorial-test.json");
                    SaveSystem.Save(path, save);
                    GameSave restored = SaveSystem.Load(path, MaxStations, MaxWorkers, MissionRewards.Length);
                    if (restored == null || restored.tutorialStep != 5) break;
                    save.tutorialStep = restored.tutorialStep;
                    upgradesPanel.SetActive(false);
                    tutorialLastStep = -1;
                }
            }
            bool finished = save.tutorialStep == TutorialFinished && save.tutorialRewardClaimed && actions >= TutorialFinished;
            if (finished)
            {
                ToggleSettings();
                buttons["settingsTutorial"].onClick.Invoke();
                finished = save.tutorialStep == 0 && !settingsPanel.activeSelf;
            }
            Debug.Log((finished ? "PASS" : "FAIL") + " Unity tutorial test: actions=" + actions + " step=" + save.tutorialStep);
            Application.Quit(finished ? 0 : 1);
        }

        private static Sprite RingSprite()
        {
            if (ringSprite != null) return ringSprite;
            ringSprite = SmoothSprite(96, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 48f) * (x - 48f) + (y - 48f) * (y - 48f));
                return d <= 46f && d >= 39f;
            });
            return ringSprite;
        }

        // A downward arrow: a short shaft and a wide head.
        private static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            Vector2[] shape =
            {
                new Vector2(36f, 94f), new Vector2(60f, 94f), new Vector2(60f, 44f), new Vector2(86f, 44f),
                new Vector2(48f, 4f), new Vector2(10f, 44f), new Vector2(36f, 44f)
            };
            arrowSprite = SmoothSprite(96, (x, y) => InPolygon(shape, x, y));
            return arrowSprite;
        }

        // White shape with 4×4 supersampled edges; the Image colour tints it.
        private static Sprite SmoothSprite(int size, System.Func<float, float, bool> inside)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (inside(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hits++;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
