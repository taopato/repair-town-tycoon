# Arkadaş + hediye sunucusu

Bağımlılıksız Node.js (v18+) sunucusu. Oyuncular 6 haneli kodla birbirini ekler, her arkadaşa günde bir hediye gönderir.
Alıcı hediyeyi alınca oyunda altın kazanır; gönderen o UTC gününde 3 arkadaşa hediye gönderdiğinde bir kez `bonusEarned: true` alır (oyun +2 elmas verir).

## Ortam değişkenleri

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `PORT` | `8787` | Dinlenen port (yalnız 127.0.0.1) |
| `BASE_PATH` | `/repairtown/api` | Ters vekil yol öneki; önek olmadan gelen istekler de kabul edilir |
| `DATA_FILE` | `./data/friends.json` | JSON veri dosyası |
| `MODERATION_ADMIN_TOKEN` | kapalı | En az 32 karakterlik ayrı sunucu sırrı. Oyuna ve depoya eklenmez. |
| `RATE_LIMIT` | `60` | IP başına dakikalık istek sınırı |
| `TRUST_PROXY` | `1` | `X-Real-IP` / `X-Forwarded-For` başlığından IP okunur; vekil yoksa `0` yap |

Deneme: `node selftest.js` (geçici dosya ve rastgele port kullanır, başarısızsa çıkış kodu 1).

## Mevcut VPS dağıtımı (6 Aralık 2026)

Sunucuda Caddy ve Docker çalışıyor. `Dockerfile` ile oluşturulan `repairtown-friends:20261206-store-safety` imajı
`builtwhys_default` ağına bağlı, yalnız Docker ağı içinde 8787 portunu dinliyor. Verisi
`/var/lib/repairtown-friends` dizinine bağlı; konteyner `node` kullanıcısıyla ve salt okunur kök dosya sistemiyle
çalışıyor. Caddy'nin `control.builtwhys.space` bloğu `/repairtown/api/*` yolunu bu konteynere iletiyor.
Sağlık adresi: `https://control.builtwhys.space/repairtown/api/v1/health`. Yeni gizlilik adresi `https://control.takosware.com/repairtown/api/privacy`. Moderasyon sırrı ve destek adresi VPS'te yalnızca root tarafından okunabilen `/etc/repairtown-friends/live.env` dosyasından verilir.
Yeniden dağıtırken önce `node selftest.js` çalıştır; imajı yeniden kurup konteyneri güncellemeden önce veri
dizininin yedeğini al ve Caddy yapılandırmasını doğrula. Veri dizinini silme.

## systemd

`/etc/systemd/system/repairtown-friends.service`:

```ini
[Unit]
Description=Repair Town arkadas sunucusu
After=network.target

[Service]
Type=simple
User=repairtown
WorkingDirectory=/opt/repairtown/server/friends
ExecStart=/usr/bin/node /opt/repairtown/server/friends/server.js
Environment=PORT=8787
Environment=BASE_PATH=/repairtown/api
Environment=DATA_FILE=/var/lib/repairtown-friends/friends.json
StateDirectory=repairtown-friends
Restart=on-failure
RestartSec=3
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
```

```bash
sudo useradd --system --no-create-home repairtown
sudo systemctl daemon-reload
sudo systemctl enable --now repairtown-friends
curl -s http://127.0.0.1:8787/repairtown/api/v1/health   # {"ok":true}
journalctl -u repairtown-friends -f
```

## nginx

Mevcut HTTPS `server { ... }` bloğunun içine:

```nginx
location /repairtown/api/ {
    proxy_pass http://127.0.0.1:8787;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    client_max_body_size 8k;
    proxy_read_timeout 15s;
}
```

`proxy_pass` sonunda `/` olmadığı için yol önekiyle iletilir; sunucu öneki kendisi atar. Oyun GET isteklerinde jetonu
`Authorization` başlığında gönderir, böylece nginx erişim günlüğüne düşmez (`?token=` de desteklenir ama önerilmez).

Sonra oyundaki `game/Assets/_Game/Resources/FriendServer.txt` dosyasına tek satır olarak tam adresi yaz:
`https://alan-adiniz/repairtown/api` (sonda `/` olmadan). Dosya boşsa oyun "yakında" ekranı gösterir.

## Veri ve yedek

- Veri tek dosyada: `DATA_FILE` (örnekte `/var/lib/repairtown-friends/friends.json`). Önce `.tmp` yazılır, sonra
  yeniden adlandırılır; yarım dosya oluşmaz.
- Dosyada sistem etiketi için oyuncu kimliği, arkadaş ve engel listeleri, bekleyen hediyeler, skorlar, bildirimler ve oturum jetonları vardır. Eski kullanıcı adları ve şehir adları sunucu yüklenirken temizlenir. Ham cihaz kimliği
  saklanmaz (yalnız SHA-256 özeti). Dosyayı yalnız servis kullanıcısı okuyabilmeli.
- Yedek (günlük cron örneği):
  `0 4 * * * cp /var/lib/repairtown-friends/friends.json /var/backups/repairtown-friends-$(date +\%F).json`
- Geri yükleme: servisi durdur, dosyayı yerine kopyala, servisi başlat.
- Oyuncu silme işlemi oyun içinde HTTPS Bearer ile `POST /v1/account/delete` veya tarayıcıda `/repairtown/api/delete-account` formundan yapılır. Tarayıcı silme anahtarı arkadaş kodundan ayrıdır ve hesap yönetimi yetkisi vermez. İki yol da profil, ilişkiler, bekleyen hediye, sıralama ve indeksleri aynı işlemde temizler. Disk yazılamazsa silme başarısız döner.
- Bu silme aktif veritabanını kapsar. Üretim yedekleri için saklama/sona erme politikasını doğrula ve eski yedekten geri yükleme yapılırsa silinmiş profillerin geri gelmesini önleyen işletim adımını uygula. Üretimde bunu doğrulamadan tam silme beyanı verme.


## Oyuncu bildirimleri

Uygulamadaki **Arkadaşlar → Diğer → Oyuncuyu bildir** önceden tanımlı bir neden iletir. Başarılı bildirim inceleme kuyruğuna eklenir. Aynı gönderen ve hedef arasındaki tekrarlar tek kayıt olur. Otomatik engelleme veya ceza uygulanmaz. Oyuncu isterse ayrıca **Oyuncuyu engelle** seçeneğini kullanabilir.

- Yayın ortamında moderasyon sırrını servis yapılandırmasında sağla. Yalnız yetkili operatör kullanır. Sır yoksa moderasyon API’si kapalıdır.
- Bekleyen kayıtlar `GET /v1/moderation/reports` üzerinden okunur. Yetki HTTPS `Authorization: Bearer …` başlığındadır. Sonuçtaki `id`, `POST /v1/moderation/resolve` JSON gövdesinde `action: "dismiss"` veya doğrulanmış bir ihlal için `action: "restrict"` ile kullanılır.
- Kısıtlama arkadaş ilişkilerini ve bekleyen hediyeleri kaldırır, yeni arkadaş eklenmesini önler. Kullanıcı tek oyunculu oyuna ve hesap silmeye erişmeye devam eder.
- Yayından önce ayrı iki test hesabıyla bildirim inceleme ve kapatma provasını yap. Eski yedekten geri yükleme ve veri saklama kontrolü hesap silme kabulünün parçasıdır.
