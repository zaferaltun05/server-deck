# Changelog

## [1.2.1] - 2026-12-21
- Fixed the release download: v1.2.0 shipped only the launcher `server-deck.exe` without its libraries, so it could not start.
- Releases are now a self-contained zip (`ServerDeck-1.2.1-win-x64.zip`) that needs no .NET installation.
- Added `scripts/package.ps1` to build the release package.

## [1.0.0] - 2026-12-21
- Initial release of ServerDeck self-hosted monitoring server (.NET 10 ASP.NET Core Minimal API).
- Localhost-only default binding, PBKDF2-HMAC-SHA256 authentication, Linux `/proc` + Windows live metrics, bounded ring buffer, threshold alerts, Dockerfile + systemd service, EN/TR RackPulse UI, xUnit tests, and Ubuntu/Windows CI.
