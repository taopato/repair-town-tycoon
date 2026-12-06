using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Arkadaşlar: kodla ekleme, günde bir hediye, gelen hediyeleri altın olarak alma, 3 hediyede +2 elmas.
    public sealed partial class RepairTownGame
    {
        private const int FriendRows = 6;
        private const int FriendGiftClaimCap = 10;
        private const int FriendBonusDiamonds = 2;
        private const double FriendGiftSeconds = 600;

        private GameObject friendsPanel;
        private FriendService friendService;
        private FriendListResult friendList;
        private InputField friendCodeInput;
        private readonly GameObject[] friendRowObjects = new GameObject[FriendRows];
        private GameObject friendEmptyCard;
        private readonly string[] friendRowIds = new string[FriendRows];
        private readonly List<GameObject> friendOnlineWidgets = new List<GameObject>();
        private int friendPage;
        private bool friendLoading;
        private string friendStatus = "";
        private string friendRemoveArmed = "";
        private float friendRemoveUntil;

        private void BuildFriendsPanel()
        {
            friendService = new FriendService(this, () => save, Save);
            friendsPanel = ModalCard("Friends", new Vector2(760f, 1140f), out Transform card);
            friendsPanel.AddComponent<PanelPop>();
            AddModalHeader(card, new Vector2(0f, 505f), new Vector2(720f, 100f));
            ModalLabel("frTitle", new Vector2(0f, 505f), new Vector2(640f, 65f), 38, Color.white, card);
            StyleRibbonHeader(card, new Color(0.55f, 0.36f, 0.75f));
            ModalLabel("frStatus", new Vector2(0f, 430f), new Vector2(690f, 46f), 21, Road, card);

            ModalLabel("frCode", new Vector2(-135f, 360f), new Vector2(420f, 72f), 40, Navy, card);
#if RT_SHARE
            friendOnlineWidgets.Add(MakeButton("frCopy", "", new Vector2(150f, 360f), new Vector2(140f, 64f), CopyFriendCode, false, Navy, false, card).gameObject);
            friendOnlineWidgets.Add(MakeButton("frShare", "", new Vector2(295f, 360f), new Vector2(130f, 64f), ShareFriendCode, false, Teal, false, card).gameObject);
#else
            friendOnlineWidgets.Add(MakeButton("frCopy", "", new Vector2(220f, 360f), new Vector2(200f, 64f), CopyFriendCode, false, Navy, false, card).gameObject);
#endif
            friendCodeInput = MakeNameInput("Friend code input", new Vector2(-110f, 275f), card);
            friendCodeInput.GetComponent<RectTransform>().sizeDelta = new Vector2(460f, 70f);
            friendCodeInput.onEndEdit.RemoveAllListeners();
            friendCodeInput.characterLimit = 8;
            friendCodeInput.contentType = InputField.ContentType.Alphanumeric;
            friendCodeInput.placeholder = FriendPlaceholder(friendCodeInput.transform);
            friendOnlineWidgets.Add(friendCodeInput.gameObject);
            friendOnlineWidgets.Add(MakeButton("frAdd", "", new Vector2(245f, 275f), new Vector2(200f, 70f), AddFriendFromInput, false, Teal, false, card).gameObject);
            ModalLabel("frDaily", new Vector2(0f, 205f), new Vector2(700f, 44f), 22, Road, card);

            for (int i = 0; i < FriendRows; i++)
            {
                int index = i;
                RectTransform row = UiBlock(card, "Friend row " + i, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f - i * 84f), new Vector2(700f, 76f), new Color(1f, 0.995f, 0.97f));
                ModalLabel("frName" + i, new Vector2(-140f, 0f), new Vector2(400f, 70f), 24, Navy, row);
                labels["frName" + i].alignment = TextAnchor.MiddleLeft;
                MakeButton("frGift" + i, "", new Vector2(165f, 0f), new Vector2(160f, 60f), () => SendFriendGift(index), false, Gold, false, row);
                MakeButton("frRemove" + i, "", new Vector2(300f, 0f), new Vector2(90f, 56f), () => RemoveFriendAt(index), false, Coral, false, row);
                friendRowObjects[i] = row.gameObject;
            }
            // A soft card keeps the empty list from reading as a blank hole in the panel.
            friendEmptyCard = UiBlock(card, "Friend empty card", new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(640f, 300f), new Color(0.93f, 0.9f, 0.98f)).gameObject;
            ModalLabel("frEmpty", new Vector2(0f, -20f), new Vector2(580f, 260f), 28, Navy, card);

            friendOnlineWidgets.Add(MakeButton("frPrev", "<", new Vector2(-200f, -380f), new Vector2(130f, 60f), () => { friendPage--; RefreshFriendsUi(); }, false, Navy, false, card).gameObject);
            ModalLabel("frPage", new Vector2(0f, -380f), new Vector2(240f, 50f), 24, Road, card);
            friendOnlineWidgets.Add(MakeButton("frNext", ">", new Vector2(200f, -380f), new Vector2(130f, 60f), () => { friendPage++; RefreshFriendsUi(); }, false, Navy, false, card).gameObject);
            friendOnlineWidgets.Add(MakeButton("frClaim", "", new Vector2(0f, -455f), new Vector2(580f, 72f), ClaimFriendGifts, false, Gold, false, card).gameObject);
            MakeButton("frCreate", "", new Vector2(0f, -218f), new Vector2(580f, 74f), ReloadFriends, false, Teal, false, card);
            MakeButton("frClose", "", new Vector2(0f, -528f), new Vector2(580f, 60f), () => friendsPanel.SetActive(false), false, Coral, false, card);
            friendsPanel.SetActive(false);
        }

        private Text FriendPlaceholder(Transform input)
        {
            GameObject obj = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(input, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24, 6); rect.offsetMax = new Vector2(-24, -6);
            Text text = obj.GetComponent<Text>();
            text.font = font; text.fontSize = 25; text.alignment = TextAnchor.MiddleLeft;
            text.color = new Color(Road.r, Road.g, Road.b, 0.55f);
            text.raycastTarget = false;
            labels["frCodePlaceholder"] = text;
            return text;
        }

        private void OpenFriendsPanel()
        {
            if (friendsPanel == null) return;
            friendStatus = "";
            friendRemoveArmed = "";
            friendsPanel.SetActive(true);
            if (friendService?.Registered == true) ReloadFriends();
            RefreshFriendsUi();
        }

        private bool FriendsPanelOpen()
        {
            return friendsPanel != null && friendsPanel.activeSelf;
        }

        private void ReloadFriends()
        {
            if (friendService == null || !friendService.Configured || friendLoading) return;
            friendLoading = true;
            RefreshFriendsUi();
            friendService.EnsureReady((ready, error) =>
            {
                if (!ready) { friendLoading = false; FriendFailed(error); return; }
                friendService.LoadFriends((ok, list, listError) =>
                {
                    friendLoading = false;
                    if (ok) { friendList = list; friendStatus = ""; }
                    else FriendFailed(listError);
                    RefreshFriendsUi();
                });
            });
        }

        private void FriendFailed(string error)
        {
            friendStatus = FriendErrorText(error);
            RefreshFriendsUi();
        }

        private void CopyFriendCode()
        {
            if (friendService == null || friendService.Code.Length == 0) return;
            GUIUtility.systemCopyBuffer = friendService.Code;
            Haptics.Tap();
            Notice(FT("copied"));
        }

