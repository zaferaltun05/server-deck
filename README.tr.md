# ServerDeck

**Tek dosyalık, kendi kendine barındırılan sunucu izleme paneli (.NET 10 Minimal API + RackPulse Web Arayüzü).**

> [English Documentation (README.md)](README.md)

## Güvenlik ve Özellikler
- **Varsayılan Güvenli**: Yalnızca `127.0.0.1:8080` üzerinde dinler ve zorunlu **PBKDF2-HMAC-SHA256** (100.000 yineleme) yerel kimlik doğrulama kullanır.
- **Platformlar Arası Metrikler**: Linux'ta `/proc/stat` ve `/proc/meminfo`, Windows'ta yerleşik sistem metriklerini okur.
- **Sınırlı Halka Tampon ve Eşik Uyarıları**: CPU/RAM/Disk eşik uyarıları ve sabit bellek kullanımı.
- **Dağıtım Hazır**: `deploy/Dockerfile` ve `deploy/server-deck.service` (systemd) dosyaları dahildir.

## Ekran Görüntüleri
![ServerDeck Dark EN](docs/screenshots/app-dark-en.png)
![ServerDeck Light TR](docs/screenshots/app-light-tr.png)

## Lisans
MIT Lisansı — [LICENSE](LICENSE).
