# Repair Town Tycoon / Tamirci Mahallesi

## Güncel oynanabilir Android testi (0.10.5)

Android Studio SDK'sındaki ayrı Android 11 x86_64 AVD'de ARMv7 geliştirme APK'sı etkileşimli çalışıyor. Müşteriler geliyor, ustalar tamir ediyor, jeton kazanılıyor; ikinci istasyon, günlük hedefler, usta becerisi, altı bölümlü atölye yenilemesi ve Telefon Servisi dokunarak açıldı. Türkçe/İngilizce ve yerel kayıt emülatörde sınandı. Android sistem çubuğunun kapattığı alt menü ile yenileme düğmeleri düzeltildi. Test akışı ve sınırları [Android QA raporunda](docs/ANDROID-QA-REPORT.md), güncel görev durumu [STATUS.md](STATUS.md) içinde.

Gerçek emülatör görüntüleri: [başlangıç](docs/screenshots/android-home-0.10.5.png), [kayıtlı yenileme](docs/screenshots/android-renovation-0.10.5.png), [açılmış Telefon Servisi](docs/screenshots/android-phone-0.10.5.png). Yerel test APK'sı `Artifacts/Android/RepairTown-0.10.5-armv7-emulator-dev.apk`; fiziksel ARM64 cihaz için ayrı `Artifacts/Android/RepairTown-0.10.5-arm64-preview.apk` üretildi. APK'lar büyük ikili dosya oldukları için Git'e eklenmez. Fiziksel cihaz ve iOS/TestFlight testi, gerçek ödüllü reklam ve satın alma entegrasyonu sürmektedir; mağaza yayınına hazır değildir.

## 0.8.0 görsel revizyonu

Önden düz prototip kamera yerine çapraz/yukarıdan 3D kamera, açık kesit atölyeler, yükseltilmiş zemin, daha hacimli karakterler, tezgâh/ışık/dekor ayrıntıları ve yuvarlatılmış butonlar eklendi. Tablet için iki parmakla yakınlaştırma var. Bu **profesyonel model paketi değil**, kodla üretilmiş görsel iyileştirmedir; referans oyun düzeyine yaklaşmak için gereken özgün 3D varlık ve animasyon üretimi [görsel kalite hedefinde](docs/12-GORSEL-KALITE-HEDEFI.md) yazılıdır.

Güncel yerel görseller: `Artifacts/Screenshots/unity-offscreen.png` (başlangıç), `Artifacts/Screenshots/unity-endgame.png` (üç atölye). Güncel Android APK durumunu [STATUS.md](STATUS.md) üzerinden takip et; gerçek tablet performansı hâlâ ölçülmedi.

## 0.7.0 oyun ilerlemesi

Oyuncu ev aletleri tamirhanesiyle başlar; istasyon, hız ve bekleme alanını geliştirerek telefon servisini, sonra bilgisayar atölyesini açar. Üç istasyondan sonra tekrar satın alınabilen **Ustalık** seviyesi tamir başına geliri artırır. İlk yedi hedeften sonra giderek büyüyen sözleşmeler gelir; yeni bölümler henüz mevcut değildir ve arayüzde **“Bölüm 2 yakında”** görünür. Böylece mevcut mahallede oynanış sürer; şu an yeni bina/harita açılıyormuş gibi gösterilmez.

Gerçek Unity Windows render'ı: `Artifacts/Screenshots/unity-endgame.png`. Bu ekran Android tablet fotoğrafı değil; tabletin fiziksel dokunmatik testi kullanıcı tarafından yapılacak. ARM64 Android test APK'sının son durumu `STATUS.md` içinde.

Geçici çalışma adı: **Repair Town Tycoon / Tamirci Mahallesi**. Adın mağaza ve marka uygunluğu henüz araştırılmadı.

Amaç: Sports City Tycoon'da sevilen görünür tesis büyümesini, kendi görsel kimliği olan bir tamirci mahallesinde denemek. Oyuncu işletmeyi yönetir; müşteriler ve ustalar otomatik hareket eder.

**Durum:** Üç dükkânlı Unity prototipi, Windows geliştirme build'i ve 0.8.0 ARM64 Android test APK'sı hazır. Ayarlar, ses, iki saatle sınırlı çevrimdışı kazanç, tekrar eden ustalık ve sözleşmeler var. Android tablette dokunmatik test henüz yapılmadı; TestFlight build'i yok. Doğrulanmış ilerleme ve eksikler [STATUS.md](STATUS.md) dosyasında tutulur.

Kurulum beklerken açılabilen [tarayıcı önizlemesi](preview/index.html) eklendi. `preview/index.html` dosyasına çift tıklayarak müşteri gelişi, otomatik tamir, para, istasyon ve ikinci dükkân akışını deneyebilirsin. Bu HTML önizlemesi Android APK veya Unity oyun çıktısı değildir.

