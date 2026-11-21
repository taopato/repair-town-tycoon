using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Side games (Lucky Chests, Parts Match): shared texts and the hooks the Rewards panel and LateUpdate call.
    public sealed partial class RepairTownGame
    {
        private const int SideGameLucky = 0, SideGameMatch = 1;
        private static readonly Color SideCardWhite = new Color(0.995f, 0.99f, 0.955f);
        private static readonly Color SideDiamondBlue = new Color(0.45f, 0.80f, 1f);
        private float sideGamesNextRefresh;

        private string GT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "luckyTitle": return tr ? "ŞANSLI SANDIKLAR" : "LUCKY CHESTS";
                case "luckyHint": return tr ? "Sandıklar karışır, birini seç; içindeki ödül senin!" : "The chests shuffle, pick one and keep its prize!";
                case "luckyOdds": return tr ? "Her sandığın şansı" : "Odds for every chest";
                case "luckyPrize0": return tr ? "10 dk altın" : "10 min of gold";
                case "luckyPrize1": return tr ? "30 dk altın" : "30 min of gold";
                case "luckyPrize2": return tr ? "2 elmas" : "2 diamonds";
                case "luckyShuffle": return tr ? "Sandıklar karışıyor..." : "Shuffling...";
                case "luckyPick": return tr ? "Bir sandık seç!" : "Pick a chest!";
                case "luckyLimits": return tr ? "Günde 1 ücretsiz ve 2 reklamlı oyun" : "1 free and 2 ad plays per day";
                case "luckyRow": return tr ? "Şanslı Sandıklar" : "Lucky Chests";
                case "luckyRowHint": return tr ? "Bir sandık seç, ödülü kap" : "Pick a chest, grab the prize";
                case "matchTitle": return tr ? "PARÇA EŞLE" : "PARTS MATCH";
                case "matchHint": return tr ? "Aynı iki parçayı bul. 45 saniyen var!" : "Find the matching parts. You have 45 seconds!";
                case "matchTime": return tr ? "Süre" : "Time";
                case "matchMoves": return tr ? "Hamle" : "Moves";
                case "matchPairs": return tr ? "Çift" : "Pairs";
                case "matchRewards": return tr ? "6 çift: 20 dk altın + 1 elmas  •  4+ çift: 10 dk  •  Diğer: 3 dk" : "6 pairs: 20 min of gold + 1 diamond  •  4+ pairs: 10 min  •  Less: 3 min";
                case "matchAll": return tr ? "Hepsini buldun!" : "All pairs found!";
                case "matchTimeUp": return tr ? "Süre doldu!" : "Time's up!";
                case "matchLimits": return tr ? "Günde 2 ücretsiz ve 2 reklamlı oyun" : "2 free and 2 ad plays per day";
                case "matchRow": return tr ? "Parça Eşle" : "Parts Match";
                case "matchRowHint": return tr ? "Eşleri bul, altın kazan" : "Match the parts, earn gold";
                case "playFree": return tr ? "Ücretsiz oyna" : "Play free";
                case "playAd": return tr ? "Reklam izle ve oyna" : "Watch an ad to play";
                case "noPlays": return tr ? "Bugünlük bitti, yarın gel" : "Done for today, come back tomorrow";
                case "adShort": return tr ? "reklamla" : "with ad";
                case "close": return tr ? "Kapat" : "Close";
                default: return key;
            }
        }

        private void BuildSideGames()
        {
            BuildLuckyChestsPanel();
            BuildPartsMatchPanel();
        }

        private bool SideGamePanelOpen()
        {
            return (luckyPanel != null && luckyPanel.activeSelf) || (matchPanel != null && matchPanel.activeSelf);
        }

        private void TickSideGames(float unscaledDt)
        {
            if (luckyPanel != null && luckyPanel.activeSelf) TickLuckyChests(unscaledDt);
            if (matchPanel != null && matchPanel.activeSelf) TickPartsMatch(unscaledDt);
            // Once a second: ad readiness and the UTC day can change while a panel is open.
            if (!SideGamePanelOpen() || Time.unscaledTime < sideGamesNextRefresh) return;
            sideGamesNextRefresh = Time.unscaledTime + 1f;
            if (luckyPanel.activeSelf) RefreshLuckyUi();
            if (matchPanel.activeSelf) RefreshMatchUi();
        }

        // Row caption for the Rewards panel: name, free plays left (or ad plays) and a one-line hint.
        private string SideGamesRowText(int which)
        {
            DateTime now = DateTime.UtcNow;
            bool lucky = which == SideGameLucky;
            int free = lucky ? LuckyChestRules.FreePlaysLeft(save, now) : PartsMatchRules.FreePlaysLeft(save, now);
            int ads = lucky ? LuckyChestRules.AdPlaysLeft(save, now) : PartsMatchRules.AdPlaysLeft(save, now);
            int perDay = lucky ? LuckyChestRules.FreePlaysPerDay : PartsMatchRules.FreePlaysPerDay;
            string count = free > 0 || ads <= 0 ? free + "/" + perDay : GT("adShort") + " " + ads;
            return GT(lucky ? "luckyRow" : "matchRow") + "  (" + count + ")\n" + GT(lucky ? "luckyRowHint" : "matchRowHint");
        }

        private bool SideGameAvailable(int which)
        {
            DateTime now = DateTime.UtcNow;
            bool lucky = which == SideGameLucky;
            int free = lucky ? LuckyChestRules.FreePlaysLeft(save, now) : PartsMatchRules.FreePlaysLeft(save, now);
            int ads = lucky ? LuckyChestRules.AdPlaysLeft(save, now) : PartsMatchRules.AdPlaysLeft(save, now);
            return free > 0 || (ads > 0 && AdService.RewardedReady);
        }

        // Free play first, otherwise a rewarded ad; start runs only after the play is counted.
        private void StartSidePlay(Func<bool, bool> usePlay, Func<int> adsLeft, Action start)
        {
            if (usePlay(false)) { start(); return; }
            if (adsLeft() <= 0) { Notice(GT("noPlays")); return; }
            AdService.ShowRewarded(earned =>
            {
                if (!earned) { Notice(T("adNoReward")); return; }
                if (usePlay(true)) start();
            });
        }

        private string SidePlayCaption(int free, int ads)
        {
            return free > 0 ? GT("playFree") + "  (" + free + ")" : ads > 0 ? GT("playAd") + "  (" + ads + ")" : GT("noPlays");
        }

        private string SideRewardText(long coins, int diamonds)
        {
            string text = coins > 0 ? "+" + coins.ToString("N0") + " " + T("coins") : "";
            if (diamonds > 0) text += (text.Length > 0 ? "  " : "") + "+" + diamonds + " " + T("diamonds");
            return text;
        }

        private static RectTransform SideImage(Transform parent, string name, Vector2 position, Vector2 size, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = sprite != null;
            image.raycastTarget = false;
            return rect;
        }

        // Transparent tap target; the art sits in its children.
        private static Button SideTapTarget(Transform parent, string name, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            obj.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            Button button = obj.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            return button;
        }

        private static Sprite PrizeSprite(int prize) { return prize == LuckyChestRules.DiamondPrize ? MobileIconFactory.Icon(9) : CoinSprite(); }

        private static Color PrizeColor(int prize) { return prize == LuckyChestRules.DiamondPrize ? SideDiamondBlue : Color.white; }
    }
}
