'use strict';
// Gizlilik politikası sayfası (Türkçe + İngilizce). Mağaza kayıtlarında kullanılacak herkese açık adres:
//   https://<alan-adı>/repairtown/api/privacy
// İletişim satırı PRIVACY_CONTACT ortam değişkeninden gelir; boşsa mağaza sayfasındaki geliştirici iletişimi gösterilir.

const UPDATED = '6 Aralık 2026 / December 6, 2026';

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
<p>Arkadaş özelliğini kullandığınızda sunucumuza şunlar gönderilir: cihaz veya kurulum kimliğinin tek yönlü özeti, arkadaş kodunuz, sistemin atadığı oyuncu etiketi, arkadaş ve engel listeleriniz, hediye kayıtlarınız ve yaparsanız oyuncu bildirimleri. Bu veriler yalnızca arkadaş ve hediye özelliğini çalıştırmak için kullanılır, satılmaz ve reklam için kullanılmaz. Gerçek adınızı, e-postanızı veya telefon numaranızı sormayız.</p>

<p>Konveyör arkadaş sıralamasını açtığınızda haftanın en iyi skorunuz arkadaş profilinizle eşleşir. Sıralamada yalnızca arkadaşlarınız sistemin verdiği etiketi ve skorunuzu görür. Oyun içindeki takma adınız ve şehir adınız paylaşılmaz. Oyuncu bildirimleri en fazla 30 gün saklanır ve hesap silindiğinde ilgili bildirimler kaldırılır.</p>

<h3>İlk oturum ölçümü</h3>
<p>İlk on dakikada ulaşılan dakika, öğretici adımı, ilk tezgâh ve ilk vardiya durumu, bu oturuma özel rastgele bir kodla oyun akışını ölçmek için gönderilebilir. Bu ölçüm takma adınızı, arkadaş kodunuzu, reklam kimliğinizi veya cihaz kimliğinizi içermez. Ölçüm özetleri son 14 günlük oturumları kapsar.</p>

<h3>Hata raporları</h3>
<p>Oyun açılışta çökerse, hatanın çözülmesi için cihaz modeli, işletim sistemi sürümü, bellek miktarı, uygulama sürümü ve son birkaç teknik günlük satırı sunucumuza gönderilir. Kişisel bilgi içermez.</p>

<h3>Reklamlar</h3>
<p>Oyun, isteğe bağlı ödüllü reklamlar için Google AdMob kullanır. Google, reklam kimliğinizi (iOS’ta IDFA, Android’de reklam kimliği), cihaz bilgilerini ve IP adresinizi reklam sunmak ve ölçmek için işleyebilir. iOS’ta reklam kimliğine erişmeden önce izninizi isteriz; reddedebilirsiniz ve oyun yine çalışır. Reklam gizliliği seçeneklerine Ayarlar → Gizlilik ve hesap bölümünden erişebilirsiniz. Ayrıntılar: <a href="https://policies.google.com/technologies/ads">Google reklam gizliliği</a>.</p>

<h3>Uygulama içi satın alımlar</h3>
<p>Satın alımlar Apple App Store veya Google Play üzerinden yapılır. Ödeme bilgilerinize erişmeyiz; yalnızca satın alımın doğrulandığı bilgisini alırız.</p>

<h3>Çocuklar</h3>
<p>Oyun 13 yaşından küçük çocuklara yönelik değildir ve bilerek onlardan kişisel veri toplamayız.</p>

<h3>Haklarınız ve silme</h3>
<p>Arkadaş hesabınızı ve bağlı sunucu verilerini Ayarlar → Gizlilik ve hesap bölümünden silebilirsiniz. Oyun yüklü değilse daha önce sakladığınız silme anahtarıyla <a href="https://control.builtwhys.space/repairtown/api/delete-account">hesap silme formunu</a> kullanabilirsiniz. Anahtarınızı kaybettiyseniz destek ile iletişime geçin. Oyun ilerlemesi ve satın alma hakları cihazda kalır.</p>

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
<p>If you use the friends feature, our server receives: a one-way hash of a device or installation identifier, your friend code, generated player label, friends and blocked players, gift records, and any player reports you submit. This data is used only to run the friends and gifts feature; it is not sold and not used for advertising. We never ask for your real name, email address or phone number.</p>

<p>When you open the Conveyor friend rankings, your best score for the week is linked to your friends profile. Only your friends can see your generated label and score in the rankings. Your in-game nickname and town name are kept on your device. Player reports are kept for up to 30 days and related reports are removed when an account is deleted.</p>

<h3>First-session measurement</h3>
<p>During the first ten minutes, we may receive the minute reached, tutorial step, first bench, and first shift status with a random code for that session. This measurement contains no nickname, friend code, advertising identifier, or device identifier. Rollup reports cover the latest 14 days of sessions.</p>

<h3>Crash reports</h3>
<p>If the game crashes at launch, we receive the device model, operating system version, memory size, app version and the last few technical log lines so the problem can be fixed. No personal information is included.</p>

