using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private const int TutorialFinished = 10;
        private RectTransform nextStepCard, nextStepArrow;
        private Text nextStepTitle, nextStepDetails, guideHelpText;
        private Image nextStepFill, nextStepIcon;
        private Button nextStepAction;
        private GameObject guideHelp;
        private NextStep displayedStep;
        private bool guideLoaded, tutorialTestMode;
        private float nextGuideRefresh, guideCelebrateUntil;
        private Outline activeUpgradeOutline;
        private readonly Dictionary<Button, Outline> upgradeOutlines = new Dictionary<Button, Outline>();
        private static Sprite ringSprite, arrowSprite;

        private bool TutorialActive => guideHelp != null && guideHelp.activeSelf;
        private bool OnboardingPause => TutorialActive || companyPanel != null && companyPanel.activeSelf;

        private void BuildGuide()
        {
            if (smokeMode && !tutorialTestMode) return;
            nextStepCard = UiPart("Next step card", safeRoot, Vector2.zero, new Vector2(850f, 96f), RoundedUiSprite(), Cream);
            SetUiRect(nextStepCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, UsePortraitLayout ? -123f : -140f), new Vector2(850f, 96f));
            if (UsePortraitLayout && noticeToast != null)
                noticeToast.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -232f);
            Image background = nextStepCard.GetComponent<Image>();
            background.type = Image.Type.Sliced;
            background.raycastTarget = false;
            Shadow shadow = nextStepCard.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.08f, 0.15f, 0.22f, 0.27f);
            shadow.effectDistance = new Vector2(0f, -4f);
            RectTransform glyph = UiPart("Step icon background", nextStepCard, new Vector2(-375f, 3f), new Vector2(68f, 68f), DiscSprite(), Navy);
            nextStepIcon = UiPart("Step icon", glyph, Vector2.zero, new Vector2(47f, 47f), MobileIconFactory.Icon(1), Color.white).GetComponent<Image>();
            nextStepTitle = UiText("Step title", nextStepCard, new Vector2(-68f, 20f), new Vector2(520f, 40f), 30, Navy);
            nextStepTitle.alignment = TextAnchor.MiddleLeft;
            nextStepTitle.font = buttonFont;
            nextStepTitle.resizeTextForBestFit = true;
            nextStepTitle.resizeTextMinSize = 23;
            nextStepTitle.resizeTextMaxSize = 30;
            nextStepDetails = UiText("Step progress", nextStepCard, new Vector2(-68f, -13f), new Vector2(520f, 38f), 23, Navy);
            nextStepDetails.alignment = TextAnchor.MiddleLeft;
            RectTransform track = UiPart("Step progress track", nextStepCard, new Vector2(-68f, -36f), new Vector2(520f, 8f), RoundedUiSprite(), new Color(0.14f, 0.35f, 0.40f, 0.20f));
            nextStepFill = UiPart("Step progress fill", track, Vector2.zero, new Vector2(520f, 8f), RoundedUiSprite(), Teal).GetComponent<Image>();
            nextStepFill.type = Image.Type.Filled;
            nextStepFill.fillMethod = Image.FillMethod.Horizontal;
            nextStepAction = MakeButton("nextStepAction", "", new Vector2(325f, 0f), new Vector2(157f, 66f), ApplyNextStep, false, Teal, false, nextStepCard);
            nextStepArrow = UiPart("Step arrow", safeRoot, Vector2.zero, new Vector2(54f, 56f), ArrowSprite(), Gold);
            Outline arrowEdge = nextStepArrow.gameObject.AddComponent<Outline>();
            arrowEdge.effectColor = Navy;
            arrowEdge.effectDistance = new Vector2(3f, -3f);

            guideHelp = ModalCard("Quick guide", new Vector2(690f, 475f), out Transform card);
            guideHelpText = UiText("Quick guide steps", card, new Vector2(0f, 38f), new Vector2(590f, 282f), 30, Navy);
            AddModalHeader(card, new Vector2(0f, 183f), new Vector2(650f, 75f));
            ModalLabel("guideHelpTitle", new Vector2(0f, 183f), new Vector2(580f, 55f), 34, Color.white, card);
            MakeButton("guideHelpClose", "", new Vector2(0f, -168f), new Vector2(350f, 72f), () => guideHelp.SetActive(false), false, Teal, false, card);
            guideHelp.SetActive(false);
            nextStepCard.gameObject.SetActive(false);
            nextStepArrow.gameObject.SetActive(false);
        }

        private void TickGuide()
        {
            if (nextStepCard == null) return;
            bool shown = !ShiftRunning && !AnyPanelOpen() && !CustomizePanelOpen() && !TutorialActive
                && (moveCityPanel == null || !moveCityPanel.activeSelf);
            if (nextStepCard.gameObject.activeSelf != shown) nextStepCard.gameObject.SetActive(shown);
            if (Time.unscaledTime >= nextGuideRefresh)
            {
                nextGuideRefresh = Time.unscaledTime + 0.15f;
                UpdateStepCard();
            }
            UpdateStepArrow(shown);
        }

        private static bool SameStep(NextStep first, NextStep second) =>
            first.kind == second.kind && first.shop == second.shop && first.target == second.target;

        private void UpdateStepCard()
        {
            NextStep step = CurrentNextStep();
            int index = NextStepRules.Index(save);
            if (index >= 3 && !save.guideDone)
            {
                save.guideDone = true;
                save.tutorialStep = save.tutorialFurthestStep = TutorialFinished;
                MarkSaveDirty();
            }
            if (guideLoaded && !SameStep(displayedStep, step) && guideCelebrateUntil == 0f && NextStepRules.Completed(save, displayedStep))
            {
                guideCelebrateUntil = Time.unscaledTime + 0.6f;
                Celebrate();
            }
            bool complete = Time.unscaledTime < guideCelebrateUntil;
            if (!complete)
            {
                guideCelebrateUntil = 0f;
                displayedStep = step;
                guideLoaded = true;
                RecordNextStep(step);
            }

            bool tr = save.language == "tr";
            nextStepTitle.text = complete ? (tr ? "Tamamlandı!" : "Step complete!") : NextStepTitle(step);
            nextStepIcon.sprite = MobileIconFactory.Icon(complete ? 1 : StepIcon(step.kind));
            bool waitingForBuild = StepNeedsOpenWorkshop(step) && ShopUnderConstruction(step.shop);
            float progress = step.target > 0 ? step.progress / (float)step.target : 0f;
            string details;
            if (complete) details = "";
            else if (waitingForBuild) details = tr ? "İnşaat sürüyor" : "Construction in progress";
            else if (step.kind == StepKind.WaitRepairs)
                details = step.progress + "/" + step.target + (tr ? " · Parlayan tezgâha dokun" : " · Tap the glowing bench");
            else if (step.cost > 0)
            {
                long missing = Math.Max(0L, step.cost - save.coins);
                progress = Mathf.Clamp01(save.coins / (float)step.cost);
                details = missing == 0 ? step.cost.ToString("N0") + " " + T("coins")
                    : Math.Max(0L, save.coins).ToString("N0") + "/" + step.cost.ToString("N0") + " " + T("coins") + StepEarningsEstimate(missing);
            }
            else details = tr ? "Yeni bölge hazır" : "Next district ready";
            nextStepDetails.text = details;
            nextStepFill.fillAmount = complete ? 1f : progress;

            bool ready = !complete && !waitingForBuild && step.cost <= save.coins;
            nextStepAction.interactable = ready;
            nextStepAction.GetComponent<Image>().color = ready ? new Color(0.14f, 0.55f, 0.37f) : new Color(0.30f, 0.37f, 0.41f);
            labels["nextStepAction"].text = complete ? (tr ? "Bitti" : "Done")
                : step.kind == StepKind.WaitRepairs || step.kind == StepKind.MoveCity ? (tr ? "Bak" : "View")
                : ready ? (tr ? "Al" : "Buy") : (tr ? "Bekle" : "Wait");
            UpdateUpgradeHighlight(step);
        }

        private static int StepIcon(StepKind kind)
        {
            switch (kind)
            {
                case StepKind.WaitRepairs: return 1;
                case StepKind.BuyStation: return 4;
                case StepKind.BuySpeed: return 5;
                case StepKind.BuyQueue: return 6;
                case StepKind.LevelUp: return 4;
                case StepKind.OpenShop:
                case StepKind.OpenResale: return 7;
                case StepKind.MoveCity: return 0;
                case StepKind.BuildFoodStall:
                case StepKind.BuildFoodTable: return 3;
                default: return 2;
            }
        }

        private string StepEarningsEstimate(long missing)
        {
            double perSecond = 0d;
            for (int i = 0; i < shops.Length; i++)
                if (!ShopUnderConstruction(i)) perSecond += RegisterRules.IncomePerSecond(i, shops[i].state, offlineTuning[i]);
            if (perSecond <= 0d) return "";
            double seconds = Math.Ceiling(missing / perSecond);
            if (seconds < 60d) return " · ~" + seconds.ToString("0") + (save.language == "tr" ? " sn" : " s");
            return " · ~" + Math.Ceiling(seconds / 60d).ToString("0") + (save.language == "tr" ? " dk" : " min");
        }

        private static bool StepNeedsOpenWorkshop(NextStep step) =>
            step.kind != StepKind.OpenResale && step.kind != StepKind.MoveCity && !BazaarStep(step.kind);

        private static bool BazaarStep(StepKind kind) => kind == StepKind.BuildFoodStall || kind == StepKind.BuildFoodTable;

        private void UpdateStepArrow(bool shown)
        {
            Vector3 world = BazaarStep(displayedStep.kind) ? BazaarSuggestedSpot(displayedStep.kind)
                : displayedStep.kind == StepKind.OpenResale ? ResaleCenter(displayedStep.shop)
                : displayedStep.kind == StepKind.WaitRepairs ? shops[0].stations[0].position
                : displayedStep.kind == StepKind.BuyStation ? shops[displayedStep.shop].stations[displayedStep.target - 1].position
                : shops[displayedStep.shop].center;
            Vector3 projected = gameCamera.WorldToScreenPoint(world + Vector3.up * 2.85f);
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            bool placed = RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, projected, canvasCamera, out Vector2 local);
            bool visible = shown && guideLoaded && displayedStep.kind != StepKind.MoveCity && projected.z > 0f && placed
                && safeRoot.rect.Contains(local) && local.y < safeRoot.rect.yMax - 235f && local.y > safeRoot.rect.yMin + 210f;
            if (nextStepArrow.gameObject.activeSelf != visible) nextStepArrow.gameObject.SetActive(visible);
            if (visible) nextStepArrow.anchoredPosition = local + Vector2.up * (20f + Mathf.Sin(Time.unscaledTime * 5f) * 6f);
        }

        private void UpdateUpgradeHighlight(NextStep step)
        {
            Outline outline = null;
            if (upgradesPanel.activeSelf && selectedShop == step.shop && selectedResaleStore < 0)
            {
                string key = step.kind == StepKind.BuyStation ? "station" : step.kind == StepKind.BuySpeed ? "speed"
                    : step.kind == StepKind.BuyQueue ? "queue" : step.kind == StepKind.HireManager ? "manager"
                    : step.kind == StepKind.OpenShop ? "phone" : step.kind == StepKind.LevelUp ? "guideMastery" : null;
                if (key != null && buttons.TryGetValue(key, out Button row) && row.gameObject.activeInHierarchy)
                {
                    if (!upgradeOutlines.TryGetValue(row, out outline))
                    {
                        outline = row.gameObject.AddComponent<Outline>();
                        outline.effectColor = Gold;
                        outline.effectDistance = new Vector2(4f, -4f);
                        upgradeOutlines.Add(row, outline);
                    }
                }
            }
            if (activeUpgradeOutline != null && activeUpgradeOutline != outline) activeUpgradeOutline.enabled = false;
            if (outline != null) outline.enabled = true;
            activeUpgradeOutline = outline;
        }

        private void ApplyNextStep()
        {
            if (Time.unscaledTime < guideCelebrateUntil) return;
            NextStep step = CurrentNextStep();
            if (step.cost > save.coins || StepNeedsOpenWorkshop(step) && ShopUnderConstruction(step.shop)) return;
            if (step.kind == StepKind.MoveCity)
            {
                moveCityPanel.SetActive(true);
                RefreshAll();
                return;
            }
            if (step.kind == StepKind.OpenResale)
            {
                UpgradeResaleStore(step.shop);
                return;
            }
            if (BazaarStep(step.kind))
            {
                QuickBuildBazaar(step.kind == StepKind.BuildFoodStall ? BazaarKind.TeaStall : BazaarKind.Table);
                UpdateStepCard();
                return;
            }
            SelectShop(step.shop);
            cameraController.ZoomToShop(shops[step.shop].center);
            switch (step.kind)
            {
                case StepKind.BuyStation: AddStation(); break;
                case StepKind.BuySpeed: UpgradeSpeed(); break;
                case StepKind.BuyQueue: UpgradeQueue(); break;
                case StepKind.HireHelper: HireWorkerWithCoins(); break;
                case StepKind.LevelUp: UpgradeMastery(shops[step.shop]); break;
                case StepKind.OpenShop: UnlockNextShop(); break;
                case StepKind.HireManager: HireManager(); break;
            }
            UpdateStepCard();
        }

        private void ReplayTutorial()
        {
            if (guideHelp == null) return;
            if (settingsPanel.activeSelf) ToggleSettings();
            bool tr = save.language == "tr";
            labels["guideHelpTitle"].text = tr ? "Atölyeye hızlı başlangıç" : "Workshop quick start";
            guideHelpText.text = tr
                ? "İlk müşterilerin eşyalarını tamir et. Parlayan tezgâha dokunursan tamir hızlanır.\n\nAltın sayaca gelir. Sıradaki adımda tezgâh ekle, sonra tamir hızını artır."
                : "Repair your first customers’ items. Tap a glowing bench to speed up the job.\n\nGold goes to your balance. Add a bench in the next-step card, then upgrade repair speed.";
            labels["guideHelpClose"].text = tr ? "Oyuna dön" : "Back to town";
            guideHelp.SetActive(true);
            guideHelp.transform.SetAsLastSibling();
        }

        private IEnumerator RunTutorialTest()
        {
            yield return null;
            TickGuide();
            bool initial = nextStepCard.gameObject.activeInHierarchy && CurrentNextStep().kind == StepKind.WaitRepairs;
            save.applianceJobs = 3;
            CheckMissions();
            int actions = 0;
            bool confirmedMove = false;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                if (guideCelebrateUntil > 0f) yield return new WaitForSecondsRealtime(0.63f);
                for (int shop = 0; shop < shops.Length; shop++)
                    if (ShopUnderConstruction(shop)) save.buildUntilUtcTicks[shop] = DateTime.UtcNow.Ticks;
                TickConstruction(0f, true);

                save.coins = 10000000L;
                NextStep expansion = CurrentNextStep();
                if (NextStepRules.Index(save) >= 10 && expansion.cost > 0)
                {
                    save.coins = expansion.cost - 1;
                    if (SameStep(expansion, CurrentNextStep())) save.coins = expansion.cost;
                }
                UpdateStepCard();
                NextStep step = CurrentNextStep();
                if (!nextStepAction.interactable)
                {
                    yield return new WaitForSecondsRealtime(0.63f);
                    UpdateStepCard();
                }
                if (!nextStepAction.interactable) break;
                nextStepAction.onClick.Invoke();
                if (step.kind == StepKind.MoveCity)
                {
                    confirmedMove = moveCityPanel.activeSelf;
                    moveCityPanel.SetActive(false);
                    break;
                }
                if (!NextStepRules.Completed(save, step)) break;
                actions++;
            }
            int tutorialStepBeforeReplay = save.tutorialStep;
            ToggleSettings();
            buttons["settingsTutorial"].onClick.Invoke();
            bool replay = TutorialActive && !settingsPanel.activeSelf && save.tutorialStep == tutorialStepBeforeReplay;
            buttons["guideHelpClose"].onClick.Invoke();
            bool success = initial && actions >= 19 && confirmedMove && replay && !TutorialActive;
            Debug.Log((success ? "PASS" : "FAIL") + " Unity next-step card: start=" + initial + " actions=" + actions
                + " moveConfirmation=" + confirmedMove + " replay=" + replay);
            Application.Quit(success ? 0 : 1);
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