Önizleme için otomatik kontrol: `node tools/Test-Preview.cjs`. Chrome ile satın alma, dil değişimi, yerel kayıt ve otomatik tamir gelirini dener.

Unity projesini Hub'da `game/` klasöründen aç. Ana sahne `Assets/_Game/Scenes/WorkshopPrototype.unity`; Play ile dene. Windows build'i `Artifacts/Windows/RepairTown.exe`, son Android test APK'sı `Artifacts/Android/RepairTown-0.8.0-arm64-dev.apk` yolundadır. Unity görüntüleri `Artifacts/Screenshots/unity-offscreen.png`, `unity-endgame.png`, `unity-settings.png` ve `unity-safe-area.png` içindedir. Sonuncusu çentik için ayrılan alanı taklit eden Windows testidir, gerçek telefon testi değildir. Büyük yerel build dosyaları GitHub geçmişine eklenmez. APK ARM64 gerçek Android cihaz içindir; mevcut x86 emülatöre uygun değildir. iOS için [TestFlight hazırlık yolu](docs/11-TESTFLIGHT-HAZIRLIK.md) ayrı tutulur.

## Nereden başlayacağım?

1. Kullanıcı: [00 — Giriş ve kurulum hazırlığı](docs/00-KULLANICI-HAZIRLIGI.md).
2. Kullanıcı: Hazırlık bitince [06 — Sol'a verilecek görev](docs/06-SOL-BASLANGIC-GOREVI.md) içindeki metni yeni çalışma oturumuna yapıştır.
3. Sol: Önce [AGENTS.md](AGENTS.md), sonra [STATUS.md](STATUS.md), sonra [04 — Sıralı görevler](docs/04-GOREVLER.md). Gereken diğer belgeyi ilgili görevde oku.
4. Genel yol: [01 — Ana plan](docs/01-ANA-PLAN.md).
5. Ürün ve görünüm: [02 — Oyun tasarımı](docs/02-OYUN-TASARIMI.md).
6. Uygulama: [03 — Teknik kararlar](docs/03-TEKNIK-KARARLAR.md).
7. Test ve teslim: [05 — Test rehberi](docs/05-TEST-VE-TESLIM.md).
8. Araştırma: [07 — Kaynaklar](docs/07-KAYNAKLAR.md).
9. Oynanış akışı ve sonraki üretim sırası: [08 — Oynanış algoritması](docs/08-OYNANIS-ALGORITMASI.md).
10. Gece onay pencerelerinin açıklaması: [09 — Onay pencereleri](docs/09-ONAY-PENCERELERI.md).
11. İkinci aşama ve gerçek yayın kriterleri: [10 — İkinci aşama](docs/10-IKINCI-ASAMA-VE-YAYIN-YOLU.md).

## Dosyaların konumu

- Asıl Git deposu: `C:\EvArkadasimProje\GitHubRepos\RepairTownTycoon`
- Oluşturulacak Unity projesi: `C:\EvArkadasimProje\GitHubRepos\RepairTownTycoon\game`
- Masaüstü rehber kopyaları: `C:\Users\tarik\OneDrive\Desktop\mobil uygulama`
- Editor için önerilen kurulum: `D:\Unity\Editors`
- GitHub: https://github.com/taopato/repair-town-tycoon — oluşturma/erişim sonucu STATUS içinde doğrulanır.

Masaüstü OneDrive tarafından yönetiliyor. Unity'nin büyük Library/Temp dosyaları burada üretilmeyecek. Masaüstü kopyaları okuma kolaylığı içindir; düzenlemelerin asıl kaynağı bu depodur.

## Hazırlık araçları

PowerShell'de depo kökünden:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\Check-Environment.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\Sync-DesktopGuides.ps1
```

İlk araç kurulumları raporlar; kurulum yapmaz veya lisansı etkinleştirmez. İkinci araç yalnızca bu paketin rehberlerini masaüstüne kopyalar. `ExecutionPolicy Bypass` yalnızca bu PowerShell sürecine aittir; sistem ayarı değiştirilmez.

## İlk teslim hedefi

Küçük 3D dükkân, hareketli müşteri/usta, kuyruk, otomatik tamir, ödeme, istasyon yükseltmesi, TR/EN ve kayıt. Sonrasında ikinci dükkân ve ARM64 Android test APK'sı. Önce çalışan ana döngü korunur; bütün özelliklerin bir gecede tamamlanacağı garanti edilmez.

Kodun ve yeni modellerin bu proje için üretilmesi tercih edilir. Başka oyunun kodu, görseli veya arayüzü kopyalanmaz. Depo başlangıçta özeldir; açık kaynak lisansı kararı henüz verilmedi.
