using ReelManager.Contracts.Database;

namespace ReelManager.Services.Database;

public sealed class LegacyMigrationUserItem
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Status { get; set; } = "active";
}

public sealed class LegacyMigrationComponentItem
{
    public string InternalSku { get; set; } = string.Empty;
    public string? ManufacturerPartNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MountingType { get; set; }
    public int MinimumStock { get; set; }
    public int ReorderQuantity { get; set; }
    public string? DatasheetUrl { get; set; }
    public string? Notes { get; set; }
    public int QuantityTotal { get; set; }
    public int QuantityAvailable { get; set; }
    public int QuantityReserved { get; set; }
}

public sealed class LegacyMigrationRequest
{
    public bool DryRun { get; set; } = true;
    public List<LegacyMigrationUserItem> Users { get; set; } = new();
    public List<LegacyMigrationComponentItem> Components { get; set; } = new();
}

/// <summary>
/// Neutral JSON-based legacy data migration into Microsoft SQL Server.
/// Supports validation, dry-run, transactional import, legacy inventory marking (IsLegacyInventory = 1),
/// and bcrypt password hash preservation without introducing any secondary database driver.
/// </summary>
public sealed class LegacyMigrationService : BaseService
{
    private readonly ITransactionManager _txManager;

    public LegacyMigrationService(ITransactionManager txManager)
    {
        _txManager = txManager;
    }

