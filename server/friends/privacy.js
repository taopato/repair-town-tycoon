'use strict';
// Gizlilik politikası sayfası (Türkçe + İngilizce). Mağaza kayıtlarında kullanılacak herkese açık adres:
//   https://<alan-adı>/repairtown/api/privacy
// İletişim satırı PRIVACY_CONTACT ortam değişkeninden gelir; boşsa mağaza sayfasındaki geliştirici iletişimi gösterilir.

const UPDATED = '4 Aralık 2026 / December 4, 2026';

const escapeHtml = (text) => String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

function contactLine(contact, tr) {
  if (contact) return escapeHtml(contact);
  return tr ? 'Uygulamanın mağaza sayfasında yazan geliştirici iletişim bilgisi' : 'The developer contact shown on the app’s store page';
}

function turkish(contact) {
  return `
<h2>Gizlilik Politikası — Repair Town Tycoon</h2>
<p>Son güncelleme: ${UPDATED}</p>
<p>Repair Town Tycoon, hesap açmanızı gerektirmeyen bir mobil oyundur. Bu sayfa hangi verilerin neden işlendiğini anlatır.</p>

<h3>Cihazınızda saklananlar</h3>
<p>Oyun ilerlemeniz (jeton, elmas, dükkânlar, ayarlar, takma adınız) yalnızca cihazınızda saklanır. Uygulamayı silerseniz bu veriler de silinir.</p>

<h3>Arkadaş ve hediye özelliği</h3>
<p>Arkadaş özelliğini kullandığınızda sunucumuza şunlar gönderilir: takma adınız, şehir adınız, cihaza özgü rastgele bir kimliğin tek yönlü özeti (SHA-256; ham kimlik saklanmaz), arkadaş kodunuz, arkadaş listeniz ve gönderilen/alınan hediyeler. Bu veriler yalnızca arkadaş ve hediye özelliğini çalıştırmak için kullanılır, satılmaz ve reklam için kullanılmaz. Gerçek adınızı, e-postanızı veya telefon numaranızı sormayız.</p>

<p>Konveyör arkadaş sıralamasını açtığınızda haftanın en iyi skorunuz arkadaş profilinizle eşleşir. Sıralamada yalnızca arkadaşlarınız takma adınızı ve skorunuzu görür.</p>

<h3>İlk oturum ölçümü</h3>
<p>İlk on dakikada ulaşılan dakika, öğretici adımı, ilk tezgâh ve ilk vardiya durumu, bu oturuma özel rastgele bir kodla oyun akışını ölçmek için gönderilebilir. Bu ölçüm takma adınızı, arkadaş kodunuzu, reklam kimliğinizi veya cihaz kimliğinizi içermez. Ölçüm özetleri son 14 günlük oturumları kapsar.</p>

<h3>Hata raporları</h3>
<p>Oyun açılışta çökerse, hatanın çözülmesi için cihaz modeli, işletim sistemi sürümü, bellek miktarı, uygulama sürümü ve son birkaç teknik günlük satırı sunucumuza gönderilir. Kişisel bilgi içermez.</p>

<h3>Reklamlar</h3>
<p>Oyun, ödüllü ve geçiş reklamları göstermek için Google AdMob kullanır. Google, reklam kimliğinizi (iOS’ta IDFA, Android’de reklam kimliği), cihaz bilgilerini ve IP adresinizi reklam sunmak ve ölçmek için işleyebilir. iOS’ta reklam kimliğine erişmeden önce izninizi isteriz; reddedebilirsiniz ve oyun yine çalışır. Ayrıntılar: <a href="https://policies.google.com/technologies/ads">policies.google.com/technologies/ads</a>. Reklam kişiselleştirmesini cihaz ayarlarınızdan sınırlayabilirsiniz.</p>

<h3>Uygulama içi satın alımlar</h3>
<p>Satın alımlar Apple App Store veya Google Play üzerinden yapılır. Ödeme bilgilerinize erişmeyiz; yalnızca satın alımın doğrulandığı bilgisini alırız.</p>

<h3>Çocuklar</h3>
<p>Oyun 13 yaşından küçük çocuklara yönelik değildir ve bilerek onlardan kişisel veri toplamayız.</p>

<h3>Haklarınız ve silme</h3>
<p>Arkadaş sunucusundaki verinizin silinmesini isteyebilirsiniz. Bunun için aşağıdaki iletişim bilgisine arkadaş kodunuzla birlikte yazın. Cihazdaki verileri uygulamayı silerek kaldırabilirsiniz.</p>

<h3>İletişim</h3>
<p>${contactLine(contact, true)}</p>`;
}

function english(contact) {
  return `
<h2>Privacy Policy — Repair Town Tycoon</h2>
<p>Last updated: ${UPDATED}</p>
<p>Repair Town Tycoon is a mobile game that does not require an account. This page explains what data is processed and why.</p>

<h3>Stored on your device</h3>
<p>Your game progress (coins, diamonds, shops, settings, nickname) is stored only on your device. Uninstalling the app removes it.</p>

<h3>Friends and gifts</h3>
<p>If you use the friends feature, our server receives: your nickname, your city name, a one-way hash (SHA-256) of a random device-specific identifier (the raw identifier is not stored), your friend code, your friend list and the gifts you send or receive. This data is used only to run the friends and gifts feature; it is not sold and not used for advertising. We never ask for your real name, email address or phone number.</p>

<p>When you open the Conveyor friend rankings, your best score for the week is linked to your friends profile. Only your friends can see your nickname and score in the rankings.</p>

<h3>First-session measurement</h3>
<p>During the first ten minutes, we may receive the minute reached, tutorial step, first bench, and first shift status with a random code for that session. This measurement contains no nickname, friend code, advertising identifier, or device identifier. Rollup reports cover the latest 14 days of sessions.</p>

<h3>Crash reports</h3>
<p>If the game crashes at launch, we receive the device model, operating system version, memory size, app version and the last few technical log lines so the problem can be fixed. No personal information is included.</p>

<h3>Advertising</h3>
<p>The game uses Google AdMob to show rewarded and interstitial ads. Google may process your advertising ID (IDFA on iOS, advertising ID on Android), device information and IP address to deliver and measure ads. On iOS we ask for your permission before accessing the advertising ID; you may decline and the game still works. Details: <a href="https://policies.google.com/technologies/ads">policies.google.com/technologies/ads</a>. You can limit ad personalization in your device settings.</p>

<h3>In-app purchases</h3>
<p>Purchases are processed by the Apple App Store or Google Play. We do not receive your payment details, only confirmation that a purchase was completed.</p>

<h3>Children</h3>
<p>The game is not directed at children under 13 and we do not knowingly collect personal data from them.</p>

<h3>Your rights and deletion</h3>
<p>You may ask for your data on the friends server to be deleted: write to the contact below and include your friend code. Data on your device is removed by uninstalling the app.</p>

<h3>Contact</h3>
<p>${contactLine(contact, false)}</p>`;
}

function page(contact) {
  return `<!doctype html>
<html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Repair Town Tycoon — Gizlilik / Privacy</title>
<style>body{font:16px/1.55 system-ui,sans-serif;max-width:720px;margin:0 auto;padding:24px;color:#1b2a3a}h2{margin-top:0}h3{margin:1.4em 0 .3em}hr{margin:40px 0;border:0;border-top:1px solid #ccd}a{color:#1a6fb0}</style>
</head><body>${turkish(contact)}<hr>${english(contact)}</body></html>`;
}

module.exports = { page };
