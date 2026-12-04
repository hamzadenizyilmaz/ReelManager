# Contributing to ReelManager

1. Fork https://github.com/hamzadenizyilmaz/ReelManager and create a feature branch.
2. Follow the Single-Project .NET 10 Modular Monolith architecture (no EF Core, no API versioning, no `.env` files).
3. Ensure `dotnet build -c Release`, `ClientApp` `npm run build`, `ReelManagerDeskop` `npm run build`, and `Scripts/run-qa-suite.ps1` pass cleanly.
4. Submit a Pull Request under the GNU AGPL-3.0 license.
