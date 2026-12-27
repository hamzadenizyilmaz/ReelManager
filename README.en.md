<p align="center">
  <a href="https://reelmanager.com.tr"><picture><source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg"><img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" height="64"></picture></a>
  &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
  <a href="https://www.bilhost.com/panel/aff.php?aff=37"><picture><source media="(prefers-color-scheme: dark)" srcset="assets/branding/bilhost-logo-dark.svg"><img src="assets/branding/bilhost-logo.svg" alt="Bilhost" height="64"></picture></a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/readme/header-en-dark.svg">
  <img src="assets/readme/header-en-light.svg" alt="ReelManager: reels from goods receipt to production" width="100%">
</picture>

<p align="center">
  <a href="https://github.com/hamzadenizyilmaz/ReelManager/releases/latest"><img src="https://img.shields.io/github/v/release/hamzadenizyilmaz/ReelManager?label=release&color=1c5a50" alt="release"></a>
  <img src="https://img.shields.io/badge/.NET-10-1c5a50" alt=".NET 10">
  <img src="https://img.shields.io/badge/React-19-1c5a50" alt="React 19">
  <img src="https://img.shields.io/badge/database-SQL%20Server-1c5a50" alt="SQL Server">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-AGPL--3.0-1c5a50" alt="AGPL-3.0"></a>
</p>

<p align="center">
  <a href="https://reelmanager.com.tr"><b>Website</b></a> |
  <a href="#installation">Installation</a> |
  <a href="#features">Features</a> |
  <a href="#api-example">API example</a> |
  <a href="#screens">Screens</a> |
  <a href="#security">Security</a> |
  <a href="#troubleshooting">Troubleshooting</a> |
  <a href="README.md">Türkçe</a>
</p>

An open-source application that tracks electronic components, SMD reels, BOMs and production orders on your own server. It is made for laboratories, hardware teams and board assembly shops. It has a web interface, a Windows desktop application, a REST API and a command line.

## How it works

<img src="assets/readme/tour-en.gif" alt="Search a part by value, split a reel, see its history, material need, pick list, look up an error code" width="100%">

Parts, quantities and users in the recording are samples.

## Installation

You need two things:

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server 2022 or newer. On your own computer [LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb) is enough.

```powershell
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager
dotnet run --project ReelManager/ReelManager
```

1. Open `http://localhost:5080` in the browser. The setup wizard appears.
2. Paste the token from `ReelManager/ReelManager/keys/setup.token`. It is valid for 24 hours.
3. Enter the SQL Server details and press **Test connection**. For LocalDB the server is `(localdb)\MSSQLLocalDB`.
4. Create your administrator account and sign in.