<h3>Advertising</h3>
<p>The game uses Google AdMob for optional rewarded ads. Google may process your advertising ID (IDFA on iOS, advertising ID on Android), device information and IP address to deliver and measure ads. On iOS we ask for your permission before accessing the advertising ID; you may decline and the game still works. Ad privacy options are under Settings → Privacy and account. See <a href="https://policies.google.com/technologies/ads">Google advertising privacy</a> for details.</p>

<h3>In-app purchases</h3>
<p>Purchases are processed by the Apple App Store or Google Play. We do not receive your payment details, only confirmation that a purchase was completed.</p>

<h3>Children</h3>
<p>The game is not directed at children under 13 and we do not knowingly collect personal data from them.</p>

<h3>Your rights and deletion</h3>
<p>Delete your Friends account and its server data under Settings → Privacy and account. If the game is uninstalled, use your saved deletion key on the <a href="https://control.builtwhys.space/repairtown/api/delete-account">account deletion page</a>. Contact support if you lost your key. Local progress and purchase entitlements stay on the device.</p>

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

function deletionPage(status) {
  const messages = {
    complete: 'Hesabınız silindi. / Your account has been deleted.',
    invalid: 'Silme anahtarını girin ve onay kutusunu işaretleyin. / Enter your deletion key and confirm the request.',
    missing: 'Hesap bulunamadı veya zaten silindi. / Account not found or already deleted.',
    retry: 'Silme şu anda tamamlanamadı. Tekrar deneyin. / Deletion could not be completed. Try again.',
  };
  const result = status ? '<p role="status">' + messages[status] + '</p>' : '';
  const form = status === 'complete' ? '' : `
<form method="post">
  <label for="key">Silme anahtarı / Deletion key</label>
  <input id="key" name="deletionCode" type="password" required minlength="64" maxlength="64" pattern="[0-9a-fA-F]{64}" autocomplete="off" spellcheck="false">
  <label><input type="checkbox" name="confirm" value="yes" required> Kalıcı silmeyi onaylıyorum / I confirm permanent deletion</label>
  <button type="submit">Hesabı sil / Delete account</button>
</form>`;
  return `<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Repair Town Tycoon — Hesap silme / Account deletion</title>
<style>body{font:1rem/1.6 system-ui,sans-serif;max-width:44rem;margin:2rem auto;padding:0 1rem}label,button{display:block;margin:1rem 0}#key{width:100%;box-sizing:border-box;font:inherit}button{font:inherit;padding:.5rem 1rem}</style>
<main><h1>Repair Town Tycoon</h1><h2>Hesap silme / <span lang="en">Account deletion</span></h2>
<p>Oyunda Ayarlar → Gizlilik ve hesap → Silme anahtarını kopyala. Anahtarı sakladıysanız bu sayfayı oyun yüklü değilken de kullanabilirsiniz.</p>
<p>Arkadaş profiliniz, arkadaşlıklar, engel kayıtları, hediyeler, oyuncu bildirimleri ve sıralama kayıtlarınız sunucudan kaldırılır. Cihazdaki oyun ilerlemesi ve satın alma hakları korunur.</p>
<p lang="en">In the game, go to Settings → Privacy and account → Copy deletion key. If you saved your key, you can use this page without the game installed.</p>
<p lang="en">Your Friends profile, friendships, blocks, gifts, player reports and scores are removed from our server. Local progress and purchase entitlements are kept.</p>
${result}${form}
<p>Anahtarınıza erişemiyorsanız / <span lang="en">If you cannot access your key</span>: <a href="https://takosware.com/repairtown/support/">Takosware Support</a>.</p>
<p><a href="https://takosware.com/repairtown/privacy/">Gizlilik politikası / Privacy policy</a></p></main></html>`;
}

function communityPage() {
  return `<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Repair Town Tycoon — Topluluk kuralları / Community rules</title>
<style>body{font:1rem/1.6 system-ui,sans-serif;max-width:44rem;margin:2rem auto;padding:0 1rem}</style>
<main><h1>Repair Town Tycoon</h1><h2>Topluluk kuralları</h2>
<p>Başkalarını taciz etmek, tehdit etmek, dolandırmak veya istenmeyen etkileşimi sürdürmek yasaktır. Bir oyuncuyu Arkadaşlar ekranındaki seçenekler menüsünden engelleyebilir veya bildirebilirsiniz. Bildirimler incelenir ve ihlallerde arkadaş erişimi kısıtlanabilir.</p>
<section lang="en"><h2>Community rules</h2><p>Harassment, threats, scams, and repeated unwanted contact are prohibited. You can block or report another player from their options in Friends. Reports are reviewed, and access to Friends may be restricted for violations.</p></section>
<p><a href="https://takosware.com/repairtown/support/">Takosware Support</a> • <a href="https://takosware.com/repairtown/privacy/">Gizlilik / Privacy</a></p></main></html>`;
}

module.exports = { page, deletionPage, communityPage };
