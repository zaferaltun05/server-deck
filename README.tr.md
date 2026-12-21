# ServerDeck (`v1.2.1`)

**Tek dosyalık, kendi kendine barındırılan sunucu izleme paneli (.NET 10 Minimal API + RackPulse Web Arayüzü).**

> [English Documentation (README.md)](README.md)

## İndir
**[ServerDeck-1.2.1-win-x64.zip dosyasını indir](https://github.com/zaferaltun05/server-deck/releases/download/v1.2.1/ServerDeck-1.2.1-win-x64.zip)** ([tüm sürümler](https://github.com/zaferaltun05/server-deck/releases))

Zip'i açın ve `server-deck.exe` dosyasını çalıştırıp `http://127.0.0.1:8080` adresini açın. Dosya kod imzalı değildir; Windows SmartScreen ilk açılışta onay isteyebilir. Zip'i `SHA256SUMS.txt` ile doğrulayın: `Get-FileHash .\ServerDeck-1.2.1-win-x64.zip -Algorithm SHA256`.

## Ekran Görüntüleri
![ServerDeck Karanlık EN](docs/screenshots/app-dark-en.png)
![ServerDeck Aydınlık TR](docs/screenshots/app-light-tr.png)

## Özellikler
- **Güvenli İlk Kurulum (Sabit Parola Yok):** İlk açılışta en az 10 karakterli yönetici parolası PBKDF2-HMAC-SHA256 (100.000 yineleme) ile `data/auth.json` dosyasına kaydedilir.
- **Oturum Süresi ve Temizleme:** 4 saatlik oturum ömrü, çıkış (`/api/auth/logout`) ve arka planda otomatik temizlik.
- **Gerçek Windows ve Linux Metrikleri:** Windows'ta `GetSystemTimes` + `GlobalMemoryStatusEx`, Linux'ta `/proc/stat` + `/proc/meminfo`.
- **Canlı SVG Geçmiş Grafiği, Eşik Uyarıları, non-root Dockerfile ve systemd servisi.**

## Sistem Gereksinimleri
- Sürüm zip'i: Windows 10/11 (x64), .NET kurulumu gerekmez.
- Linux (x64/arm64): Docker veya kaynak koddan **.NET 10 SDK** ile.

## Derleme ve Test
```powershell
dotnet build src/ServerDeck.Server/ServerDeck.Server.csproj -c Release
dotnet test tests/ServerDeck.Core.Tests/ServerDeck.Core.Tests.csproj -c Release
```

## Bilinen Sınırlamalar
- Uzak erişim için önünde TLS ters vekil (Caddy/Nginx) kullanılması önerilir.

## Gizlilik ve Güvenlik
- Varsayılan olarak yalnızca `127.0.0.1:8080` üzerinde dinler; sabit parola ve telemetri yoktur.

## Lisans
MIT Lisansı — [LICENSE](LICENSE).
