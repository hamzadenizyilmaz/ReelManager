# Changelog

All notable changes to **ReelManager** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [4.5.0] - 2026-12-04

Official stable release of **ReelManager v4.5.0 — Electronics Component Inventory, Physical Reel Traceability, BOM & Production Platform**.

### Highlights

- **Single-Project Modular Monolith (.NET 10):** Unified ASP.NET Core Web, direct `/api/*` REST API, SignalR real-time hub, Web Setup Wizard, and CLI in a single `ReelManager.sln` / `ReelManager.csproj`.
- **Microsoft SQL Server Exclusive Architecture:** Pure `Microsoft.Data.SqlClient 8.0.0` + `Dapper 2.1.66` + `ADO.NET`, versioned T-SQL schema (`001`–`007`), `sp_getapplock`-guarded schema migrations, trigger-safe same-batch `SCOPE_IDENTITY()`, `SqlBulkCopy`, and native `BACKUP DATABASE` / `RESTORE VERIFYONLY` / `RESTORE DATABASE` / `DBCC CHECKDB`.
- **Single `appsettings.json` Configuration:** Consolidated `ConnectionStrings.ReelManager` configuration with atomic file updates, validation, secret masking, and strict HTTP path protection.
- **Full Engineering & Warehouse Suite:** Parametric component catalog, physical SMD reels and split traceability, multi-warehouse stock operations with `RowVersion` concurrency and immutable `StockMovements`, Projects, BOM revisions, atomic Production Orders, Procurement (Suppliers, POs, Goods Receipts), ZPL thermal labels, CSV/XLSX import and export, and neutral JSON data migration.
- **Security:** `HttpOnly` SameSite cookie sessions, rotating refresh tokens with reuse detection, TOTP MFA with recovery codes, scoped `X-Api-Key` tokens, RBAC, SSRF-protected webhooks, rate limiting, and audit trails.
- **Web & Desktop Clients:** React 19 + TypeScript + Tailwind CSS 4 web application (EN/TR, Light/Dark/System) and Electron 45.6.1 desktop application bundling the self-contained `.NET 10` backend (Windows NSIS, MSI, and Portable installers).
