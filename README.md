# ServerDeck

**Single-binary self-hosted server monitoring panel (.NET 10 Minimal API + RackPulse Web UI).**

> [Türkçe Dokümantasyon (README.tr.md)](README.tr.md)

## Security & Features
- **Secure by Default**: Listens strictly on `127.0.0.1:8080` (use a TLS reverse proxy for remote access) with mandatory **PBKDF2-HMAC-SHA256** (100,000 iterations) local authentication.
- **Cross-Platform Metrics**: Reads Linux `/proc/stat` & `/proc/meminfo` on Linux servers and native .NET/OS metrics on Windows.
- **Bounded Ring-Buffer History & Threshold Alerts**: O(1) memory footprint with configurable CPU/RAM/Disk warnings.
- **Deployment Ready**: Includes `deploy/Dockerfile` and `deploy/server-deck.service` (systemd).

## Screenshots
![ServerDeck Dark EN](docs/screenshots/app-dark-en.png)
![ServerDeck Light TR](docs/screenshots/app-light-tr.png)

## License
MIT License — see [LICENSE](LICENSE).
