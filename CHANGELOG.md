# Changelog

All notable changes to **ReelManager** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [4.5.0] - 2026-12-27

Replaces the build of 2026-12-04. The version number stays the same, so existing installations do not announce it as an update. After replacing the files, press **Update database** under System health.

### Added
- Administration in one place: users, roles, sessions, API keys, webhooks, audit log, backup and restore, settings, system health, error codes. Every page is available in English and Turkish.
- One error catalog with stable numbers (`RM-STOCK-0001`) for server, web, desktop and command line. [Erorr_Code.md](Erorr_Code.md) is generated from it.
- Webhook delivery with a transactional queue, signature and four retries. Scheduled backups with retention. Expiry of reservations. Alerts for low stock, expiry and floor life.
- BOM revisions with comparison and CSV, production start with reservation and pick list, purchase order cancellation, reel genealogy, bag open, seal and bake.
- Search by value (`100 nF` finds `0.1 uF`) that also ignores the difference between dotted and dotless I.
- Stock, reel, ledger, production and order pages refresh when another user changes stock.
- Until the scripts of a new version are applied, the application names the remedy (`RM-MIG-0005`) and offers the update under System health.

### Changed
- Expired material and material over its floor life no longer count as available and are never picked.
- The reported version comes from the program file, not from `appsettings.json`.
- Web sessions end after 480 minutes without use. The local reverse proxy is trusted by default.
- Lists and searches on 100,000 parts are about ten times faster.
- Interface with IBM Plex and Font Awesome from npm packages, a denser dashboard and plainer tables.
- The setup token is created when the server starts and is valid for 24 hours.

### Fixed
- Repeated or parallel stock operations, receipts and completions are applied once. Splits and transfers appear in the ledger.
- A restored backup of an older version is updated to the current database scripts.
- The local server no longer survives a crash of the desktop application.
- An application installed with the MSI could not finish the first setup, because its settings file stayed read-only.
- Failed sign-in, second-factor guesses and refused operations are counted and recorded.

### Removed
- `POST /api/installer/configure`, a duplicate of the connection test that saved nothing.
- 37 settings that had no effect. FluentValidation, the AWS SDK, TanStack Query, and unused desktop packages.

## [4.5.0] - 2026-12-04

First build of **ReelManager v4.5.0 — Electronics Component Inventory, Physical Reel Traceability, BOM & Production Platform**.

### Highlights

- **Single-Project Modular Monolith (.NET 10):** Unified ASP.NET Core Web, direct `/api/*` REST API, SignalR real-time hub, Web Setup Wizard, and CLI in a single `ReelManager.sln` / `ReelManager.csproj`.
- **Microsoft SQL Server Exclusive Architecture:** Pure `Microsoft.Data.SqlClient 8.0.0` + `Dapper 2.1.66` + `ADO.NET`, versioned T-SQL schema (`001`–`007`), `sp_getapplock`-guarded schema migrations, trigger-safe same-batch `SCOPE_IDENTITY()`, `SqlBulkCopy`, and native `BACKUP DATABASE` / `RESTORE VERIFYONLY` / `RESTORE DATABASE` / `DBCC CHECKDB`.
- **Single `appsettings.json` Configuration:** Consolidated `ConnectionStrings.ReelManager` configuration with atomic file updates, validation, secret masking, and strict HTTP path protection.
- **Full Engineering & Warehouse Suite:** Parametric component catalog, physical SMD reels and split traceability, multi-warehouse stock operations with `RowVersion` concurrency and immutable `StockMovements`, Projects, BOM revisions, atomic Production Orders, Procurement (Suppliers, POs, Goods Receipts), ZPL thermal labels, CSV/XLSX import and export, and neutral JSON data migration.
- **Security:** `HttpOnly` SameSite cookie sessions, rotating refresh tokens with reuse detection, TOTP MFA with recovery codes, scoped `X-Api-Key` tokens, RBAC, SSRF-protected webhooks, rate limiting, and audit trails.
- **Web & Desktop Clients:** React 19 + TypeScript + Tailwind CSS 4 web application (EN/TR, Light/Dark/System) and Electron 45.6.1 desktop application bundling the self-contained `.NET 10` backend (Windows NSIS, MSI, and Portable installers).
