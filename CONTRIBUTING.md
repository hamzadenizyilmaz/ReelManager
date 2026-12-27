# Contributing to ReelManager

1. Fork https://github.com/hamzadenizyilmaz/ReelManager and create a feature branch.
2. Keep the architecture: one .NET 10 project, SQL Server only, Dapper and ADO.NET (no EF Core), no API versioning, no `.env` files. Business rules live in `Services`, never only in a client.
3. Database changes are new scripts in `DAL/Scripts/Updates`. Applied scripts are checked by hash and must not change.
4. New failures need an entry in `Base/ErrorCatalog.cs`, new texts an English key and a Turkish translation. The checks fail otherwise.
5. Add a test that fails without your change and run the tests below.
6. Submit a pull request under the GNU AGPL-3.0 license.

## Tests

```powershell
dotnet test ReelManager/ReelManager.sln -c Release
npm --prefix ReelManager/ReelManager/ClientApp test
npm --prefix ReelManagerDeskop/ReelManagerDeskop test
node tests/catalog.mjs
```

The workflow tests start a real server on SQL Server LocalDB and use Chrome. They only accept an instance whose name starts with `RMAudit` and create their own database in it.

```powershell
npm --prefix tests ci
dotnet publish ReelManager/ReelManager -c Release -o publish/qa
sqllocaldb create RMAuditLocal -s
$env:RM_TEST_CHANNEL = "chrome"
node tests/workflows.mjs RMAuditLocal publish/qa --browser
```

Other modes: `--lifecycle`, `--access`, `--matrix`, `--contracts`, `--refusals`, `--fuzz`, `--recovery`, `--outage`, `--installer`, `--screens`, `--states`, `--pages`, `--stress`, `--benchmark`, `--scale`.

After adding an error code run `node tests/catalog.mjs --write`.