The wizard creates the database and tables and locks itself afterwards. The interface is included ready to run. To change it, use [Node.js 22](https://nodejs.org/) and run `npm ci` and `npm run build` in `ReelManager/ReelManager/ClientApp`.

### Settings

Everyday settings are on the **Settings** page. The ones that belong to the server are in one file, `appsettings.json`:

| Setting | Purpose | When to change it |
|---|---|---|
| `ConnectionStrings:ReelManager` | SQL Server connection | Written by the wizard |
| `AllowedHosts` | Host names the application answers | When you add an address |
| `ReverseProxy:KnownProxies` | Trusted reverse proxies | When the proxy is another machine |
| `Backup:Directory` | Backup folder | When backups belong on another disk |
| `Webhooks:AllowPrivateNetworks` | Webhooks into the internal network | Only for internal systems you trust |

Do not commit this file after the setup. It contains the database password.

<details>
<summary><b>Install on a server</b></summary>

<br>

```powershell
dotnet publish ReelManager/ReelManager -c Release -o output
```

- For IIS, install the .NET 10 Hosting Bundle and point the site to the output folder. Turn on "Disable Overlapped Recycle" for the application pool.
- To run it without IIS, type `.\ReelManager.exe serve --urls http://127.0.0.1:5080` in the output folder.
- Publish the site over HTTPS only.
- The SQL account needs `db_owner` for setup and updates, and `dbcreator` if the wizard creates the database.

It has not been tried on IIS or Linux yet.

**Backup**

Backups, their schedule and restore are on the **Backup and restore** page. Back up the `keys` folder too and keep it apart from the database backups.

**Updates**

1. Create a backup in the panel and stop the application.
2. Replace the files. Keep `appsettings.json` and the `keys` folder.
3. Start the application and press **Update database** on the **System health** page.

</details>

<details>
<summary><b>Desktop application</b></summary>

<br>

There is an installer, an MSI and a portable package for Windows. It works in two ways:

- **Work on this computer:** starts a server with SQL Server Express or LocalDB that only this computer can reach. It stops with the application.
- **Connect to a server:** uses the server of your organization over HTTPS.

The packages are not signed, so Windows shows a warning at the first start. There is no offline mode.

</details>

## Features

| Area | What you can do |
|---|---|
| **Components** | Part number, package, value, datasheet and alternatives. A search for `100 nF` also finds a part entered as `0.1 uF` |
| **Reels** | Reels, cut tape, trays, tubes and bags. Split, move, lot, date code and split history |
| **Moisture and expiry** | MSL level, floor life, baking and expiry dates. Expired material is not given to production |
| **Warehouse** | Zones, racks and bins, stock in and out, reservations and counts |
| **BOM** | Revisions, comparison, material need, missing parts and alternatives, CSV import and export |
| **Production** | Reserves all material at once, pick list, consumption, scrap and actual cost |
| **Purchasing** | Suppliers, orders, partial receipts. A receipt creates the reels |
| **Labels and barcodes** | ZPL templates for Zebra-compatible printers, QR codes, barcode reader search |
| **Reports** | Stock value, low stock, movements. CSV and Excel |
| **Webhooks** | Signed events, retries, delivery history |
| **Administration** | Users, roles, API keys, backup, restore, audit log, system health |

The interface is available in English and Turkish, with a light and a dark theme.

### Stock is never taken twice

When a connection breaks, nobody knows whether the operation was done. A second request with the same key does not change stock. It returns the first result.

```mermaid
flowchart LR
    A[Stock out] --> B{Was this key used before?}
    B -- Yes --> C[First movement is returned, stock unchanged]
    B -- No --> D{Enough usable stock?}
    D -- No --> E[RM-STOCK-0001, nothing is written]
    D -- Yes --> F[Reel with the nearest expiry is chosen]
    F --> G[Balance and movement are written together]
```

## API example

Create a key with the permissions `components.view` and `inventory.operate` on the **API keys** page.

```powershell
$base = "https://reels.example.com"
$headers = @{ "X-Api-Key" = $env:RM_API_KEY }

$part = (Invoke-RestMethod "$base/api/components?search=0.1 uF" -Headers $headers).data.items[0]

$body = @{ componentId = $part.id; warehouseId = 1; quantity = 25; idempotencyKey = "order-1042-line-3" } | ConvertTo-Json
Invoke-RestMethod "$base/api/stock/out" -Method Post -Headers $headers -ContentType "application/json" -Body $body
```

Send the same request again and the answer says `deduplicated: true`. Stock is not taken a second time. The running application lists all routes at `/api/docs`.

<details>
<summary><b>Check a webhook signature</b></summary>

<br>

Every request carries the header `X-ReelManager-Signature: t=<time>,v1=<signature>`.

```csharp
using System.Security.Cryptography;
using System.Text;

static bool IsGenuine(string header, string body, string secret)
{
    var parts = header.Split(',').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
    var sent = DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts["t"]));
    if ((DateTimeOffset.UtcNow - sent).Duration() > TimeSpan.FromMinutes(5)) return false;

    var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{parts["t"]}.{body}"));
    return CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(parts["v1"]));
}
```

`X-ReelManager-Delivery` stays the same when a delivery is repeated.

</details>

<details>
<summary><b>Command line</b></summary>

<br>

In the folder with the `dotnet publish` output:

```powershell
.\ReelManager.exe doctor
.\ReelManager.exe database status
.\ReelManager.exe database migrate
.\ReelManager.exe backup create
.\ReelManager.exe component search --q "100 nF" --server https://reels.example.com --api-key-env RM_API_KEY
```

`--json` writes one JSON document. Exit codes: 0 success, 1 failure, 2 wrong command.

</details>

## Screens

<table>
  <tr>
    <td width="50%"><img src="assets/readme/dashboard-en.png" alt="Dashboard"><br><b>Dashboard</b></td>
    <td width="50%"><img src="assets/readme/reels-en.png" alt="Reels"><br><b>Reels</b></td>
  </tr>
  <tr>
    <td><img src="assets/readme/bom-en.png" alt="Material need"><br><b>Material need</b></td>
    <td><img src="assets/readme/production-en.png" alt="Production orders"><br><b>Production orders</b></td>
  </tr>
  <tr>
    <td><img src="assets/readme/health-en.png" alt="System health"><br><b>System health</b></td>
    <td><img src="assets/readme/errors-en.png" alt="Error codes"><br><b>Error codes</b></td>
  </tr>
</table>

The data on the screens are samples.

## Security

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/readme/flow-en-dark.svg">
  <img src="assets/readme/flow-en-light.svg" alt="Web, desktop and command line use the same server, stock rules run only on the server" width="100%">
</picture>

- Every route checks permissions on the server. A changed role or a deactivated user ends the session at once.
- 5 wrong passwords lock an account for 15 minutes. Two-step verification is available.
- Stock movements cannot be changed or deleted. A correction is a new movement.
- An API key works only with the selected permissions and is shown once.
- Webhooks are not sent to internal network addresses.
- A restore needs a password and a confirmation, and takes a safety copy first.
- Refused operations are recorded in the audit log too.

To report a vulnerability, see [SECURITY.md](SECURITY.md).

<details>
<summary><b>Roles</b></summary>

<br>

| Role | Rights |
|---|---|
| `SuperAdmin` | Everything, including restore and database updates |
| `Admin` | Administration of the system and daily work |
| `Engineer` | Components, BOMs, projects and production planning |
| `Operator` | Reels, stock, goods receipts and labels |
| `Viewer` | Read only |

You can build your own roles from single permissions.

</details>

## Troubleshooting

Every error has a number that starts with `RM-`. The most common ones:

| Code | Meaning | Solution |
|---|---|---|
| `RM-INSTALL-0003` | The setup token is wrong or expired | Restart the application and use the new token from `keys/setup.token` |
| `RM-DB-0004` | The setup cannot reach SQL Server | Check the server name, the account and the certificate option |
| `RM-DB-0008` | SQL Server does not answer | Check the service. The application continues by itself |
| `RM-MIG-0005` | The program is new, the database is not | Update the database on the **System health** page |
| `RM-AUTH-0003` | The account is locked | Wait 15 minutes or ask an administrator to unlock it |
| `RM-STOCK-0001` | Not enough usable stock | Look for reserved, quarantined or expired quantities |
| `RM-LOT-0001` | Reserved material has expired | Cancel and restart the order, or bake the reel |
| `RM-IMP-0002` | A row of the file is wrong | Correct the row named in the message. No row was saved |

All 114 codes are in [Erorr_Code.md](Erorr_Code.md) and on the **Error codes** page.

If the page says **Invalid Hostname**, add the address you use to `AllowedHosts`.

To report a problem, [open an issue](https://github.com/hamzadenizyilmaz/ReelManager/issues/new/choose). Do not include passwords, connection strings or API keys.

<details>
<summary><b>Folders</b></summary>

<br>

| Folder | Content |
|---|---|
| `ReelManager/ReelManager/Controllers` | API routes and permissions |
| `ReelManager/ReelManager/Services` | Rules for stock, production, purchasing and administration |
| `ReelManager/ReelManager/DAL` | SQL scripts, connections and transactions. No Entity Framework |
| `ReelManager/ReelManager/ClientApp` | React interface |

</details>

## Developers

[Hamza Deniz Yılmaz](https://github.com/hamzadenizyilmaz). Supported by [Bilhost](https://www.bilhost.com/panel/aff.php?aff=37).

[Changes](CHANGELOG.md) | [Contributing](CONTRIBUTING.md) | [Code of conduct](CODE_OF_CONDUCT.md) | [Third-party licenses](THIRD_PARTY_NOTICES.md) | [AGPL-3.0 license](LICENSE)
