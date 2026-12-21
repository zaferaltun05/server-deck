# ServerDeck (`v1.2.0`)

**Single-binary self-hosted server monitoring panel (.NET 10 ASP.NET Core Minimal API + RackPulse Web UI).**

> [Türkçe Dokümantasyon (README.tr.md)](README.tr.md)

## Screenshots
![ServerDeck RackPulse Dark EN](docs/screenshots/app-dark-en.png)
![ServerDeck RackPulse Light TR](docs/screenshots/app-light-tr.png)

## Features
- **Secure First-Time Setup (No Default Password):** On first launch, `AuthStore` requires creating a ≥10-character admin password stored as PBKDF2-HMAC-SHA256 (100,000 iterations) in `data/auth.json`.
- **Session Expiry & Pruning:** `SessionManager` enforces 4-hour TTL, explicit logout (`/api/auth/logout`), and automatic background pruning.
- **Cross-Platform Live Metrics:** Reads Win32 `GetSystemTimes` & `GlobalMemoryStatusEx` on Windows, and `/proc/stat` & `/proc/meminfo` on Linux.
- **Real-Time SVG History & Threshold Alerts:** Live CPU% & RAM% history curves + bounded O(1) ring buffer + CPU/RAM/Disk alerts.
- **Deployment Ready:** Includes non-root `deploy/Dockerfile` and `deploy/server-deck.service` (systemd).

## System Requirements
- Linux (x64/arm64) or Windows 10/11 with **.NET 10 ASP.NET Core Runtime**, or Docker.

## Installation & Usage
```bash
# Bare-metal (binds strictly to 127.0.0.1:8080 by default):
dotnet run --project src/ServerDeck.Server/ServerDeck.Server.csproj -c Release

# Docker (non-root container; publish strictly to host loopback):
docker build -f deploy/Dockerfile -t server-deck .
docker run -p 127.0.0.1:8080:8080 -v serverdeck-data:/app/data server-deck
```

## Building from Source & Running Tests
```powershell
dotnet build src/ServerDeck.Server/ServerDeck.Server.csproj -c Release
dotnet test tests/ServerDeck.Core.Tests/ServerDeck.Core.Tests.csproj -c Release
```

## Known Limitations
- Use a TLS reverse proxy (Caddy/Nginx) if exposing beyond localhost.
- Docker container inspection and multi-node pairing are planned for a future version.

## Privacy & Security
- Localhost-only by default, zero hardcoded credentials, zero telemetry.

## License
MIT License — see [LICENSE](LICENSE).
