<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg">
    <img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" width="38%" align="middle">
  </picture>
  &nbsp;&nbsp;&nbsp;&nbsp;
  <a href="https://www.bilhost.com/panel/aff.php?aff=37">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="assets/branding/bilhost-logo-dark.svg">
      <img src="assets/branding/bilhost-logo.svg" alt="Bilhost" width="35%" align="middle">
    </picture>
  </a>
</p>

<h2 align="center">Supported by <a href="https://www.bilhost.com/panel/aff.php?aff=37">Bilhost</a></h2>

<p align="center"><a href="https://www.bilhost.com/panel/aff.php?aff=37"><b>www.bilhost.com</b></a></p>

<div align="center">

# ReelManager

Electronics component inventory, physical reel traceability, BOM, and production management platform.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19-149ECA?logo=react&logoColor=white)
![Electron](https://img.shields.io/badge/Electron-45-47848F?logo=electron&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022%2B-CC2927?logo=microsoftsqlserver&logoColor=white)
![Version](https://img.shields.io/badge/version-4.5.0-0778E6)
[![License: AGPL-3.0](https://img.shields.io/badge/License-AGPL%203.0-1C3934)](LICENSE)

**English** &nbsp;|&nbsp;
[Türkçe](README.tr.md) &nbsp;|&nbsp;
[Official Website](https://reelmanager.com.tr) &nbsp;|&nbsp;
[Changelog](CHANGELOG.md) &nbsp;|&nbsp;
[Security](SECURITY.md) &nbsp;|&nbsp;
[Contributing](CONTRIBUTING.md)

</div>

---

## Table of Contents

1. [Overview](#overview)
2. [Core Capabilities](#core-capabilities)
3. [System Architecture](#system-architecture)
4. [Technology Stack](#technology-stack)
5. [Microsoft SQL Server & Database Scripts](#microsoft-sql-server--database-scripts)
6. [Installation & Deployment](#installation--deployment)
7. [Desktop Application](#desktop-application)
8. [Command-Line Interface (CLI)](#command-line-interface-cli)
9. [REST API](#rest-api)
10. [Security](#security)
11. [License](#license)

---

## Overview

**ReelManager v4.5.0** is an open-source, self-hosted engineering and warehouse management platform built for electronics laboratories, hardware teams, EMS production lines, and PCB assembly facilities.

Instead of tracking SMD reels, cut tapes, trays, tubes, and BOM shortages across disconnected spreadsheets, ReelManager unifies physical reel traceability, multi-warehouse stock operations, versioned BOM planning, atomic production consumption, procurement, thermal label printing, and native Microsoft SQL Server management in a single **.NET 10 Modular Monolith**.

---

## Core Capabilities

| Domain | Scope |
| :--- | :--- |
| **Component Catalog** | Manufacturer Part Number (MPN), internal SKU, manufacturer, package/footprint, mounting type (SMD/THT), dynamic parametric EAV attributes, datasheet attachments, alternate parts, and English/Turkish localization. |
| **Physical Reel Traceability** | SMD reels, cut tape, tubes, trays, bulk bags, and loose stock with unique barcodes/QR codes, reel splitting with parent-child lineage, lot/batch numbers, date codes, MSL floor-life tracking, and expiration monitoring. |
| **Warehouse & Inventory** | Hierarchical storage structure (`Warehouse`, `Zone`, `Rack`, `Shelf`, `Bin`), atomic stock-in, stock-out, transfer, reservation/release, adjustment, physical cycle counts, negative-stock prevention (`409 Conflict`), optimistic concurrency (`RowVersion`), and immutable `StockMovements` enforced by T-SQL triggers. |
| **Engineering & BOM** | Multi-project management, versioned BOM revisions, DNP flags, CSV/Excel import, real-time stock availability and shortage calculation, and production pick lists. |
| **Production Orders** | BOM revision snapshots, material reservation, atomic component consumption on order completion, scrap tracking, and cost calculation. |
| **Procurement** | Supplier directory, supplier part mapping, purchase orders, partial and full goods receipts (automatically generating tracked reels), and low-stock reorder alerts. |
| **Barcodes, Labels & Data** | Code 128 and QR generation, thermal printer **ZPL** label output, instant barcode lookup, CSV/XLSX import and export, and neutral JSON data migration into SQL Server. |
| **Administration & Operations** | Guided Web Setup Wizard, `sp_getapplock`-guarded T-SQL migrations, native SQL Server `BACKUP DATABASE` / `RESTORE VERIFYONLY` / `RESTORE DATABASE` / `DBCC CHECKDB`, RBAC, TOTP MFA, scoped API keys, SSRF-protected webhooks, and structured audit logs. |

### Physical Reel Lifecycle

<p align="center">
  <img src="assets/reel-lifecycle.svg" alt="Physical Reel Lifecycle and Traceability" width="100%">
</p>

### Engineering, BOM & Production Workflow

<p align="center">
  <img src="assets/production-pipeline.svg" alt="Engineering, BOM and Production Workflow" width="100%">
</p>

---

## System Architecture

<p align="center">
  <img src="assets/architecture.svg" alt="ReelManager v4.5.0 Architecture" width="100%">
</p>

ReelManager uses a **Single-Project Modular Monolith** architecture:

- **Single Solution & Project:** `ReelManager/ReelManager.sln` and `ReelManager/ReelManager/ReelManager.csproj` host the Web UI, `/api/*` REST API, SignalR real-time hub, Web Setup Wizard, and CLI together.
- **Single Configuration File:** `ReelManager/ReelManager/appsettings.json` (`ConnectionStrings.ReelManager`) manages all runtime settings with atomic writes, startup validation, secret masking, and strict HTTP path protection.
- **Direct Data Access:** Pure `Microsoft.Data.SqlClient`, `Dapper`, and `ADO.NET` with parameterized T-SQL, `SqlBulkCopy`, and explicit transactions (no Entity Framework or Prisma).

---

## Technology Stack

| Layer | Technology |
| :--- | :--- |
| **Backend / API / CLI** | ASP.NET Core **.NET 10** |
| **Database Engine** | **Microsoft SQL Server** (`Microsoft.Data.SqlClient 8.0.0`, `Dapper 2.1.66`, `ADO.NET`) |
| **Web Frontend** | **React 19**, **TypeScript** (strict mode), **Tailwind CSS 4**, Light/Dark/System themes, EN/TR i18n |
| **Desktop Client** | **Electron 45.6.1** (`sandbox: true`, `contextIsolation: true`, `nodeIntegration: false`), **React 19**, bundled self-contained `.NET 10` backend |
| **Reporting & Labels** | `ClosedXML`, `QRCoder`, native thermal **ZPL** generator |

---

## Microsoft SQL Server & Database Scripts

ReelManager runs exclusively on **Microsoft SQL Server**:

| Edition | Recommended Use | Notes |
| :--- | :--- | :--- |
| **SQL Server 2022 / 2025 Standard & Enterprise** | Production | Full capacity, high availability, native backup compression |
| **SQL Server 2022 / 2025 Express** | Small laboratories & teams | Free edition (up to 10 GB per database) |
| **SQL Server LocalDB** *(Windows only)* | Single-user Desktop Local Mode / dev | `(localdb)\MSSQLLocalDB`; Windows-only |
| **SQL Server Developer** | Development & CI testing only | Do not deploy to production environments |

### Database Setup Options

1. **Automated Setup Wizard:** Launch the application and open `/installer` in your browser (or run `ReelManager install` via CLI) to apply all versioned T-SQL scripts automatically.
2. **Direct SQL Script Execution:** In prebuilt `publish/database/` distributions, run `ReelManager-Install-v4.5.0.sql` on an empty target database (`sqlcmd -b -f 65001`), or `ReelManager-Update-v4.5.0.sql` for idempotent schema verification.

---

## Installation & Deployment

### 1. Prebuilt Production Bundle (`publish/`)

1. Execute `database/ReelManager-Install-v4.5.0.sql` on your SQL Server database (or let the Web Setup Wizard initialize an empty database).
2. Run `httpdocs/ReelManager.exe` directly as a standalone service, or point an IIS site to `httpdocs/` (ASP.NET Core Hosting Bundle `.NET 10` with the included hardened `web.config`).
3. Open the application URL, provide the one-time setup token from `keys/setup.token`, verify the SQL Server connection, and create your administrator account.

### 2. Build From Source

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22 LTS](https://nodejs.org/), and a reachable Microsoft SQL Server instance.

```bash
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager

# Build Web Frontend into wwwroot/
cd ReelManager/ReelManager/ClientApp
npm ci && npm run build

# Run Backend (Web + API + Setup Wizard)
cd ..
dotnet run -c Release
```

### 3. Docker Compose (Self-Hosted with SQL Server 2022)

```bash
cd Deploy/Docker
docker compose up -d
```

---

## Desktop Application

The desktop client (`ReelManagerDeskop/`) bundles the self-contained `.NET 10` backend and supports two operating modes:

- **Local Server Mode (Windows):** Detects local Microsoft SQL Server Express and LocalDB instances and runs a loopback-only (`127.0.0.1`) backend.
- **Remote Server Mode (Windows / Linux / macOS):** Connects over HTTPS `/api` to your self-hosted ReelManager server with OS-encrypted credential storage (`safeStorage`).

---

## Command-Line Interface (CLI)

```bash
# Diagnostics & Version
ReelManager.exe --version --json
ReelManager.exe doctor --json

# Unattended Microsoft SQL Server Installation
echo "StrongAdminPassword!2026" | ReelManager.exe install \
  --db-host localhost --db-port 1433 --db-name ReelManager \
  --db-user reelmanager_app --db-pass "<DB_PASSWORD>" \
  --email admin@example.com --username admin --password-stdin --json

# Database & Native Backup Operations
ReelManager.exe database test --json
ReelManager.exe database status --json
ReelManager.exe database migrate --json
ReelManager.exe backup create --json
```

---

## REST API

All REST endpoints are served directly under `/api` (no URL versioning), return RFC 7807 Problem Details on errors, and expose interactive OpenAPI documentation at `/api/docs`:

| Group | Base Endpoints |
| :--- | :--- |
| Authentication & Account | `/api/auth`, `/api/account` |
| Catalog & Parametric Data | `/api/components`, `/api/categories`, `/api/manufacturers`, `/api/packages` |
| Reels & Warehouse Stock | `/api/reels`, `/api/warehouses`, `/api/locations`, `/api/stock`, `/api/inventory` |
| Engineering, BOM & Production | `/api/projects`, `/api/bom`, `/api/production` |
| Procurement | `/api/suppliers`, `/api/purchase-orders`, `/api/goods-receipts` |
| Tools, Reports & Data Exchange | `/api/barcode`, `/api/labels`, `/api/reports`, `/api/import`, `/api/export` |
| Administration & Operations | `/api/users`, `/api/roles`, `/api/api-keys`, `/api/webhooks`, `/api/settings`, `/api/backup`, `/api/audit`, `/api/system` |

---

## Security

<p align="center">
  <img src="assets/security-pipeline.svg" alt="ReelManager Security and SQL Server Protection Layers" width="100%">
</p>

- **Authentication:** `HttpOnly` SameSite cookie sessions for Web clients, short-lived JWT access tokens, rotating refresh tokens with automatic reuse detection (`401 TOKEN_REUSE_DETECTED`), and TOTP MFA with recovery codes.
- **Authorization:** Fine-grained RBAC permission policies and scoped `X-Api-Key` tokens.
- **Protection Controls:** Strict HTTP blocking of `/appsettings.json`, `/keys/`, `/data/`, `/backups/`, and encoded path traversal; secret masking with sentinel preservation; SSRF validation blocking private/metadata IPs on outbound webhooks; rate limiting and audit logging.

For vulnerability reporting, see [SECURITY.md](SECURITY.md).

---

## License

ReelManager is licensed under the **GNU Affero General Public License v3.0 (AGPL-3.0)**.  
See [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Copyright © 2026 **Hamza Deniz Yılmaz** — [reelmanager.com.tr](https://reelmanager.com.tr)
