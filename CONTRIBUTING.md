# Contributing to ReelManager

1. Fork https://github.com/hamzadenizyilmaz/ReelManager and create a feature branch.
2. Keep the architecture: one .NET 10 project, SQL Server only, Dapper and ADO.NET (no EF Core), no API versioning, no `.env` files. Business rules live in `Services`, never only in a client.
3. Database changes are new scripts in `DAL/Scripts/Updates`. Applied scripts are checked by hash and must not change.
4. New failures need an entry in `Base/ErrorCatalog.cs`, new texts an English key and a Turkish translation.
5. Describe in the pull request how you tried your change.
6. Submit a pull request under the GNU AGPL-3.0 license.
