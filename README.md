# Repair Town: Tamirci Tycoon

Küçük bir ev aletleri atölyesinden başlayıp şehre yayılan bir tamir zinciri kurduğunuz mobil işletme oyunu. Unity ile geliştirdim. Müşteriler bozuk eşyalarını getirir, ustalar tamir eder, siz de tezgâhları, bekleme alanını ve ekibi büyütürsünüz.

[Tanıtım sayfası](https://takosware.com/repairtown/)

| Atölye | Mahalle | Temalar | Usta Çarkı |
| --- | --- | --- | --- |
| ![Atölye](docs/store/release-screens/play-tr/01-workshop.jpg) | ![Mahalle](docs/store/release-screens/play-tr/02-town.jpg) | ![Dükkân temaları](docs/store/release-screens/play-tr/03-themes.jpg) | ![Usta Çarkı](docs/store/release-screens/play-tr/05-master-wheel.jpg) |

- Dört dükkân: ev aletleri, telefon, bilgisayar ve bisiklet
- Vardiyalar, günlük hedefler, iki yan oyun ve şehirden şehre taşınma
- Oyuncunun kendi düzenlediği çarşı alanı
- Çevrimdışı kazanç, Türkçe ve İngilizce, arkadaşlara hediye gönderme

## Mimari

```mermaid
flowchart LR
    Giris["Dokunma · CameraController · UIManager"] --> Oyun["RepairTownGame · sahne ve oyun akışı"]
    Oyun --> Kurallar["Kural sınıfları · ekonomi, çarşı, görev, vardiya"]
    Testler["EditMode testleri"] --> Kurallar
    Simulator["SessionSimulator · ilk oturum denemesi"] --> Kurallar
    Tanim["ShopDefinitions · ScriptableObject"] --> Oyun
    Oyun --> Kayit["SaveSystem · sürümlü JSON"]
    Oyun --> Servis["AdService · PurchaseService · FriendService"]
    Servis --> Magaza["AdMob · Unity IAP"]
    Servis --> Sunucu["Arkadaş sunucusu · Node.js"]
```

**Kurallar sahneden ayrı.** Fiyat, kuyruk, vardiya ve çarşı hesapları `EconomyRules`, `BazaarRules`, `NextStepRules` gibi düz C# sınıflarında. Böylece oyunu açmadan test edilebiliyorlar. `RepairTownGame` ise bölümlere ayrılmış tek bir ana sınıf: müşteri hareketi, trafik, gece, çarşı ve menüler kendi dosyasında duruyor.

**Kayıt sürümlü.** Kayıt dosyası şu an 15. sürümde. Oyuna yeni bir sistem eklendiğinde eski kayıtlar açılışta yeni biçime taşınıyor.

**Ekonomi simülasyonla ayarlandı.** `SessionSimulator`, parasını en hızlı geri dönen yükseltmeye harcayan bir oyuncunun ilk oturumunu hesaplıyor. Hangi dükkânın kaçıncı dakikada açılacağı buradan görülüyor.

**Çarşıda yol bulma.** Ziyaretçiler 48 × 13 karelik ızgarada A* ile yürüyor. Bir yapı yanlış yere konacaksa yerleştirme ekranı kırmızıya dönüyor ve nedenini yazıyor.

## Kullanılanlar

| Alan | Teknoloji |
| --- | --- |
| Oyun | Unity 6000.6.5f1, C#, URP, uGUI, Input System |
| Gelir | Google Mobile Ads (yalnız ödüllü reklam), Unity IAP |
| Sunucu | Node.js, Docker, Caddy |
| Yayın | GitHub Actions ile iOS imzalama ve TestFlight, Android App Bundle |
| Araçlar | PowerShell ve Python betikleri |

## Nasıl gelişti?

1. **İlk prototip (Ekim 2026):** Üç dükkân, kuyruk, otomatik tamir ve ödeme. Amaç ana döngünün eğlenceli olup olmadığını görmekti.
2. **Görsel yenileme (Kasım):** Düz kameradan çapraz kameraya, Built-in'den URP'ye geçiş. Basit kutuların yerini gerçek modeller aldı.
3. **Şehir (Kasım):** Yeni dükkânlar, trafik, reklam panoları ve başka şehre taşınma. İlk TestFlight sürümü de bu dönemde çıktı.
4. **Oyuncuyu tutan kısım (Aralık):** Öğretici, vardiyalar, yan oyunlar. Denediğim parça toplama sistemi oyunu karıştırdığı için çıktı.
5. **Açık çarşı ve sadeleşme (Aralık):** Menüler azaldı, ilk açılış süreleri kısaldı, oyuncunun kurduğu çarşı eklendi.
6. **Kapalı test (Aralık):** Test kullanıcılarının geri bildirimiyle Android geri tuşu, çıkış onayı ve paylaşma eklendi.

## Çalıştırma

`game/` klasörünü Unity 6000.6.5f1 ile açın, `Assets/_Game/Scenes/WorkshopPrototype.unity` sahnesinde Play'e basın.

Testler Unity Test Runner'da EditMode sekmesinde. Arkadaş sunucusu için:

```bash
cd server/friends
node selftest.js
```

## Klasörler

| Klasör | İçerik |
| --- | --- |
| `game/Assets/_Game/Scripts` | Oyun kodu |
| `game/Assets/_Game/Editor` | Sahne ve prefab üreten editör araçları, derleme adımları |
| `game/Assets/_Game/Tests` | EditMode testleri |
| `server/friends` | Arkadaş ve hediye sunucusu |
| `tools` | Varlık indirme, görsel üretme ve iOS yayın betikleri |
| `docs/store` | Mağaza metinleri ve görselleri |

## Varlıklar

3D modellerin bir bölümü [Kenney](https://kenney.nl) paketlerinden (CC0). Her varlık klasöründeki `SOURCE-LICENSE.md` dosyası kaynağını ve lisansını gösterir.
