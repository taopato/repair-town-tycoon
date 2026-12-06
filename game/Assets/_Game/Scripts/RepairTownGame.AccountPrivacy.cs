using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private GameObject accountPrivacyPanel;
        private bool accountDeletionConfirmed;
        private bool accountDeletionPending;
        private string accountPrivacyStatus;

        private void BuildAccountPrivacy()
        {
            accountPrivacyPanel = ModalCard("Account privacy", new Vector2(760, 940), out Transform card);
            AddModalHeader(card, new Vector2(0, 398), new Vector2(720, 94));
            ModalLabel("accountPrivacyTitle", new Vector2(0, 398), new Vector2(640, 64), 34, Color.white, card);
            ModalLabel("accountPrivacyExplanation", new Vector2(0, 272), new Vector2(670, 142), 24, Road, card);
            MakeButton("accountPolicy", "", new Vector2(0, 129), new Vector2(660, 64),
                () => Application.OpenURL(MonetizationConfig.PrivacyPolicyUrl), false, Navy, false, card);
            MakeButton("accountAds", "", new Vector2(0, 54), new Vector2(660, 64),
                () => AdService.ShowPrivacyOptions(() => RefreshAccountPrivacy()), false, Navy, false, card);
            MakeButton("accountReportAd", "", new Vector2(0, -21), new Vector2(660, 64),
                ReportInappropriateAd, false, Navy, false, card);
            MakeButton("accountDeletionCode", "", new Vector2(0, -96), new Vector2(660, 64),
                CopyAccountDeletionCode, false, Navy, false, card);
            MakeButton("accountDeletionWeb", "", new Vector2(0, -171), new Vector2(660, 64),
                () => { if (friendService?.Configured == true) Application.OpenURL(friendService.DeletionPageUrl); }, false, Navy, false, card);
            MakeButton("accountDelete", "", new Vector2(0, -249), new Vector2(660, 78),
                RequestAccountDeletion, false, Coral, false, card);
            ModalLabel("accountPrivacyStatus", new Vector2(0, -329), new Vector2(670, 74), 24, Navy, card);
            MakeButton("accountPrivacyClose", "", new Vector2(0, -413), new Vector2(580, 70),
                () => { if (!accountDeletionPending) accountPrivacyPanel.SetActive(false); }, false, Teal, false, card);
        }

        private void RefreshAccountPrivacy()
        {
            bool tr = save.language == "tr";
            bool registered = friendService?.Registered == true;
            bool configured = friendService?.Configured == true;
            bool showAds = AdService.PrivacyOptionsRequired;
            labels["accountPrivacyTitle"].text = tr ? "Gizlilik ve hesap" : "Privacy and account";
            labels["accountPrivacyExplanation"].text = accountDeletionConfirmed
                ? (tr ? "Arkadaş profilin, hediyelerin ve sıralama kaydın kalıcı olarak silinecek. Cihazdaki ilerlemen ve satın alma hakların kalır."
                    : "Your Friends profile, gifts and leaderboard scores will be permanently deleted. Local progress and purchase entitlements stay.")
                : registered
                    ? (tr ? "Arkadaş hesabını buradan silebilirsin. Oyunu kaldırmadan önce silme anahtarını saklarsan webden de silebilirsin."
                        : "Delete your Friends account here. Save your deletion key before uninstalling to delete your account on the web.")
                    : (tr ? "Bu cihazda bağlı arkadaş hesabı yok. Önceden sakladığın silme anahtarıyla webden hesabını silebilirsin."
                        : "No Friends account is linked on this device. You can delete an older account on the web with its saved deletion key.");
            labels["accountPolicy"].text = tr ? "Gizlilik politikası" : "Privacy policy";
            labels["accountAds"].text = tr ? "Reklam gizliliği seçenekleri" : "Ad privacy choices";
            labels["accountReportAd"].text = tr ? "Uygunsuz reklamı bildir" : "Report an inappropriate ad";
            labels["accountDeletionCode"].text = tr ? "Silme anahtarını kopyala" : "Copy deletion key";
            labels["accountDeletionWeb"].text = tr ? "Webde hesap silme" : "Account deletion on the web";
            labels["accountDelete"].text = accountDeletionConfirmed
                ? (tr ? "Kalıcı olarak sil" : "Delete permanently")
                : (tr ? "Arkadaş hesabını sil" : "Delete Friends account");
            labels["accountPrivacyClose"].text = accountDeletionConfirmed && !accountDeletionPending
                ? (tr ? "Vazgeç" : "Cancel")
                : (tr ? "Kapat" : "Close");
            labels["accountPrivacyStatus"].text = accountPrivacyStatus;
            buttons["accountAds"].gameObject.SetActive(showAds);
            buttons["accountDeletionCode"].gameObject.SetActive(registered);
            buttons["accountDeletionCode"].interactable = !accountDeletionPending;
            buttons["accountDelete"].gameObject.SetActive(registered && configured);
            buttons["accountDelete"].interactable = !accountDeletionPending;
            buttons["accountDeletionWeb"].interactable = configured && !accountDeletionPending;
            buttons["accountPrivacyClose"].interactable = !accountDeletionPending;
        }

        private void ReportInappropriateAd()
        {
            bool tr = save.language == "tr";
            string subject = tr ? "Repair Town - Uygunsuz reklam bildirimi" : "Repair Town - Inappropriate ad report";
            string body = tr
                ? "Reklamda ne gördün?\nReklamın adı veya reklamveren (görünüyorsa):\nYaklaşık tarih, saat ve saat dilimi:\n"
                : "What did you see in the ad?\nAd or advertiser name (if visible):\nApproximate date, time, and time zone:\n";
            Application.OpenURL("mailto:destek@takosware.com?subject=" + System.Uri.EscapeDataString(subject)
                + "&body=" + System.Uri.EscapeDataString(body));
            accountPrivacyStatus = tr ? "E-posta açılmazsa destek@takosware.com adresine yaz."
                : "If email does not open, write to destek@takosware.com.";
            RefreshAccountPrivacy();
        }

        private void CopyAccountDeletionCode()
        {
            string code = friendService?.DeletionCode;
            if (string.IsNullOrEmpty(code)) return;
            GUIUtility.systemCopyBuffer = code;
            accountPrivacyStatus = save.language == "tr"
                ? "Anahtar kopyalandı. Güvenli bir yerde sakla, başkalarıyla paylaşma."
                : "Key copied. Save it somewhere private and do not share it.";
            RefreshAccountPrivacy();
        }

        private void RequestAccountDeletion()
        {
            if (accountDeletionPending || friendService?.Registered != true) return;
            if (!accountDeletionConfirmed)
            {
                accountDeletionConfirmed = true;
                accountPrivacyStatus = "";
                RefreshAccountPrivacy();
                return;
            }
            accountDeletionPending = true;
            accountPrivacyStatus = save.language == "tr" ? "Hesap siliniyor…" : "Deleting account…";
            RefreshAccountPrivacy();
            friendService.DeleteAccount(deleted =>
            {
                accountDeletionPending = false;
                accountDeletionConfirmed = !deleted;
                if (deleted)
                {
                    friendList = null;
                    friendStatus = "";
                    friendPage = 0;
                    friendActionTarget = null;
                    showBlockedFriends = false;
                    RefreshFriendsUi();
                }
                bool tr = save.language == "tr";
                accountPrivacyStatus = deleted
                    ? (tr ? "Arkadaş hesabın silindi." : "Your Friends account was deleted.")
                    : (tr ? "Hesap silinemedi. Bağlantını kontrol edip yeniden dene."
                        : "The account could not be deleted. Check your connection and try again.");
                RefreshAccountPrivacy();
            });
        }
    }
}