    public async Task<ServiceResult<object>> RunAsync(LegacyMigrationRequest req, CancellationToken ct)
    {
        if (req.Users.Count == 0 && req.Components.Count == 0)
        {
            return Failure<object>("EMPTY_MIGRATION_PAYLOAD", "Provide at least one legacy user or component record in the neutral JSON export payload.", 422);
        }

        if (req.DryRun)
        {
            var invalidUsers = req.Users.Count(u => string.IsNullOrWhiteSpace(u.Email));
            var invalidComponents = req.Components.Count(c => string.IsNullOrWhiteSpace(c.InternalSku) || string.IsNullOrWhiteSpace(c.Name));

            return Success<object>(new
            {
                Mode = "DryRun",
                SourceValidated = invalidUsers == 0 && invalidComponents == 0,
                Counts = new
                {
                    Users = req.Users.Count,
                    InvalidUsers = invalidUsers,
                    Components = req.Components.Count,
                    InvalidComponents = invalidComponents,
                    ComponentsWithStock = req.Components.Count(c => c.QuantityTotal > 0)
                },
                Notes = new[]
                {
                    "Neutral JSON export payload validated without modifying source files.",
                    "Legacy bcrypt password hashes will be preserved and transparently upgraded on next login.",
                    "Flat legacy component quantities will be converted into Reels marked with IsLegacyInventory = 1 (unknown lot/batch fields are never fabricated)."
                }
            });
        }

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;

        var defaultWhId = await scope.Connection.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT TOP 1 Id FROM dbo.Warehouses ORDER BY IsDefault DESC, Id ASC", transaction: scope.Transaction, cancellationToken: ct));

        var fallbackCatId = await scope.Connection.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT TOP 1 Id FROM dbo.Categories ORDER BY Id ASC", transaction: scope.Transaction, cancellationToken: ct));

        var importedUsers = 0;
        foreach (var u in req.Users)
        {
            if (string.IsNullOrWhiteSpace(u.Email)) continue;
            var email = u.Email.Trim().ToLowerInvariant();
            var exists = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Users WHERE LOWER(Email) = @Email", new { Email = email }, scope.Transaction, cancellationToken: ct));
            if (exists > 0) continue;

            var parts = (u.Name ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            await scope.Connection.ExecuteAsync(
                new CommandDefinition(
                    @"INSERT INTO dbo.Users (Username, Email, FirstName, LastName, PasswordHash, SecurityStamp, IsActive, IsLockedOut, FailedLoginCount, MustChangePassword, MfaEnabled, Language, Theme, CreatedAt, UpdatedAt)
                      VALUES (@Username, @Email, @First, @Last, @Hash, @Stamp, @Active, 0, 0, 0, 0, N'en', N'system', @Now, @Now)",
                    new
                    {
                        Username = email.Split('@')[0] + "_mig",
                        Email = email,
                        First = parts.Length > 0 ? parts[0] : "Migrated",
                        Last = parts.Length > 1 ? parts[1] : "User",
                        Hash = u.PasswordHash,
                        Stamp = SecurityHelper.GenerateSecureToken(16),
                        Active = string.Equals(u.Status, "active", StringComparison.OrdinalIgnoreCase) ? 1 : 0,
                        Now = now
                    },
                    scope.Transaction,
                    cancellationToken: ct));
            importedUsers++;
        }

        var importedComponents = 0;
        var importedReels = 0;
        foreach (var c in req.Components)
        {
            if (string.IsNullOrWhiteSpace(c.InternalSku) || string.IsNullOrWhiteSpace(c.Name)) continue;
            var sku = c.InternalSku.Trim();
            var exists = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Components WHERE Sku = @Sku", new { Sku = sku }, scope.Transaction, cancellationToken: ct));
            if (exists > 0) continue;

            var compId = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    @"INSERT INTO dbo.Components (ComponentCode, InternalPartNumber, ManufacturerPartNumber, Sku, Name, Description, CategoryId, MountingType, LifecycleStatus, RohsStatus, ReachStatus, MinimumStock, TargetStock, ReorderLevel, UnitCost, Currency, DatasheetUrl, Notes, Status, CreatedAt, UpdatedAt)
                      VALUES (@Code, @Ipn, @Mpn, @Sku, @Name, @Desc, @CatId, @Mount, N'Active', N'Compliant', N'Compliant', @Min, 0, @Reorder, 0, N'USD', @Ds, @Notes, N'Active', @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                    new
                    {
                        Code = SecurityHelper.GenerateCode("RM", 4),
                        Ipn = sku,
                        Mpn = string.IsNullOrWhiteSpace(c.ManufacturerPartNumber) ? sku : c.ManufacturerPartNumber.Trim(),
                        Sku = sku,
                        Name = c.Name.Trim(),
                        Desc = c.Description,
                        CatId = fallbackCatId,
                        Mount = string.IsNullOrWhiteSpace(c.MountingType) ? "SMD" : c.MountingType.Trim(),
                        Min = Math.Max(0, c.MinimumStock),
                        Reorder = Math.Max(0, c.ReorderQuantity),
                        Ds = c.DatasheetUrl,
                        Notes = c.Notes,
                        Now = now
                    },
                    scope.Transaction,
                    cancellationToken: ct));
            importedComponents++;

            if (c.QuantityTotal > 0)
            {
                var qtyAvail = Math.Clamp(c.QuantityAvailable, 0, c.QuantityTotal);
                var qtyRes = Math.Clamp(c.QuantityReserved, 0, Math.Max(0, c.QuantityTotal - qtyAvail));
                var reelCode = SecurityHelper.GenerateCode("RL-LEG", 4);

                await scope.Connection.ExecuteAsync(
                    new CommandDefinition(
                        @"INSERT INTO dbo.Reels (ReelCode, ComponentId, StockForm, Barcode, QrCode, InitialQuantity, CurrentQuantity, AvailableQuantity, ReservedQuantity, DamagedQuantity, QuarantineQuantity, UnitCost, Currency, WarehouseId, ReceivedDate, Status, IsLegacyInventory, Notes, RowVersion, CreatedAt, UpdatedAt)
                          VALUES (@Code, @CompId, N'Loose', @Code, @Code, @Tot, @Tot, @Avail, @Res, 0, 0, 0, N'USD', @WhId, @Now, N'Active', 1, N'Migrated from Legacy ReelManager export', 1, @Now, @Now)",
                        new { Code = reelCode, CompId = compId, Tot = c.QuantityTotal, Avail = qtyAvail, Res = qtyRes, WhId = defaultWhId, Now = now },
                        scope.Transaction,
                        cancellationToken: ct));
                importedReels++;
            }
        }

        await scope.CommitAsync(ct);
        return Success<object>(new
        {
            Mode = "Executed",
            ImportedUsers = importedUsers,
            ImportedComponents = importedComponents,
            CreatedLegacyReels = importedReels,
            SourceModified = false
        }, "Legacy data migration into Microsoft SQL Server completed.");
    }
}
