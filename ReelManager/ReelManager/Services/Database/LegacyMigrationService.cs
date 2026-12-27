using ReelManager.DTOs;
using ReelManager.Services.Inventory;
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

    public async Task<ServiceResult<object>> RunAsync(LegacyMigrationRequest req, long? actor, CancellationToken ct)
    {
        if (req.Users.Count == 0 && req.Components.Count == 0)
        {
            return Failure<object>("EMPTY_MIGRATION_PAYLOAD", "Provide at least one legacy user or component record in the neutral JSON export payload.", 422);
        }

        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var invalidUsers = req.Users.Count(u =>
            u is null || string.IsNullOrWhiteSpace(u.Email) || u.Email.Length > 191 ||
            !global::System.Net.Mail.MailAddress.TryCreate(u.Email, out var mail) ||
            mail.Address != u.Email.Trim() || !emails.Add(mail.Address) || !usernames.Add(mail.User) ||
            string.IsNullOrWhiteSpace(u.PasswordHash) ||
            !global::System.Text.RegularExpressions.Regex.IsMatch(u.PasswordHash, @"\A\$2[aby]\$(0[4-9]|1[0-4])\$[./A-Za-z0-9]{53}\z"));
        var invalidComponents = req.Components.Count(c =>
            c is null || string.IsNullOrWhiteSpace(c.InternalSku) || c.InternalSku.Length > 191 ||
            !skus.Add(c.InternalSku.Trim()) || string.IsNullOrWhiteSpace(c.Name) ||
            c.Name.Length > 191 || c.ManufacturerPartNumber?.Length > 191 || c.MountingType?.Length > 191 ||
            c.MinimumStock < 0 || c.ReorderQuantity < 0 || c.QuantityTotal < 0 ||
            c.QuantityReserved != 0 || c.QuantityAvailable != c.QuantityTotal);

        if (req.DryRun)
        {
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
                    ComponentsWithStock = req.Components.Count(c => c is not null && c.QuantityTotal > 0)
                },
                Notes = new[]
                {
                    "Source checks only. Target conflicts are checked at execution. Resolve reservations before importing flat balances.",
                    "Legacy bcrypt password hashes will be preserved and transparently upgraded on next login.",
                    "Flat legacy component quantities will be converted into Reels marked with IsLegacyInventory = 1 (unknown lot/batch fields are never fabricated)."
                }
            });
        }

        if (invalidUsers > 0 || invalidComponents > 0)
            return Failure<object>("MIGRATION_INVALID", "Invalid migration payload.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;

        var defaultWhId = await scope.Connection.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT TOP 1 Id FROM dbo.Warehouses WHERE IsActive = 1 ORDER BY IsDefault DESC, Id ASC", transaction: scope.Transaction, cancellationToken: ct));

        var fallbackCatId = await scope.Connection.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT TOP 1 Id FROM dbo.Categories WHERE IsActive = 1 ORDER BY Id ASC", transaction: scope.Transaction, cancellationToken: ct));

        if (req.Components.Count > 0 && (fallbackCatId == 0 || (defaultWhId == 0 && req.Components.Any(c => c.QuantityTotal > 0))))
            return Failure<object>("MIGRATION_INVALID", "No default location or category.", 422);

        var importedUsers = 0;
        foreach (var u in req.Users)
        {
            var email = u.Email.Trim().ToLowerInvariant();
            var exists = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Users WITH (UPDLOCK, HOLDLOCK) WHERE LOWER(Email) = @Email OR Username = @Username", new { Email = email, Username = email.Split('@')[0] + "_mig" }, scope.Transaction, cancellationToken: ct));
            if (exists > 0) return Failure<object>("CONFLICT", "Migration target already exists.", 409);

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
            var sku = c.InternalSku.Trim();
            var exists = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Components WITH (UPDLOCK, HOLDLOCK) WHERE Sku = @Sku OR InternalPartNumber = @Sku", new { Sku = sku }, scope.Transaction, cancellationToken: ct));
            if (exists > 0) return Failure<object>("CONFLICT", "Migration target already exists.", 409);

            var compId = await scope.Connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    @"INSERT INTO dbo.Components (ComponentCode, InternalPartNumber, ManufacturerPartNumber, Sku, Name, Description, CategoryId, MountingType, LifecycleStatus, RohsStatus, ReachStatus, MinimumStock, TargetStock, ReorderLevel, UnitCost, Currency, DatasheetUrl, Notes, Status, CreatedAt, UpdatedAt)
                      VALUES (@Code, @Ipn, @Mpn, @Sku, @Name, @Desc, @CatId, @Mount, N'Active', N'Unknown', N'Unknown', @Min, 0, @Reorder, 0, N'USD', @Ds, @Notes, N'Active', @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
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
                        Min = c.MinimumStock,
                        Reorder = c.ReorderQuantity,
                        Ds = c.DatasheetUrl,
                        Notes = c.Notes,
                        Now = now
                    },
                    scope.Transaction,
                    cancellationToken: ct));
            importedComponents++;

            if (c.QuantityTotal > 0)
            {
                var result = await InventoryService.ApplyStockInAsync(scope, new StockOperationRequest
                {
                    ComponentId = compId, WarehouseId = defaultWhId, Quantity = c.QuantityTotal,
                    ReferenceType = "LegacyMigration", Notes = "Migrated from legacy inventory"
                }, actor, legacy: true);
                if (!result.Succeeded) return result;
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