#if RT_SHARE
        private void ShareFriendCode()
        {
            if (friendService == null || friendService.Code.Length == 0) return;
            new NativeShare().SetSubject(T("title")).SetText(FT("shareText") + " " + friendService.Code).Share();
        }
#endif

        private void AddFriendFromInput()
        {
            string code = (friendCodeInput.text ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
            if (code.Length != 6) { Notice(FT("badCode")); return; }
            if (code == friendService.Code) { Notice(FT("self")); return; }
            friendService.EnsureReady((ready, error) =>
            {
                if (!ready) { FriendFailed(error); return; }
                friendService.AddFriend(code, (ok, result, addError) =>
                {
                    if (!ok) { Notice(FriendErrorText(addError)); return; }
                    friendCodeInput.text = "";
                    PlaySound(rewardSound);
                    Haptics.Tap();
                    Notice(FT("added") + " " + FriendName(result.name));
                    ReloadFriends();
                });
            });
        }

        private FriendInfo FriendAtRow(int row)
        {
            string id = friendRowIds[row];
            if (friendList == null || string.IsNullOrEmpty(id)) return null;
            return friendList.friends.Find(f => f.playerId == id);
        }

        private void SendFriendGift(int row)
        {
            FriendInfo friend = FriendAtRow(row);
            if (friend == null || !friend.canGiftToday || friendService.Busy) return;
            friendService.SendGift(friend.playerId, (ok, result, error) =>
            {
                if (!ok)
                {
                    if (error == "already_sent") friend.canGiftToday = false;
                    Notice(FriendErrorText(error));
                    RefreshFriendsUi();
                    return;
                }
                friend.canGiftToday = false;
                friendList.sentToday = result.sentToday;
                if (result.bonusEarned)
                {
                    friendList.bonusEarnedToday = true;
                    save.diamonds += FriendBonusDiamonds;
                    PlaySound(purchaseSound);
                    Celebrate();
                    Notice(FT("bonus"));
                    Save();
                    RefreshAll();
                }
                else
                {
                    PlaySound(rewardSound);
                    Haptics.Tap();
                    Notice(FT("giftSent") + " " + FriendName(friend.name));
                }
                RefreshFriendsUi();
            });
            RefreshFriendsUi();
        }

        private void RemoveFriendAt(int row)
        {
            FriendInfo friend = FriendAtRow(row);
            if (friend == null || friendService.Busy) return;
            if (friendRemoveArmed != friend.playerId || Time.unscaledTime > friendRemoveUntil)
            {
                friendRemoveArmed = friend.playerId;
                friendRemoveUntil = Time.unscaledTime + 3f;
                RefreshFriendsUi();
                return;
            }
            friendRemoveArmed = "";
            friendService.RemoveFriend(friend.playerId, (ok, _, error) =>
            {
                if (!ok) { Notice(FriendErrorText(error)); return; }
                friendList.friends.Remove(friend);
                Notice(FT("removed"));
                RefreshFriendsUi();
                ReloadFriends();
            });
        }

        private void ClaimFriendGifts()
        {
            if (friendList == null || friendList.pendingGifts <= 0 || friendService.Busy) return;
            friendService.ClaimGifts(FriendGiftClaimCap, (ok, result, error) =>
            {
                if (!ok) { Notice(FriendErrorText(error)); return; }
                friendList.pendingGifts = result.remaining;
                int count = Mathf.Min(result.count, FriendGiftClaimCap);
                if (count <= 0) { RefreshFriendsUi(); return; }
                long coins = Math.Max(25, TimeSkipCoins(FriendGiftSeconds)) * count;
                PlayerProfileStats.CreditCoins(save, coins);
                PlaySound(purchaseSound);
                Celebrate(); // Haptics.Success() burada çalışır
                Notice("+" + coins.ToString("N0") + " " + T("coins") + "  (" + count + " " + FT("gifts") + ")");
                Save();
                RefreshAll();
                RefreshFriendsUi();
            });
            RefreshFriendsUi();
        }

        private void RefreshFriendsUi()
        {
            if (friendsPanel == null || !friendsPanel.activeSelf) return;
            bool configured = friendService != null && friendService.Configured;
            bool busy = friendLoading || (friendService != null && friendService.Busy);
            bool registered = configured && friendService.Registered;
            labels["frTitle"].text = FT("title");
            labels["frClose"].text = T("continue");
            labels["frCopy"].text = FT("copy");
#if RT_SHARE
            labels["frShare"].text = FT("share");
#endif
            labels["frAdd"].text = FT("add");
            labels["frCodePlaceholder"].text = FT("codeHint");
            foreach (GameObject widget in friendOnlineWidgets) widget.SetActive(registered);
            labels["frCreate"].text = FT("create");
            buttons["frCreate"].gameObject.SetActive(configured && !registered);
            buttons["frCreate"].interactable = !busy;

            if (!registered)
            {
                friendList = null;
                labels["frStatus"].text = friendStatus.Length > 0 ? friendStatus : busy ? FT("loading") : "";
                labels["frCode"].text = "";
                labels["frDaily"].text = "";
                labels["frPage"].text = "";
                labels["frEmpty"].text = configured ? FT("createHint") : FT("soon");
                friendEmptyCard.SetActive(true);
                foreach (GameObject row in friendRowObjects) row.SetActive(false);
                return;
            }

            string code = friendService.Code;
            labels["frCode"].text = FT("myCode") + " " + (code.Length > 0 ? code : "------");
            labels["frStatus"].text = friendStatus.Length > 0 ? friendStatus : busy ? FT("loading") : FT("hint");
            int threshold = friendList != null ? Math.Max(1, friendList.bonusThreshold) : 3;
            int sent = friendList != null ? friendList.sentToday : 0;
            labels["frDaily"].text = friendList == null ? "" : friendList.bonusEarnedToday
                ? FT("bonusDone")
                : string.Format(FT("daily"), Math.Min(sent, threshold), threshold, FriendBonusDiamonds);
            buttons["frAdd"].interactable = !busy;
            buttons["frCopy"].interactable = code.Length > 0;
            int pending = friendList != null ? friendList.pendingGifts : 0;
            labels["frClaim"].text = FT("claim") + " (" + pending + ")";
            buttons["frClaim"].interactable = pending > 0 && !busy;

            List<FriendInfo> friends = friendList != null && friendList.friends != null ? friendList.friends : new List<FriendInfo>();
            int pages = Math.Max(1, (friends.Count + FriendRows - 1) / FriendRows);
            friendPage = Mathf.Clamp(friendPage, 0, pages - 1);
            buttons["frPrev"].gameObject.SetActive(pages > 1);
            buttons["frNext"].gameObject.SetActive(pages > 1);
            buttons["frPrev"].interactable = friendPage > 0;
            buttons["frNext"].interactable = friendPage < pages - 1;
            labels["frPage"].text = pages > 1 ? (friendPage + 1) + " / " + pages : "";
            labels["frEmpty"].text = friends.Count > 0 ? "" : friendList == null ? (busy ? FT("loading") : "") : FT("empty");
            friendEmptyCard.SetActive(labels["frEmpty"].text.Length > 0);

            for (int i = 0; i < FriendRows; i++)
            {
                int index = friendPage * FriendRows + i;
                FriendInfo friend = index < friends.Count ? friends[index] : null;
                friendRowObjects[i].SetActive(friend != null);
                friendRowIds[i] = friend != null ? friend.playerId : "";
                if (friend == null) continue;
                string place = string.IsNullOrEmpty(friend.city) ? "" : friend.city + "  •  ";
                labels["frName" + i].text = FriendName(friend.name) + "\n" + place + LastSeenText(friend.lastSeenUtc);
                labels["frGift" + i].text = friend.canGiftToday ? FT("gift") : FT("sent");
                buttons["frGift" + i].interactable = friend.canGiftToday && !busy;
                bool armed = friendRemoveArmed == friend.playerId && Time.unscaledTime <= friendRemoveUntil;
                labels["frRemove" + i].text = armed ? FT("sure") : FT("remove");
                buttons["frRemove" + i].interactable = !busy;
            }
        }

        private string FriendName(string name)
        {
            return string.IsNullOrEmpty(name) ? FT("anon") : name;
        }

        private string LastSeenText(string iso)
        {
            if (!DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime seen)) return "";
            int days = (int)(DateTime.UtcNow.Date - seen.Date).TotalDays;
            return days <= 0 ? FT("today") : days == 1 ? FT("yesterday") : string.Format(FT("daysAgo"), days);
        }

        private string FriendErrorText(string error)
        {
            switch (error)
            {
                case "not_configured": return FT("soon");
                case "busy": return FT("loading");
                case "code_not_found": case "bad_code": return FT("badCode");
                case "self": return FT("self");
                case "already_friends": return FT("already");
                case "friend_limit": return FT("limit");
                case "their_friend_limit": return FT("theirLimit");
                case "already_sent": return FT("sent");
                case "rate_limited": return FT("slow");
                default: return FT("offline");
            }
        }

        private string FT(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "title": return tr ? "Arkadaşlar" : "Friends";
                case "create": return tr ? "Arkadaş hesabı oluştur" : "Create Friends account";
                case "createHint": return tr
                    ? "Hediyeleşmek için isteğe bağlı bir hesap aç. Takma adın ve şehir adın arkadaşlarına görünür. Hesabını Ayarlar → Gizlilik ve hesap bölümünden silebilirsin."
                    : "Create an optional account to exchange gifts. Friends can see your nickname and town name. Delete the account in Settings → Privacy and account.";
                case "hint": return tr ? "Her gün arkadaşlarına hediye gönder, gelen hediyelerle altın kazan." : "Send friends a gift every day and earn gold from gifts you get.";
                case "soon": return tr ? "Arkadaşlar yakında geliyor!\nKodunla arkadaş ekleyip hediyeleşebileceksin." : "Friends are coming soon!\nYou will add friends by code and trade gifts.";
                case "loading": return tr ? "Yükleniyor..." : "Loading...";
                case "myCode": return tr ? "Kodum:" : "My code:";
                case "copy": return tr ? "Kopyala" : "Copy";
                case "share": return tr ? "Paylaş" : "Share";
                case "copied": return tr ? "Kod kopyalandı" : "Code copied";
                case "shareText": return tr ? "Tamirci Mahallesi'nde arkadaşım ol! Kodum:" : "Be my friend in Repair Town! My code:";
                case "codeHint": return tr ? "Arkadaş kodu" : "Friend code";
                case "add": return tr ? "Ekle" : "Add";
                case "added": return tr ? "Arkadaş eklendi:" : "Friend added:";
                case "badCode": return tr ? "Bu kodla oyuncu bulunamadı" : "No player with that code";
                case "self": return tr ? "Kendi kodunu ekleyemezsin" : "That is your own code";
                case "already": return tr ? "Zaten arkadaşsınız" : "Already friends";
                case "limit": return tr ? "En fazla 50 arkadaş ekleyebilirsin" : "You can have up to 50 friends";
                case "theirLimit": return tr ? "Bu oyuncunun arkadaş listesi dolu" : "Their friend list is full";
                case "daily": return tr ? "Bugün gönderilen hediye: {0}/{1}  •  {1} hediyede +{2} elmas" : "Gifts sent today: {0}/{1}  •  +{2} diamonds at {1}";
                case "bonusDone": return tr ? "Bugünün elmas ödülü alındı. Yarın yine gönder!" : "Today's diamond bonus earned. Send again tomorrow!";
                case "bonus": return tr ? "+2 elmas! Bugün 3 arkadaşına hediye gönderdin." : "+2 diamonds! You sent gifts to 3 friends today.";
                case "gift": return tr ? "Hediye" : "Gift";
                case "sent": return tr ? "Gönderildi" : "Sent";
                case "giftSent": return tr ? "Hediye gönderildi:" : "Gift sent to";
                case "gifts": return tr ? "hediye" : "gifts";
                case "claim": return tr ? "Hediyeleri al" : "Claim gifts";
                case "remove": return tr ? "Sil" : "Remove";
                case "sure": return tr ? "Emin?" : "Sure?";
                case "removed": return tr ? "Arkadaş silindi" : "Friend removed";
                case "empty": return tr ? "Henüz arkadaşın yok.\nKodunu paylaş ya da bir arkadaşının kodunu ekle." : "No friends yet.\nShare your code or add a friend's code.";
                case "anon": return tr ? "Usta" : "Fixer";
                case "today": return tr ? "bugün" : "today";
                case "yesterday": return tr ? "dün" : "yesterday";
                case "daysAgo": return tr ? "{0} gün önce" : "{0} days ago";
                case "slow": return tr ? "Çok hızlı! Biraz bekleyip tekrar dene." : "Too fast! Wait a moment and retry.";
                case "offline": return tr ? "Sunucuya ulaşılamadı. Sonra tekrar dene." : "Could not reach the server. Try again later.";
                default: return key;
            }
        }
    }
}
