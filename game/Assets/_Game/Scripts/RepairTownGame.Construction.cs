using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Building time for new workshops and shop level-ups. While a shop is being built or refitted it serves nobody:
    // builders in hard hats work inside, our technicians wait outside, and a countdown bubble above the shop
    // offers to finish now for diamonds or to halve the wait with an ad.
    public sealed partial class RepairTownGame
    {
        private readonly Button[] buildBubbles = new Button[4];
        // Only the selected shop shows the full card with its two choices; the other sites show a small clock pill
        // that selects the shop when tapped, so several refits at once do not cover the town.
        private readonly bool[] buildBubbleFull = { true, true, true, true };
        private int buildBubbleSelection = -2;
        private readonly GameObject[] buildCrews = new GameObject[4];
        private readonly GameObject[] buildScaffolds = new GameObject[4];
        private readonly Dictionary<GameObject, Pose> workerRest = new Dictionary<GameObject, Pose>();
        private float nextBuildUiRefresh;
        private Action<float> tickConstruction;
        private const int MaxBuildSeconds = 600;

        private string CT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "building": return tr ? "İnşaat" : "Building";
                case "refit": return tr ? "Yenileniyor" : "Refitting";
                case "finishFor": return tr ? "Hemen bitir:" : "Finish now:";
                case "halveAd": return tr ? "Reklamla yarıya indir" : "Halve it with an ad";
                case "halveShort": return tr ? "Yarıya indir" : "Halve";
                case "started": return tr ? "İnşaat başladı! Ustaların dükkân açılınca işe başlar." : "Building started! Your technicians start when it opens.";
                case "levelStarted": return tr ? "Dükkân yenileniyor; kısa süre kapalı." : "The shop is refitting; closed for a moment.";
                case "opened": return tr ? "Dükkân açıldı!" : "The shop is open!";
                case "levelDone": return tr ? "Yenileme bitti: seviye" : "Refit done: level";
                case "closedWhileBuilding": return tr ? "İnşaat sürüyor" : "Building in progress";
                default: return key;
            }
        }

        private void EnsureBuildArrays()
        {
            if (save.buildUntilUtcTicks == null || save.buildUntilUtcTicks.Length < 4) save.buildUntilUtcTicks = new long[4];
            if (save.buildKind == null || save.buildKind.Length < 4) save.buildKind = new int[4];
            if (save.buildAdUsed == null || save.buildAdUsed.Length < 4) save.buildAdUsed = new int[4];
        }

        private bool ShopUnderConstruction(int index)
        {
            if (save.buildUntilUtcTicks == null || index >= save.buildUntilUtcTicks.Length) return false;
            long now = ConstructionUtcNow.Ticks, longest = now + TimeSpan.FromSeconds(MaxBuildSeconds).Ticks;
            if (save.buildUntilUtcTicks[index] > longest) save.buildUntilUtcTicks[index] = longest;
            return save.buildUntilUtcTicks[index] > now;
        }

        private double BuildSecondsLeft(int index)
        {
            return Math.Max(0d, (save.buildUntilUtcTicks[index] - ConstructionUtcNow.Ticks) / (double)TimeSpan.TicksPerSecond);
        }

        private void BuildConstructionUi()
        {
            EnsureBuildArrays();
            foreach (ShopRuntime shop in shops)
            {
                int index = shop.index;
                // A countdown card with two choices: halve the wait with an ad, or finish now with diamonds.
                Button bubble = MakeButton("buildBubble" + index, "", Vector2.zero, new Vector2(340f, 156f), () => { if (!buildBubbleFull[index]) SelectShop(index); }, false, new Color(0.10f, 0.18f, 0.25f, 0.94f));
                RectTransform rect = bubble.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                Text clock = labels["buildBubble" + index];
                clock.fontSize = 28;
                clock.resizeTextMaxSize = 28;
                clock.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                clock.rectTransform.offsetMin = new Vector2(10f, 0f);
                clock.rectTransform.offsetMax = new Vector2(-10f, -6f);
                MakeButton("buildAd" + index, "", new Vector2(-82f, -36f), new Vector2(156f, 64f), () => HalveBuildWithAd(index), false, new Color(0.50f, 0.42f, 0.78f), false, bubble.transform);
                MakeButton("buildGem" + index, "", new Vector2(82f, -36f), new Vector2(156f, 64f), () => FinishBuildWithDiamonds(index), false, Teal, false, bubble.transform);
                foreach (string key in new[] { "buildAd" + index, "buildGem" + index }) { labels[key].fontSize = 22; labels[key].resizeTextMaxSize = 22; }
                bubble.gameObject.SetActive(false);
                buildBubbles[index] = bubble;
                buildCrews[index] = BuildWorkingCrew(shop);
                buildScaffolds[index] = BuildScaffold(shop);
            }
            for (int i = 0; i < shops.Length; i++) ApplyConstructionState(i, false);
        }

        // Three builders in hard hats at the benches, swinging their tools.
        private GameObject BuildCrew(ShopRuntime shop)
        {
            GameObject crew = new GameObject("Construction crew " + shop.index);
            Vector3 c = shop.center;
            Vector3[] spots = { c + new Vector3(-2.6f, 0.08f, 0.7f), c + new Vector3(0.2f, 0.08f, 1.9f), c + new Vector3(2.6f, 0.08f, 0.4f) };
            float[] turns = { 140f, 200f, 220f };
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject builder = CreatePerson("Builder", spots[i], new Color(0.98f, 0.66f, 0.20f), crew.transform, out _, out _, out _, out _);
                builder.transform.rotation = Quaternion.Euler(0f, turns[i], 0f);
                SetAnimation(builder.GetComponentInChildren<Animator>(), "Repair");
                AttachBuilderHelmet(builder);
            }
            crew.SetActive(false);
            return crew;
        }

        // Scaffold poles and planks at the shop front while it is refitted.
        private static GameObject BuildScaffold(ShopRuntime shop)
        {
            GameObject scaffold = new GameObject("Refit scaffold " + shop.index);
            Vector3 c = shop.center;
            Color steel = new Color(0.55f, 0.58f, 0.60f), plank = new Color(0.72f, 0.52f, 0.30f);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -4.3f : 4.3f;
                Cylinder("Scaffold pole", c + new Vector3(x, 1.7f, -2.2f), new Vector3(0.07f, 1.7f, 0.07f), steel, scaffold.transform);
                Cylinder("Scaffold pole", c + new Vector3(x, 1.7f, 3.9f), new Vector3(0.07f, 1.7f, 0.07f), steel, scaffold.transform);
                Cube("Scaffold plank", c + new Vector3(x, 1.9f, 0.85f), new Vector3(0.5f, 0.08f, 6.2f), plank, scaffold.transform);
            }
            Cube("Scaffold plank", c + new Vector3(0f, 3.4f, -2.2f), new Vector3(8.8f, 0.08f, 0.45f), plank, scaffold.transform);
            Cube("Refit barrier", c + new Vector3(0f, 0.45f, -2.55f), new Vector3(3.2f, 0.12f, 0.08f), new Color(0.96f, 0.62f, 0.18f), scaffold.transform);
            scaffold.SetActive(false);
            return scaffold;
        }

        private void StartConstruction(int index, int kind, int seconds)
        {
            EnsureBuildArrays();
            save.buildUntilUtcTicks[index] = ConstructionUtcNow.AddSeconds(seconds).Ticks;
            save.buildKind[index] = kind;
            save.buildAdUsed[index] = 0;
            Debug.Log("[İnşaat] Dükkân " + index + " " + (kind == BuildRules.Opening ? "açılış" : "yenileme") + " " + seconds + " sn");
            ApplyConstructionState(index, false);
            Notice(CT(kind == BuildRules.Opening ? "started" : "levelStarted"));
            Save();
        }

        // Shows the shop as a site (opening) or a refit (level-up), or puts everything back when done.
        private void ApplyConstructionState(int index, bool celebrate)
        {
            ShopRuntime shop = shops[index];
            bool building = ShopUnderConstruction(index);
            int kind = save.buildKind[index];
            if (!building && save.buildUntilUtcTicks[index] != 0)
            {
                save.buildUntilUtcTicks[index] = 0;
                save.buildKind[index] = BuildRules.None;
                if (celebrate)
                {
                    Celebrate();
                    PlaySound(purchaseSound);
                    Notice(kind == BuildRules.Opening ? CT("opened") : CT("levelDone") + " " + (shop.state.masteryLevel + 1));
                }
                Save();
            }
            bool opening = building && kind == BuildRules.Opening;
            bool refit = building && kind == BuildRules.LevelUp;
            if (shop.state.unlocked)
            {
                shop.building.SetActive(!opening);
                shop.lockedCover.SetActive(opening);
            }
            if (buildCrews[index] != null) buildCrews[index].SetActive(building);
            if (building) EvacuateShop(index);
            else EndEvacuation(index);
            if (buildScaffolds[index] != null) buildScaffolds[index].SetActive(refit);
            for (int i = 0; i < shop.stations.Count; i++)
                PositionRefitStaff(shop, shop.stations[i].workerBody, shop.stations[i].workerAnimator, i, refit);
            for (int i = 0; i < shop.helpers.Length; i++)
                PositionRefitStaff(shop, shop.helpers[i].body, shop.helpers[i].animator, MaxStations + i, refit);
            PositionRefitStaff(shop, apprenticeBodies[index], apprenticeAnimators[index], MaxWorkers, refit);
            if (!building && buildBubbles[index] != null) buildBubbles[index].gameObject.SetActive(false);
        }

        private void PositionRefitStaff(ShopRuntime shop, GameObject body, Animator animator, int slot, bool refit)
        {
            if (body == null) return;
            Transform bodyTransform = body.transform;
            if (refit)
            {
                if (!workerRest.ContainsKey(body)) workerRest.Add(body, new Pose(bodyTransform.localPosition, bodyTransform.localRotation));
                RestDuringRefit(shop, bodyTransform, animator, slot);
            }
            else if (workerRest.TryGetValue(body, out Pose rest))
            {
                bodyTransform.SetLocalPositionAndRotation(rest.position, rest.rotation);
                workerRest.Remove(body);
            }
        }

        private static void RestDuringRefit(ShopRuntime shop, Transform body, Animator animator, int slot)
        {
            body.SetPositionAndRotation(shop.center + BuildRules.RefitRestOffset(slot), Quaternion.Euler(0f, 180f, 0f));
            SetAnimation(animator, "Idle");
        }

        private void FinishBuildWithDiamonds(int index)
        {
            if (!ShopUnderConstruction(index)) return;
            int cost = BuildRules.SkipDiamonds(BuildSecondsLeft(index));
            if (save.diamonds < cost) { OpenStore(); return; }
            save.diamonds -= cost;
            save.buildUntilUtcTicks[index] = DateTime.UtcNow.Ticks;
            Debug.Log("[İnşaat] Dükkân " + index + " " + cost + " elmasla bitirildi");
            TickConstruction(0f, true);
            RefreshAll();
        }

        private void HalveBuildWithAd(int index)
        {
            if (!ShopUnderConstruction(index) || save.buildAdUsed[index] != 0 || !RewardReady) return;
            ShowTrackedRewardedAd(ok =>
            {
                if (!ok || !ShopUnderConstruction(index)) return;
                save.buildAdUsed[index] = 1;
                long left = save.buildUntilUtcTicks[index] - DateTime.UtcNow.Ticks;
                save.buildUntilUtcTicks[index] = DateTime.UtcNow.Ticks + left / 2;
                Debug.Log("[İnşaat] Dükkân " + index + " reklamla yarıya indi");
                Save();
                TickConstruction(0f, true);
                RefreshAll();
            });
        }

        private void SkipConstruction(int index)
        {
            if (!ShopUnderConstruction(index)) return;
            int cost = BuildRules.SkipDiamonds(BuildSecondsLeft(index));
            if (save.diamonds >= cost)
            {
                save.diamonds -= cost;
                save.buildUntilUtcTicks[index] = DateTime.UtcNow.Ticks;
                Debug.Log("[İnşaat] Dükkân " + index + " " + cost + " elmasla bitirildi");
                TickConstruction(0f, true);
                RefreshAll();
                return;
            }
            if (save.buildAdUsed[index] == 0 && RewardReady)
            {
                ShowTrackedRewardedAd(ok =>
                {
                    if (!ok || !ShopUnderConstruction(index)) return;
                    save.buildAdUsed[index] = 1;
                    long left = save.buildUntilUtcTicks[index] - DateTime.UtcNow.Ticks;
                    save.buildUntilUtcTicks[index] = DateTime.UtcNow.Ticks + left / 2;
                    Save();
                    RefreshAll();
                });
                return;
            }
            OpenStore();
        }

        // Finishes builds whose time is up, and keeps the countdown bubbles on their shops.
        private void TickConstruction(float dt, bool force = false)
        {
            EnsureBuildArrays();
            for (int i = 0; i < shops.Length; i++)
                if (save.buildUntilUtcTicks[i] != 0 && !ShopUnderConstruction(i)) ApplyConstructionState(i, true);
            if (buildBubbles[0] == null) return;
            int selection = selectedResaleStore >= 0 ? -1 : selectedShop;
            if (selection != buildBubbleSelection) { buildBubbleSelection = selection; force = true; }
            if (!force && Time.unscaledTime < nextBuildUiRefresh) { PositionBuildBubbles(); return; }
            nextBuildUiRefresh = Time.unscaledTime + 0.5f;
            for (int i = 0; i < shops.Length; i++)
            {
                if (!ShopUnderConstruction(i) || buildBubbles[i] == null) continue;
                double left = BuildSecondsLeft(i);
                TimeSpan span = TimeSpan.FromSeconds(Math.Ceiling(left));
                string clock = (span.TotalHours >= 1 ? ((int)span.TotalHours) + ":" : "") + span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00");
                labels["buildBubble" + i].text = CT(save.buildKind[i] == BuildRules.Opening ? "building" : "refit") + "  " + clock;
                bool full = i == selection;
                LayoutBuildBubble(i, full);
                if (!full) continue;
                bool adOffer = save.buildAdUsed[i] == 0;
                Button ad = buttons["buildAd" + i], gem = buttons["buildGem" + i];
                if (ad.gameObject.activeSelf != adOffer) ad.gameObject.SetActive(adOffer);
                ad.interactable = RewardReady;
                labels["buildAd" + i].text = CT("halveShort");
                labels["buildGem" + i].text = DiamondCount(BuildRules.SkipDiamonds(left));
                RectTransform gemRect = gem.GetComponent<RectTransform>();
                gemRect.anchoredPosition = new Vector2(adOffer ? 82f : 0f, -36f);
                gemRect.sizeDelta = new Vector2(adOffer ? 156f : 300f, 64f);
            }
            PositionBuildBubbles();
            RefreshConstructionCard();
        }

        private void LayoutBuildBubble(int index, bool full)
        {
            if (buildBubbleFull[index] == full) return;
            buildBubbleFull[index] = full;
            buildBubbles[index].GetComponent<RectTransform>().sizeDelta = full ? new Vector2(340f, 156f) : new Vector2(236f, 58f);
            Text clock = labels["buildBubble" + index];
            clock.fontSize = clock.resizeTextMaxSize = full ? 28 : 23;
            clock.rectTransform.anchorMin = new Vector2(0f, full ? 0.52f : 0f);
            clock.rectTransform.offsetMin = new Vector2(10f, full ? 0f : 4f);
            clock.rectTransform.offsetMax = new Vector2(-10f, full ? -6f : -4f);
            buttons["buildGem" + index].gameObject.SetActive(full);
            if (!full) buttons["buildAd" + index].gameObject.SetActive(false);
        }

        private void PositionBuildBubbles()
        {
            bool panelOpen = settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf
                || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || MonetizationPanelOpen() || photoMode;
            for (int i = 0; i < shops.Length; i++)
            {
                Button bubble = buildBubbles[i];
                if (bubble == null) continue;
                bool show = !panelOpen && ShopUnderConstruction(i);
                Vector3 screen = show ? gameCamera.WorldToScreenPoint(shops[i].center + new Vector3(0f, 4.2f, 0.9f)) : Vector3.zero;
                show &= screen.z > 0f && screen.x > -150f && screen.x < Screen.width + 150f && screen.y > Screen.height * 0.2f && screen.y < Screen.height * 0.9f;
                if (bubble.gameObject.activeSelf != show) bubble.gameObject.SetActive(show);
                if (!show) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screen, null, out Vector2 local);
                RectTransform rect = bubble.GetComponent<RectTransform>();
                float halfWidth = rect.sizeDelta.x * 0.5f + 8f;
                local.x = Mathf.Clamp(local.x, safeRoot.rect.xMin + halfWidth, safeRoot.rect.xMax - halfWidth);
                if ((rect.anchoredPosition - local).sqrMagnitude > 0.25f) rect.anchoredPosition = local;
            }
        }

        // The shop card says the shop is being built instead of its usual stats.
        private void RefreshConstructionCard()
        {
            if (selectedResaleStore >= 0 || selectedShop < 0 || selectedShop >= shops.Length || !ShopUnderConstruction(selectedShop)) return;
            TimeSpan span = TimeSpan.FromSeconds(Math.Ceiling(BuildSecondsLeft(selectedShop)));
            labels["stats"].text = CT("closedWhileBuilding") + "  •  " + span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00");
        }
    }
}
