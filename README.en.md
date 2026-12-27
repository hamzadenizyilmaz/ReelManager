<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg">
  <img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" height="64">
</picture>

[Türkçe](README.md)

ReelManager tracks electronic components reel by reel. It shows which shelf a reel is on, how many parts are left on it and which production order used it. It runs on your own server and keeps its data in SQL Server.

![Dashboard](assets/screens/dashboard-en.png)

## What it does

- Splits and moves reels, keeps lot and date codes. A split reel always shows where it came from.
- Finds a part entered as `0.1 uF` when you search for `100 nF`.
- Calculates how many parts a BOM needs, what is missing and what it costs.
- Reserves material when a production order starts, books consumption and scrap when it ends.
- Takes partial deliveries and creates the reels for them.
- Keeps material that is past its expiry date or floor life (MSL) out of production.
- Prints labels on Zebra-compatible printers and searches with a barcode reader.
- Imports and exports CSV and Excel files.

The interface is available in English and Turkish.

![Reels](assets/screens/reels-en.png)

![Material needed for a BOM](assets/screens/bom-en.png)

## Installation

You need the [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and SQL Server 2022 or newer. [LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb) is enough to try it out.

```powershell
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager
dotnet run --project ReelManager/ReelManager
```

1. Open `http://localhost:5080`.
2. Copy the setup token from `ReelManager/ReelManager/keys/setup.token`. It is valid for 24 hours.
3. Enter the SQL Server details. The server name of LocalDB is `(localdb)\MSSQLLocalDB`.
4. Create the administrator account.

The setup writes the database password to `appsettings.json`. Do not commit that file.

## Running it on a server

```powershell
dotnet publish ReelManager/ReelManager -c Release -o output
cd output
.\ReelManager.exe serve --urls http://127.0.0.1:5080
```

Expose it over HTTPS only. For IIS, install the .NET 10 Hosting Bundle, point the site to the output folder and turn on "Disable Overlapped Recycle" for the application pool. It has not been tried on IIS or Linux yet.

The application answers only to the host names in `AllowedHosts`. If the page says "Invalid Hostname", add your address there.

The SQL account needs `db_owner` for setup and updates, and `dbcreator` if the setup should create the database.

## Backup and updates

Backups, their schedule and restore are on the **Backup and restore** page. A restore asks for your password and first makes a copy of the current database. Back up the `keys` folder too, and keep it apart from the database backups.

To update, make a backup, stop the application, replace the files and start it again. Keep `appsettings.json` and the `keys` folder. Then press **Update database** on the **System health** page.

## Desktop application

The Windows application in `ReelManagerDeskop` either starts a local server on the computer or connects to an existing one over HTTPS. It does not work offline. The installers are not signed, so Windows shows a warning.

## API

Create a key on the **API keys** page. This example uses the permissions `components.view` and `inventory.operate`.

```powershell
$base = "https://reels.example.com"
$headers = @{ "X-Api-Key" = $env:RM_API_KEY }

$part = (Invoke-RestMethod "$base/api/components?search=0.1 uF" -Headers $headers).data.items[0]

$body = @{ componentId = $part.id; warehouseId = 1; quantity = 25; idempotencyKey = "order-1042-3" } | ConvertTo-Json
Invoke-RestMethod "$base/api/stock/out" -Method Post -Headers $headers -ContentType "application/json" -Body $body
```

As long as `idempotencyKey` stays the same, stock is taken once, no matter how often the request arrives. The running application lists all routes at `/api/docs`.

## Error codes

Every error has a number such as `RM-STOCK-0001`. Causes and solutions are in [Erorr_Code.md](Erorr_Code.md) and on the **Error codes** page of the application.

[Open an issue](https://github.com/hamzadenizyilmaz/ReelManager/issues) to report a problem. For vulnerabilities, follow [SECURITY.md](SECURITY.md).

## Development

The server is written with ASP.NET Core and Dapper, the interface with React and the desktop application with Electron. Changing the interface needs Node.js 22:

```powershell
cd ReelManager/ReelManager/ClientApp
npm ci
npm run build
```

Rules and tests are in [CONTRIBUTING.md](CONTRIBUTING.md), release notes in [CHANGELOG.md](CHANGELOG.md).

## License

[AGPL-3.0](LICENSE). Packages in use are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Developed by [Hamza Deniz Yılmaz](https://github.com/hamzadenizyilmaz), supported by [Bilhost](https://www.bilhost.com/panel/aff.php?aff=37). [reelmanager.com.tr](https://reelmanager.com.tr)
