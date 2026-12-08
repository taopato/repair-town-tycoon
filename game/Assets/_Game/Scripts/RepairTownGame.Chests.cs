using System;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // v22 chests are earned, not bought with diamonds. They wait in "My chests" until the player opens them:
    //   wood     — free every 4 hours (the old free chest timer)
    //   iron     — all three daily goals done
    //   gold     — every 5th town contract (and the real-money 3-chest pack)
    //   diamond  — day 7 of the login week and a finished town
    // The Shop tab shows a badge while a chest is waiting.
    public sealed partial class RepairTownGame
    {
        private GameObject shopTabBadge;
        private Text shopTabBadgeText;

        private string CHT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "myChests": return tr ? "SANDIKLARIM" : "MY CHESTS";
                case "wood": return tr ? "Ahşap" : "Wood";
                case "iron": return tr ? "Demir" : "Iron";
                case "gold": return tr ? "Altın" : "Gold";
                case "diamond": return tr ? "Elmas" : "Diamond";
                case "woodSub": return tr ? "4 saatte bir ücretsiz" : "Free every 4 hours";
                case "ironSub": return tr ? "Günlük görevler" : "Daily goals";
                case "goldSub": return tr ? "Her 5. sözleşme" : "Every 5th contract";
                case "diamondSub": return tr ? "7. gün ve şehir" : "Day 7 and town";
                case "open": return tr ? "Aç" : "Open";
                case "earn": return tr ? "Kazan" : "Earn";
                case "owned": return tr ? "Sende:" : "You have:";
                case "hintIron": return tr ? "Demir sandık: bugünün üç günlük görevini bitir." : "Iron chest: finish today's three daily goals.";
                case "hintGold": return tr ? "Altın sandık: her 5. şehir sözleşmesinde gelir." : "Gold chest: comes with every 5th town contract.";
                case "hintDiamond": return tr ? "Elmas sandık: 7 gün üst üste gir ya da şehri tamamla." : "Diamond chest: log in 7 days in a row or finish the town.";
                case "added": return tr ? "sandık Sandıklarım'a eklendi!" : "chest added to My chests!";
                default: return key;
            }
        }

        private void EnsureChestArray()
        {
            if (save.chests == null || save.chests.Length < 5) save.chests = new int[5];
        }

        private string ChestName(int kind)
        {
            return kind == BoxRules.Iron ? CHT("iron") : kind == BoxRules.Gold ? CHT("gold") : kind == BoxRules.Diamond ? CHT("diamond") : CHT("wood");
        }

        // A chest earned somewhere in the game goes to My chests.
        private void AddChest(int kind, int count = 1, bool quiet = false)
        {
            EnsureChestArray();
            save.chests[kind] += Mathf.Max(1, count);
            if (!quiet) Notice((count > 1 ? count + "× " : "") + ChestName(kind) + " " + CHT("added"));
            PlaySound(rewardSound);
            Debug.Log("[Sandık] " + ChestName(kind) + " x" + count + " kazanıldı");
            MarkSaveDirty();
            RequestRefresh();
        }

        // Shop tiles: wood keeps its timer; the others open from My chests or say how to earn one.
        private void TapChestTile(int kind)
        {
            if (kind == BoxRules.Free) { OpenChest(BoxRules.Free); return; }
            EnsureChestArray();
            if (save.chests[kind] > 0)
            {
                save.chests[kind]--;
                RevealChest(kind);
                return;
            }
            Notice(CHT(kind == BoxRules.Iron ? "hintIron" : kind == BoxRules.Gold ? "hintGold" : "hintDiamond"));
            if (kind == BoxRules.Iron) { shopPanel.SetActive(false); if (!goalsPanel.activeSelf) ToggleGoalsPanel(); }
        }

        // A finished town also gives a diamond chest (called where the completion reward is paid).
        private bool GrantTownChest()
        {
            AddChest(BoxRules.Diamond);
            return true;
        }

        private int ChestsWaiting()
        {
            EnsureChestArray();
            int count = save.chests[BoxRules.Iron] + save.chests[BoxRules.Gold] + save.chests[BoxRules.Diamond];
            if (BoxRules.FreeBoxReady(save.freeChestReadyUtcTicks, DateTime.UtcNow)) count++;
            return count;
        }

        // Red badge with the number of chests waiting, on the Shop tab of the bottom bar.
        private void BuildShopTabBadge()
        {
            if (!buttons.ContainsKey("mobileShop")) return;
            Transform tab = buttons["mobileShop"].transform;
            Transform icon = tab.Find("Navigation icon badge");
            Transform host = icon != null ? icon : tab;
            RectTransform badge = UiPart("Chest badge", host, new Vector2(28f, 26f), new Vector2(34f, 34f), DiscSprite(), new Color(0.86f, 0.18f, 0.22f));
            shopTabBadge = badge.gameObject;
            shopTabBadgeText = UiText("Chest badge count", badge, Vector2.zero, new Vector2(34f, 30f), 20, Color.white);
            shopTabBadgeText.font = buttonFont;
            shopTabBadgeText.resizeTextForBestFit = false;
            shopTabBadgeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            shopTabBadgeText.verticalOverflow = VerticalWrapMode.Overflow;
            shopTabBadge.SetActive(false);
        }

        private void TickShopTabBadge()
        {
            if (shopTabBadge == null || Time.frameCount % 30 != 0) return;
            int waiting = ChestsWaiting();
            if (shopTabBadge.activeSelf != waiting > 0) shopTabBadge.SetActive(waiting > 0);
            shopTabBadgeText.text = waiting > 9 ? "9+" : waiting.ToString();
        }
    }
}
