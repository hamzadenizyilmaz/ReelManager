using ReelManager.Contracts.Database;
using ReelManager.DTOs;
using ReelManager.Services.Webhooks;

namespace ReelManager.Services.Inventory;

public sealed class InventoryService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;
    private readonly IOptionsMonitor<InventoryOptions> _options;

    public InventoryService(IDbConnectionFactory dbFactory, ITransactionManager txManager, IOptionsMonitor<InventoryOptions> options)
    {
        _options = options;
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    // Warehouses & Locations
    public async Task<ServiceResult<IReadOnlyList<WarehouseDto>>> ListWarehousesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var list = (await conn.QueryAsync<WarehouseDto>(
            @"SELECT w.Id, w.Code, w.Name, w.Description, w.Address, w.IsDefault, w.IsActive,
                     (SELECT COUNT(1) FROM StorageLocations l WHERE l.WarehouseId = w.Id) AS LocationCount,
                     (SELECT COUNT(1) FROM Reels r WHERE r.WarehouseId = w.Id AND r.Status = 'Active') AS ReelCount
              FROM Warehouses w ORDER BY w.IsDefault DESC, w.Name")).ToList();
        return Success<IReadOnlyList<WarehouseDto>>(list);
    }

    public Task<ServiceResult<long>> CreateWarehouseAsync(SaveWarehouseRequest req, CancellationToken ct) => SaveWarehouseAsync(null, req, ct);

    public async Task<ServiceResult<long>> SaveWarehouseAsync(long? id, SaveWarehouseRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            return Failure<long>("VALIDATION_ERROR", "Code and name are required.", 422);
        var created = id is null;
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var (db, tx) = (scope.Connection, scope.Transaction);
        var args = new { id, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.Description, req.Address, req.IsActive };
        if (id is not null)
        {
            var isDefault = await db.ExecuteScalarAsync<bool?>("SELECT IsDefault FROM Warehouses WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id", args, tx);
            if (isDefault is null) return Failure<long>("NOT_FOUND", "Warehouse not found.", 404);
            if (isDefault.Value && (!req.IsActive || !req.IsDefault))
                return Failure<long>("DEFAULT_WAREHOUSE", "Choose another default first.", 409);
            if (!req.IsActive && await db.ExecuteScalarAsync<int>(
                @"SELECT (SELECT COUNT(*) FROM Reels WITH (HOLDLOCK) WHERE WarehouseId = @id AND CurrentQuantity > 0)
                       + (SELECT COUNT(*) FROM ProductionOrders WHERE WarehouseId = @id AND Status IN (N'Planned', N'InProgress'))", args, tx) > 0)
                return Failure<long>("WAREHOUSE_IN_USE", "Warehouse still holds stock or open orders.", 409);
            await db.ExecuteAsync(@"UPDATE Warehouses SET Code = @Code, Name = @Name, Description = @Description, Address = @Address,
                IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id", args, tx);
        }
        else
        {
            if (req.IsDefault && !req.IsActive) return Failure<long>("DEFAULT_WAREHOUSE", "The default must be active.", 409);
            id = await db.ExecuteScalarAsync<long>(
                @"INSERT INTO Warehouses (Code, Name, Description, Address, IsDefault, IsActive, CreatedAt, UpdatedAt) OUTPUT INSERTED.Id
                  VALUES (@Code, @Name, @Description, @Address, 0, @IsActive, SYSUTCDATETIME(), SYSUTCDATETIME())", args, tx);
        }
        if (req.IsDefault)
            await db.ExecuteAsync("UPDATE Warehouses SET IsDefault = 0 WHERE IsDefault = 1 AND Id <> @id; UPDATE Warehouses SET IsDefault = 1 WHERE Id = @id", new { id }, tx);
        await scope.CommitAsync(ct);
        return created ? Created(id.Value, "Warehouse created.") : Success(id.Value, "Warehouse updated.");
    }

    /// <summary>Removes a warehouse that was never used. A warehouse with history can only be closed.</summary>
    public async Task<ServiceResult> DeleteWarehouseAsync(long id, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var isDefault = await scope.Connection.ExecuteScalarAsync<bool?>(
            "SELECT IsDefault FROM Warehouses WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id", new { id }, scope.Transaction);
        if (isDefault is null) return Failure("NOT_FOUND", "Warehouse not found.", 404);
        if (isDefault.Value) return Failure("DEFAULT_WAREHOUSE", "Choose another default first.", 409);
        try { await scope.Connection.ExecuteAsync("DELETE FROM Warehouses WHERE Id = @id", new { id }, scope.Transaction); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { return Failure("WAREHOUSE_IN_USE", "Warehouse is referenced.", 409); }
        await scope.CommitAsync(ct);
        return Success("Warehouse deleted.");
    }

    public async Task<ServiceResult<IReadOnlyList<StorageLocationDto>>> ListLocationsAsync(long? warehouseId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = warehouseId.HasValue ? "WHERE l.WarehouseId = @WhId" : string.Empty;
        var list = (await conn.QueryAsync<StorageLocationDto>(
            $@"SELECT l.Id, l.WarehouseId, w.Name AS WarehouseName, l.ParentId, l.Code, l.Name, l.LocationType, l.QrCode, l.Description, l.IsActive,
                      (SELECT COUNT(*) FROM Reels r WHERE r.StorageLocationId = l.Id AND r.CurrentQuantity > 0) AS ReelCount
               FROM StorageLocations l
               INNER JOIN Warehouses w ON w.Id = l.WarehouseId
               {where}
               ORDER BY w.Name, l.Code", new { WhId = warehouseId })).ToList();
        return Success<IReadOnlyList<StorageLocationDto>>(list);
    }

    public async Task<ServiceResult<long>> CreateLocationAsync(SaveLocationRequest req, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, req.ParentId))
            return Failure<long>("INVALID_LOCATION", "Invalid parent location.", 422);
        var now = DateTime.UtcNow;
        var code = req.Code.Trim().ToUpperInvariant();
        var id = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO StorageLocations (WarehouseId, ParentId, Code, Name, LocationType, QrCode, Description, IsActive, CreatedAt, UpdatedAt)
              VALUES (@WarehouseId, @ParentId, @Code, @Name, @LocationType, @QrCode, @Description, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { req.WarehouseId, req.ParentId, Code = code, Name = req.Name.Trim(), req.LocationType, QrCode = code, req.Description, IsActive = req.IsActive ? 1 : 0, Now = now }, scope.Transaction);
        await scope.CommitAsync(ct);
        return Created(id, "Storage location created.");
    }

    public async Task<ServiceResult> UpdateLocationAsync(long id, SaveLocationRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) return Failure("VALIDATION_ERROR", "Code and name are required.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var (db, tx) = (scope.Connection, scope.Transaction);
        // One writer per warehouse tree. Two simultaneous moves could otherwise close a cycle.
        var warehouse = await db.ExecuteScalarAsync<long?>(
            @"SELECT w.Id FROM Warehouses w WITH (UPDLOCK, HOLDLOCK) JOIN StorageLocations l ON l.WarehouseId = w.Id WHERE l.Id = @id", new { id }, tx);
        if (warehouse is null) return Failure("NOT_FOUND", "Location not found.", 404);
        if (warehouse != req.WarehouseId) return Failure("INVALID_LOCATION", "A location stays in its warehouse.", 422);
        if (req.ParentId is not null)
        {
            if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, req.ParentId)) return Failure("INVALID_LOCATION", "Invalid parent location.", 422);
            if (await db.ExecuteScalarAsync<int>(
                @"WITH up AS (SELECT Id, ParentId FROM StorageLocations WHERE Id = @ParentId
                              UNION ALL SELECT l.Id, l.ParentId FROM StorageLocations l JOIN up ON l.Id = up.ParentId)
                  SELECT COUNT(*) FROM up WHERE Id = @id", new { id, req.ParentId }, tx) > 0)
                return Failure("LOCATION_CYCLE", "Parent is a descendant.", 422);
        }
        if (!req.IsActive && await LocationInUseAsync(scope, id)) return Failure("LOCATION_IN_USE", "Location still in use.", 409);
        await db.ExecuteAsync(
            @"UPDATE StorageLocations SET ParentId = @ParentId, Code = @Code, QrCode = @Code, Name = @Name, LocationType = @LocationType,
                  Description = @Description, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, req.ParentId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.LocationType, req.Description, req.IsActive }, tx);
        await scope.CommitAsync(ct);
        return Success("Location updated.");
    }

    public async Task<ServiceResult> DeleteLocationAsync(long id, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM StorageLocations WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id", new { id }, scope.Transaction) == 0)
            return Failure("NOT_FOUND", "Location not found.", 404);
        if (await LocationInUseAsync(scope, id)) return Failure("LOCATION_IN_USE", "Location still in use.", 409);
        try { await scope.Connection.ExecuteAsync("DELETE FROM StorageLocations WHERE Id = @id", new { id }, scope.Transaction); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { return Failure("LOCATION_IN_USE", "Location is referenced by the ledger.", 409); }
        await scope.CommitAsync(ct);
        return Success("Location deleted.");
    }

    private static async Task<bool> LocationInUseAsync(IDbTransactionScope scope, long id) =>
        await scope.Connection.ExecuteScalarAsync<int>(
            @"SELECT (SELECT COUNT(*) FROM Reels WITH (HOLDLOCK) WHERE StorageLocationId = @id AND CurrentQuantity > 0)
                   + (SELECT COUNT(*) FROM StorageLocations WITH (HOLDLOCK) WHERE ParentId = @id AND IsActive = 1)", new { id }, scope.Transaction) > 0;

    // Inventory Summary & Movements
    public async Task<ServiceResult<IReadOnlyList<object>>> GetInventorySummaryAsync(long? warehouseId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var whFilter = warehouseId.HasValue ? "AND r.WarehouseId = @WhId" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT c.Id AS ComponentId, c.Sku, c.ManufacturerPartNumber, c.Name, c.MinimumStock, c.UnitCost, c.Currency,
                      COALESCE(SUM(CONVERT(BIGINT, r.CurrentQuantity)), 0) AS TotalQuantity,
                      COALESCE(SUM(CONVERT(BIGINT, r.AvailableQuantity)), 0) AS AvailableQuantity,
                      COALESCE(SUM(CONVERT(BIGINT, r.ReservedQuantity)), 0) AS ReservedQuantity,
                      COALESCE(SUM(CONVERT(BIGINT, r.QuarantineQuantity)), 0) AS QuarantineQuantity,
                      COUNT(r.Id) AS ReelCount
               FROM Components c
               LEFT JOIN Reels r ON r.ComponentId = c.Id AND r.Status != 'Archived' {whFilter}
               WHERE c.Status != 'Archived'
               GROUP BY c.Id, c.Sku, c.ManufacturerPartNumber, c.Name, c.MinimumStock, c.UnitCost, c.Currency
               ORDER BY c.Name", new { WhId = warehouseId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<PagedResponse<object>>> ListBalancesAsync(PagedRequest page, long? warehouseId, bool lowStockOnly, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var search = string.IsNullOrWhiteSpace(page.Search) ? null : SqlText.Contains(page.Search);
        var args = new { warehouseId, search, page.Offset, page.PageSize };
        // Quantities are filtered by warehouse. The low-stock rule always uses the company-wide balance, as alerts do.
        var filter = $@"c.Status <> N'Archived' {(search is null ? "" : $"AND {SqlText.Matches("c", "@search")}")}
              {(lowStockOnly ? "AND c.Id IN (SELECT ComponentId FROM vw_LowStockComponents)" : "")}";
        var narrowed = search is not null || lowStockOnly;
        await using var result = await conn.QueryMultipleAsync(new CommandDefinition(
            $@"{(narrowed ? $@"SELECT c.Id INTO #hits FROM Components c WHERE {filter};
               SELECT COUNT_BIG(*) FROM #hits;" : $"SELECT COUNT_BIG(*) FROM Components c WHERE {filter};")}
               WITH p AS (SELECT c.Id FROM Components c {(narrowed ? "JOIN #hits h ON h.Id = c.Id" : $"WHERE {filter}")} ORDER BY c.Name, c.Id OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY)
               SELECT c.Id AS ComponentId, c.Sku, c.ManufacturerPartNumber, c.Name, c.MinimumStock, q.*
               FROM p JOIN Components c ON c.Id = p.Id
               CROSS APPLY (SELECT
                   COALESCE(SUM(CONVERT(BIGINT, r.CurrentQuantity)), 0) AS TotalQuantity,
                   COALESCE(SUM(CONVERT(BIGINT, CASE WHEN r.Status = N'Active' AND u.IsExpired = 0 AND u.IsFloorLifeExceeded = 0 THEN r.AvailableQuantity ELSE 0 END)), 0) AS AvailableQuantity,
                   COALESCE(SUM(CONVERT(BIGINT, r.ReservedQuantity)), 0) AS ReservedQuantity,
                   COALESCE(SUM(CONVERT(BIGINT, r.QuarantineQuantity)), 0) AS QuarantineQuantity,
                   COALESCE(SUM(CONVERT(BIGINT, CASE WHEN r.Status = N'Active' AND (u.IsExpired = 1 OR u.IsFloorLifeExceeded = 1) THEN r.AvailableQuantity ELSE 0 END)), 0) AS BlockedQuantity,
                   COUNT(CASE WHEN r.CurrentQuantity > 0 THEN 1 END) AS ReelCount
                 FROM Reels r JOIN vw_ReelUsability u ON u.ReelId = r.Id
                 WHERE r.ComponentId = c.Id AND r.Status <> N'Archived' AND (@warehouseId IS NULL OR r.WarehouseId = @warehouseId)) q
               ORDER BY c.Name, c.Id", args, cancellationToken: ct));
        var total = await result.ReadSingleAsync<long>();
        var rows = await result.ReadAsync();
        return Success(PagedResponse<object>.Create(rows, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<object>> StockInAsync(StockOperationRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var result = await ApplyStockInAsync(scope, req, performedBy);
        if (result.Succeeded) await scope.CommitAsync(ct);
        return result;
    }

    internal static async Task<ServiceResult<object>> ApplyStockInAsync(IDbTransactionScope scope, StockOperationRequest req, long? performedBy, bool legacy = false)
    {
        if (req.Quantity <= 0 || req.IdempotencyKey?.Length > 191)
            return Failure<object>("INVALID_QTY", "Invalid quantity or key length.", 422);
        req.IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        var hash = StockGuard.Fingerprint("in", req, performedBy);
        if (req.IdempotencyKey is not null)
        {
            var existing = await scope.Connection.QuerySingleOrDefaultAsync<(long Id, string? Hash)>(
                "SELECT Id, RequestHash FROM StockMovements WITH (UPDLOCK, HOLDLOCK) WHERE IdempotencyKey = @Key",
                new { Key = req.IdempotencyKey }, scope.Transaction);
            if (existing.Id > 0)
                return existing.Hash == hash
                    ? Success<object>(new { MovementId = existing.Id, Deduplicated = true }, "Stock operation already applied.")
                    : Failure<object>("IDEMPOTENCY_CONFLICT", "This key was used for a different request.", 409);
        }
        if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, req.StorageLocationId))
            return Failure<object>("INVALID_LOCATION", "Invalid warehouse or location.", 422);


        if (await scope.Connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Components WITH (HOLDLOCK) WHERE Id = @ComponentId AND Status <> 'Archived'",
                new { req.ComponentId }, scope.Transaction) == 0)
            return Failure<object>("NOT_FOUND", "No active component.", 404);

        var now = DateTime.UtcNow;
        long reelId;
        int beforeQty = 0;
        var movementLocation = req.StorageLocationId;

        if (req.ReelId.HasValue)
        {
            var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                "SELECT Id, CurrentQuantity, RowVersion, ComponentId, WarehouseId, StorageLocationId, Status, UnitCost, Currency FROM Reels WITH (UPDLOCK) WHERE Id = @Id", new { Id = req.ReelId.Value }, scope.Transaction);
            if (reel is null) return Failure<object>("NOT_FOUND", "Target reel not found.", 404);
            if ((long)reel.ComponentId != req.ComponentId || (long)reel.WarehouseId != req.WarehouseId ||
                (req.StorageLocationId.HasValue && req.StorageLocationId != (long?)reel.StorageLocationId) ||
                (string)reel.Status is not ("Active" or "Depleted"))
                return Failure<object>("REEL_MISMATCH", "Reel does not match stock request.", 409);
            // A top-up without a price keeps the price of the reel. It was recorded as free stock in USD before.
            req.UnitCost ??= Convert.ToDecimal(reel.UnitCost);
            req.Currency ??= (string)reel.Currency;
            movementLocation = (long?)reel.StorageLocationId;
            beforeQty = (int)reel.CurrentQuantity;
            if (req.Quantity > int.MaxValue - beforeQty)
                return Failure<object>("INVALID_QTY", "Stock exceeds supported range.", 422);
            reelId = req.ReelId.Value;

            var rows = await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET CurrentQuantity = CurrentQuantity + @Qty, AvailableQuantity = AvailableQuantity + @Qty,
                                   Status = 'Active', RowVersion = RowVersion + 1, UpdatedAt = @Now
                  WHERE Id = @Id AND RowVersion = @Ver",
                new { Qty = req.Quantity, Now = now, Id = reelId, Ver = (int)reel.RowVersion }, scope.Transaction);
            if (rows == 0) return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent reel update detected.", 409);
        }
        else
        {
            var reelCode = SecurityHelper.GenerateCode("RL", 4);
            reelId = await scope.Connection.ExecuteScalarAsync<long>(
                @"INSERT INTO Reels (ReelCode, ComponentId, StockForm, Barcode, QrCode, InitialQuantity, CurrentQuantity, AvailableQuantity,
                                     ReservedQuantity, DamagedQuantity, QuarantineQuantity, UnitCost, Currency, WarehouseId, StorageLocationId,
                                     ReceivedDate, Status, Notes, RowVersion, CreatedAt, UpdatedAt, IsLegacyInventory)
                  VALUES (@Code, @CompId, @Form, @Code, @Code, @Qty, @Qty, @Qty, 0, 0, 0, @Cost, @Cur, @WhId, @LocId, @Now, 'Active', @Notes, 1, @Now, @Now, @Legacy); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new
                {
                    Code = reelCode,
                    Form = legacy ? "Loose" : "Reel",
                    Legacy = legacy,
                    CompId = req.ComponentId,
                    Qty = req.Quantity,
                    Cost = req.UnitCost ?? 0m,
                    Cur = (req.Currency ?? "USD").ToUpperInvariant(),
                    WhId = req.WarehouseId,
                    LocId = req.StorageLocationId,
                    req.Notes,
                    Now = now
                }, scope.Transaction);
        }

        var movNumber = SecurityHelper.GenerateCode("MOV", 5);
        await scope.Connection.ExecuteAsync(
            @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, IdempotencyKey, RequestHash, Reason, Notes, PerformedBy, CreatedAt)
              VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'IN', @Qty, @Before, @After, @Cost, @Cur, @RefType, @RefId, @Key, @hash, @Reason, @Notes, @UserId, @Now)",
            new
            {
                Num = movNumber,
                CompId = req.ComponentId,
                ReelId = reelId,
                WhId = req.WarehouseId,
                LocId = movementLocation,
                Qty = req.Quantity,
                Before = beforeQty,
                After = beforeQty + req.Quantity,
                Cost = req.UnitCost ?? 0m,
                Cur = (req.Currency ?? "USD").ToUpperInvariant(),
                RefType = req.ReferenceType ?? "Manual",
                RefId = req.ReferenceId,
                hash, Key = req.IdempotencyKey,
                Reason = req.Reason ?? "Stock In",
                req.Notes,
                UserId = performedBy,
                Now = now
            }, scope.Transaction);

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.StockIn, new { MovementNumber = movNumber, req.ComponentId, ReelId = reelId, req.WarehouseId, req.Quantity });
        return Created<object>(new { MovementNumber = movNumber, ReelId = reelId, QuantityAfter = beforeQty + req.Quantity }, "Stock added.");
    }

    public async Task<ServiceResult<object>> StockOutAsync(StockOperationRequest req, long? performedBy, CancellationToken ct)
    {
        if (req.Quantity <= 0 || req.IdempotencyKey?.Length > 191)
            return Failure<object>("INVALID_QTY", "Invalid quantity or key length.", 422);
        req.IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var hash = StockGuard.Fingerprint("out", req, performedBy);
        if (req.IdempotencyKey is not null)
        {
            var existing = await scope.Connection.QuerySingleOrDefaultAsync<(long Id, string? Hash)>(
                "SELECT Id, RequestHash FROM StockMovements WITH (UPDLOCK, HOLDLOCK) WHERE IdempotencyKey = @Key",
                new { Key = req.IdempotencyKey }, scope.Transaction);
            if (existing.Id > 0)
                return existing.Hash == hash
                    ? Success<object>(new { MovementId = existing.Id, Deduplicated = true }, "Stock operation already applied.")
                    : Failure<object>("IDEMPOTENCY_CONFLICT", "This key was used for a different request.", 409);
        }
        if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, req.StorageLocationId))
            return Failure<object>("INVALID_LOCATION", "Invalid warehouse or location.", 422);


        // Select candidate reels (explicit reel or FIFO/FEFO across warehouse)
        var strategy = string.IsNullOrWhiteSpace(req.Strategy) ? _options.CurrentValue.DefaultAllocationStrategy : req.Strategy;
        var orderClause = string.Equals(strategy, "FIFO", StringComparison.OrdinalIgnoreCase)
            ? "ORDER BY r.ReceivedDate, r.Id"
            : "ORDER BY CASE WHEN r.ExpirationDate IS NULL THEN 1 ELSE 0 END, r.ExpirationDate, r.ReceivedDate, r.Id";

        // Automatic picking skips expired and over-exposed material. Naming a reel still allows its disposal.
        var candidates = req.ReelId.HasValue
            ? (await scope.Connection.QueryAsync<dynamic>(
                "SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, AvailableQuantity, UnitCost, Currency, RowVersion FROM Reels WITH (UPDLOCK) WHERE Id = @Id AND Status = 'Active' AND ComponentId = @ComponentId AND WarehouseId = @WarehouseId",
                new { Id = req.ReelId.Value, req.ComponentId, req.WarehouseId }, scope.Transaction)).ToList()
            : (await scope.Connection.QueryAsync<dynamic>(
                $@"SELECT r.Id, r.ComponentId, r.WarehouseId, r.StorageLocationId, r.CurrentQuantity, r.AvailableQuantity, r.UnitCost, r.Currency, r.RowVersion
                   FROM Reels r WITH (UPDLOCK) {StockGuard.Usable}
                   WHERE r.ComponentId = @CompId AND r.WarehouseId = @WhId AND r.Status = 'Active' AND r.AvailableQuantity > 0 {orderClause}",
                new { CompId = req.ComponentId, WhId = req.WarehouseId }, scope.Transaction)).ToList();

        if (req.StorageLocationId.HasValue)
            candidates.RemoveAll(r => (long?)r.StorageLocationId != req.StorageLocationId);
        var totalAvailable = candidates.Sum(r => (long)r.AvailableQuantity);
        if (totalAvailable < req.Quantity)
            return Failure<object>("INSUFFICIENT_STOCK", $"Insufficient available stock. Requested: {req.Quantity}, Available: {totalAvailable}.", 409);

        var remaining = req.Quantity;
        var now = DateTime.UtcNow;
        var movements = new List<string>();

        foreach (var r in candidates)
        {
            if (remaining <= 0) break;
            int avail = (int)r.AvailableQuantity;
            int curr = (int)r.CurrentQuantity;
            int take = Math.Min(remaining, avail);

            var newCurr = curr - take;
            var newStatus = newCurr == 0 ? "Depleted" : "Active";

            var updated = await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET CurrentQuantity = CurrentQuantity - @Take, AvailableQuantity = AvailableQuantity - @Take,
                                   Status = @Status, RowVersion = RowVersion + 1, UpdatedAt = @Now
                  WHERE Id = @Id AND RowVersion = @Ver AND AvailableQuantity >= @Take",
                new { Take = take, Status = newStatus, Now = now, Id = (long)r.Id, Ver = (int)r.RowVersion }, scope.Transaction);

            if (updated == 0)
                return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent stock modification detected. Retry.", 409);

            var movNum = SecurityHelper.GenerateCode("MOV", 5);
            movements.Add(movNum);
            await scope.Connection.ExecuteAsync(
                @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, IdempotencyKey, RequestHash, Reason, Notes, PerformedBy, CreatedAt)
                  VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'OUT', @NegTake, @Before, @After, @Cost, @Cur, @RefType, @RefId, @Key, @hash, @Reason, @Notes, @UserId, @Now)",
                new
                {
                    Num = movNum,
                    CompId = (long)r.ComponentId,
                    ReelId = (long)r.Id,
                    WhId = (long)r.WarehouseId,
                    LocId = (long?)r.StorageLocationId,
                    NegTake = -take,
                    Before = curr,
                    After = newCurr,
                    Cost = Convert.ToDecimal(r.UnitCost),
                    Cur = (string)r.Currency,
                    RefType = req.ReferenceType ?? "Manual",
                    RefId = req.ReferenceId,
                    hash, Key = movements.Count == 1 ? req.IdempotencyKey : null,
                    Reason = req.Reason ?? "Stock Out",
                    req.Notes,
                    UserId = performedBy,
                    Now = now
                }, scope.Transaction);

            remaining -= take;
        }

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.StockOut, new { Movements = movements, req.ComponentId, req.WarehouseId, req.Quantity });
        await scope.CommitAsync(ct);
        return Success<object>(new { Movements = movements, QuantityDeducted = req.Quantity }, "Stock deducted.");
    }

    public async Task<ServiceResult<object>> AdjustStockAsync(StockAdjustRequest req, long? performedBy, CancellationToken ct)
    {
        if (req.QuantityDelta == 0) return Failure<object>("INVALID_DELTA", "Quantity delta cannot be zero.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var result = await ApplyAdjustmentAsync(scope, req, performedBy);
        if (result.Succeeded) await scope.CommitAsync(ct);
        return result;
    }

    private static async Task<ServiceResult<object>> ApplyAdjustmentAsync(
        IDbTransactionScope scope, StockAdjustRequest req, long? performedBy)
    {
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, AvailableQuantity, UnitCost, Currency, RowVersion FROM Reels WITH (UPDLOCK) WHERE Id = @Id AND Status IN ('Active','Depleted')",
            new { Id = req.ReelId }, scope.Transaction);
        if (reel is null) return Failure<object>("NOT_FOUND", "Reel not found.", 404);

        int curr = (int)reel.CurrentQuantity;
        int avail = (int)reel.AvailableQuantity;
        if (req.QuantityDelta > int.MaxValue - curr)
            return Failure<object>("INVALID_DELTA", "Stock exceeds supported range.", 422);
        if (req.QuantityDelta < -avail || req.QuantityDelta < -curr)
            return Failure<object>("NEGATIVE_STOCK", "Adjustment would result in negative stock.", 409);

        var now = DateTime.UtcNow;
        var updated = await scope.Connection.ExecuteAsync(
            @"UPDATE Reels SET CurrentQuantity = CurrentQuantity + @Delta, AvailableQuantity = AvailableQuantity + @Delta,
                               Status = CASE WHEN CurrentQuantity + @Delta = 0 THEN 'Depleted' ELSE 'Active' END,
                               RowVersion = RowVersion + 1, UpdatedAt = @Now
              WHERE Id = @Id AND RowVersion = @Ver",
            new { Delta = req.QuantityDelta, Now = now, Id = req.ReelId, Ver = (int)reel.RowVersion }, scope.Transaction);
        if (updated == 0) return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent reel update.", 409);

        var adjNum = SecurityHelper.GenerateCode("ADJ", 4);
        await scope.Connection.ExecuteAsync(
            @"INSERT INTO StockAdjustments (AdjustmentNumber, ComponentId, ReelId, WarehouseId, QuantityDelta, Reason, Notes, PerformedBy, CreatedAt)
              VALUES (@Num, @CompId, @ReelId, @WhId, @Delta, @Reason, @Notes, @UserId, @Now)",
            new { Num = adjNum, CompId = (long)reel.ComponentId, req.ReelId, WhId = (long)reel.WarehouseId, Delta = req.QuantityDelta, req.Reason, req.Notes, UserId = performedBy, Now = now },
            scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, Reason, Notes, PerformedBy, CreatedAt)
              VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'ADJUST', @Delta, @Before, @After, @Cost, @Cur, 'Adjustment', @Reason, @Notes, @UserId, @Now)",
            new
            {
                Num = SecurityHelper.GenerateCode("MOV", 5),
                CompId = (long)reel.ComponentId,
                req.ReelId,
                WhId = (long)reel.WarehouseId,
                LocId = (long?)reel.StorageLocationId,
                Delta = req.QuantityDelta,
                Before = curr,
                After = curr + req.QuantityDelta,
                Cost = Convert.ToDecimal(reel.UnitCost),
                Cur = (string)reel.Currency,
                req.Reason,
                req.Notes,
                UserId = performedBy,
                Now = now
            }, scope.Transaction);

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.StockAdjusted, new { AdjustmentNumber = adjNum, req.ReelId, req.QuantityDelta, req.Reason });
        return Success<object>(new { AdjustmentNumber = adjNum, QuantityAfter = curr + req.QuantityDelta }, "Stock adjusted.");
    }

    public async Task<ServiceResult<object>> ReserveStockAsync(ReserveStockRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (req.Quantity <= 0)
            return Failure<object>("INVALID_QTY", "Quantity must be positive.", 422);
        if (req.ExpiresAt.HasValue && req.ExpiresAt.Value.ToUniversalTime() <= DateTime.UtcNow)
            return Failure<object>("RESERVATION_EXPIRY", "Expiry must be in the future.", 422);
        req.ReferenceType = req.ReferenceType.Trim();
        if (req.ReferenceType.Equals("ProductionOrder", StringComparison.OrdinalIgnoreCase))
        {
            req.ReferenceType = "ProductionOrder";
            var remaining = await scope.Connection.ExecuteScalarAsync<long?>(
                @"SELECT (SELECT SUM(CONVERT(bigint, RequiredQuantity) - ConsumedQuantity) FROM ProductionItems
                            WHERE ProductionOrderId = o.Id AND ComponentId = @ComponentId)
                      - COALESCE((SELECT SUM(CONVERT(bigint, Quantity) - ConsumedQuantity - ReleasedQuantity)
                          FROM StockReservations WHERE ReferenceId = o.Id AND ReferenceType = 'ProductionOrder'
                          AND ComponentId = @ComponentId AND Status = 'Active'), 0)
                  FROM ProductionOrders o WITH (UPDLOCK)
                  WHERE o.Id = @ReferenceId AND WarehouseId = @WarehouseId AND Status NOT IN ('Cancelled','Completed')",
                new { req.ReferenceId, req.WarehouseId, req.ComponentId }, scope.Transaction);
            if (!remaining.HasValue || req.Quantity > remaining)
                return Failure<object>("RESERVATION_LIMIT", "Reservation exceeds open production demand.", 409);
        }
        var reel = req.ReelId.HasValue
            ? await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                $"SELECT r.Id, r.AvailableQuantity, r.RowVersion FROM Reels r WITH (UPDLOCK) {StockGuard.Usable} WHERE r.Id = @Id AND r.Status = 'Active' AND r.ComponentId = @ComponentId AND r.WarehouseId = @WarehouseId",
                new { Id = req.ReelId.Value, req.ComponentId, req.WarehouseId }, scope.Transaction)
            : await scope.Connection.QueryFirstOrDefaultAsync<dynamic>(
                $@"SELECT TOP (1) r.Id, r.AvailableQuantity, r.RowVersion FROM Reels r WITH (UPDLOCK) {StockGuard.Usable}
                   WHERE r.ComponentId = @CompId AND r.WarehouseId = @WhId AND r.Status = 'Active' AND r.AvailableQuantity >= @Qty
                   ORDER BY CASE WHEN r.ExpirationDate IS NULL THEN 1 ELSE 0 END, r.ExpirationDate, r.ReceivedDate, r.Id",
                new { CompId = req.ComponentId, WhId = req.WarehouseId, Qty = req.Quantity }, scope.Transaction);

        if (reel is null || (int)reel.AvailableQuantity < req.Quantity)
            return Failure<object>("INSUFFICIENT_STOCK", "Insufficient available stock on a reel to reserve.", 409);

        var now = DateTime.UtcNow;
        var updated = await scope.Connection.ExecuteAsync(
            @"UPDATE Reels SET AvailableQuantity = AvailableQuantity - @Qty, ReservedQuantity = ReservedQuantity + @Qty,
                               RowVersion = RowVersion + 1, UpdatedAt = @Now
              WHERE Id = @Id AND RowVersion = @Ver AND AvailableQuantity >= @Qty",
            new { Qty = req.Quantity, Now = now, Id = (long)reel.Id, Ver = (int)reel.RowVersion }, scope.Transaction);

        if (updated == 0) return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent reservation conflict.", 409);

        var code = SecurityHelper.GenerateCode("RES", 4);
        var resId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO StockReservations (ReservationCode, ComponentId, ReelId, WarehouseId, Quantity, ReferenceType, ReferenceId, Status, ReservedBy, ExpiresAt, CreatedAt, UpdatedAt)
              VALUES (@Code, @CompId, @ReelId, @WhId, @Qty, @RefType, @RefId, 'Active', @UserId, @Exp, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Code = code, CompId = req.ComponentId, ReelId = (long)reel.Id, WhId = req.WarehouseId, Qty = req.Quantity, RefType = req.ReferenceType, RefId = req.ReferenceId, UserId = performedBy, Exp = req.ExpiresAt?.ToUniversalTime(), Now = now },
            scope.Transaction);

        await scope.CommitAsync(ct);
        return Created<object>(new { Id = resId, ReservationCode = code, ReelId = (long)reel.Id, req.Quantity }, "Stock reserved.");
    }

    /// <summary>Returns stock held by reservations whose expiry passed.</summary>
    public async Task<int> ReleaseExpiredReservationsAsync(CancellationToken ct)
    {
        List<long> due;
        await using (var conn = await _dbFactory.OpenConnectionAsync(ct))
            due = (await conn.QueryAsync<long>(new CommandDefinition(
                "SELECT TOP (1000) Id FROM StockReservations WHERE Status = N'Active' AND ExpiresAt <= SYSUTCDATETIME() ORDER BY ExpiresAt, Id", cancellationToken: ct))).ToList();
        var released = 0;
        foreach (var id in due)
            if ((await ReleaseReservationAsync(id, ct)).Succeeded) released++;
        return released;
    }

    public async Task<ServiceResult> ReleaseReservationAsync(long reservationId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var res = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM StockReservations WITH (UPDLOCK) WHERE Id = @Id AND Status = 'Active'", new { Id = reservationId }, scope.Transaction);
        if (res is null) return Failure("NOT_FOUND", "Active reservation not found.", 404);

        int remaining = (int)res.Quantity - (int)res.ReleasedQuantity - (int)res.ConsumedQuantity;
        var now = DateTime.UtcNow;

        if (remaining <= 0 || res.ReelId is null)
            return Failure("CONCURRENCY_CONFLICT", "Invalid reservation balance.", 409);
        var released = await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET AvailableQuantity = AvailableQuantity + @Qty, ReservedQuantity = ReservedQuantity - @Qty,
                                   RowVersion = RowVersion + 1, UpdatedAt = @Now
                  WHERE Id = @Id AND ReservedQuantity >= @Qty",
                new { Qty = remaining, Now = now, Id = (long)res.ReelId }, scope.Transaction);
        if (released != 1) return Failure("CONCURRENCY_CONFLICT", "Reservation balance changed.", 409);

        await scope.Connection.ExecuteAsync(
            "UPDATE StockReservations SET Status = 'Released', ReleasedQuantity = ReleasedQuantity + @Qty, UpdatedAt = @Now WHERE Id = @Id",
            new { Qty = remaining, Now = now, Id = reservationId }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Success("Reservation released.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListMovementsAsync(MovementFilter filter, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (@Limit) m.Id, m.MovementNumber, m.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                      m.ReelId, r.ReelCode, m.WarehouseId, w.Name AS WarehouseName, m.MovementType, m.Quantity,
                      m.QuantityBefore, m.QuantityAfter, m.UnitCost, m.Currency, m.Reason, m.Notes, m.CreatedAt,
                      u.Username AS PerformedByUsername
               FROM StockMovements m
               INNER JOIN Components c ON c.Id = m.ComponentId
               INNER JOIN Warehouses w ON w.Id = m.WarehouseId
               LEFT JOIN Reels r ON r.Id = m.ReelId
               LEFT JOIN Users u ON u.Id = m.PerformedBy
               WHERE (@ComponentId IS NULL OR m.ComponentId = @ComponentId) AND (@ReelId IS NULL OR m.ReelId = @ReelId)
                 AND (@WarehouseId IS NULL OR m.WarehouseId = @WarehouseId) AND (@Type IS NULL OR m.MovementType = @Type)
                 AND (@BeforeId IS NULL OR m.Id < @BeforeId)
               ORDER BY m.Id DESC OPTION (RECOMPILE)",
            new { filter.ComponentId, filter.ReelId, filter.WarehouseId, filter.Type, filter.BeforeId, Limit = Math.Clamp(filter.Limit, 1, 500) }, cancellationToken: ct))).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListReservationsAsync(string? status, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = !string.IsNullOrWhiteSpace(status) ? "WHERE s.Status = @Status" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT TOP (1000) s.Id, s.ReservationCode, s.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                      s.ReelId, r.ReelCode, s.WarehouseId, w.Name AS WarehouseName,
                      s.Quantity, s.ReleasedQuantity, s.ConsumedQuantity, s.ReferenceType, s.ReferenceId, s.Status, s.ExpiresAt, s.CreatedAt
               FROM StockReservations s
               INNER JOIN Components c ON c.Id = s.ComponentId
               INNER JOIN Warehouses w ON w.Id = s.WarehouseId
               LEFT JOIN Reels r ON r.Id = s.ReelId
               {where}
               ORDER BY s.Id DESC", new { Status = status })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateStockCountAsync(CreateStockCountRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, null))
            return Failure<object>("INVALID_LOCATION", "Choose an active warehouse.", 422);
        var now = DateTime.UtcNow;
        var countNum = SecurityHelper.GenerateCode("CNT", 4);
        var countId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO StockCounts (CountNumber, WarehouseId, Status, Notes, CreatedBy, CreatedAt)
              VALUES (@Num, @WhId, 'Open', @Notes, @UserId, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Num = countNum, WhId = req.WarehouseId, req.Notes, UserId = performedBy, Now = now }, scope.Transaction);

        // Snapshot all active reels in the warehouse
        await scope.Connection.ExecuteAsync(
            @"INSERT INTO StockCountItems (StockCountId, ComponentId, ReelId, StorageLocationId, SystemQuantity)
              SELECT @CountId, ComponentId, Id, StorageLocationId, CurrentQuantity
              FROM Reels WHERE WarehouseId = @WhId AND Status = 'Active'",
            new { CountId = countId, WhId = req.WarehouseId }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Created<object>(new { Id = countId, CountNumber = countNum }, "Stock count created.");
    }

    /// <summary>Closes a count without touching stock, for example after stock moved while counting.</summary>
    public async Task<ServiceResult> CancelCountAsync(long id, long? user, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(
            "UPDATE StockCounts SET Status = N'Cancelled', CompletedBy = @user, CompletedAt = SYSUTCDATETIME() WHERE Id = @id AND Status = N'Open'", new { id, user }) == 1
            ? Success("Count cancelled.") : Failure("INVALID_STATE", "No open count.", 409);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> CountItemsAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(
            @"SELECT i.Id, r.ReelCode, c.ManufacturerPartNumber, l.Code AS LocationCode, i.SystemQuantity, i.CountedQuantity, i.Difference
              FROM StockCountItems i JOIN Reels r ON r.Id = i.ReelId JOIN Components c ON c.Id = i.ComponentId
              LEFT JOIN StorageLocations l ON l.Id = i.StorageLocationId WHERE i.StockCountId = @id ORDER BY i.Id",
            new { id }, cancellationToken: ct));
        return Success<IReadOnlyList<object>>(rows.ToList());
    }

    public async Task<ServiceResult> SubmitCountAsync(long id, SubmitStockCountItemsRequest req, long? user, CancellationToken ct)
    {
        if (req.Items.Any(x => x is null || x.CountedQuantity < 0) ||
            req.Items.Select(x => x.ItemId).Distinct().Count() != req.Items.Count)
            return Failure("INVALID_QTY", "Check counted quantities.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var warehouse = await scope.Connection.ExecuteScalarAsync<long?>(
            "SELECT WarehouseId FROM StockCounts WITH (UPDLOCK) WHERE Id = @id AND Status = 'Open'", new { id }, scope.Transaction);
        if (warehouse is null) return Failure("INVALID_STATE", "No open count.", 409);

        foreach (var item in req.Items)
        {
            var changed = await scope.Connection.ExecuteAsync(
                @"UPDATE StockCountItems SET CountedQuantity = @CountedQuantity,
                    Difference = @CountedQuantity - SystemQuantity, Notes = @Notes
                  WHERE StockCountId = @id AND Id = @ItemId",
                new { id, item.ItemId, item.CountedQuantity, item.Notes }, scope.Transaction);
            if (changed != 1) return Failure("NOT_FOUND", "Count item not found.", 404);
        }
        if (req.CompleteAndReconcile)
        {
            var rows = await scope.Connection.QueryAsync<(long Reel, int? Counted, int Snapshot, int Current, long Warehouse, string Status)>(
                @"SELECT i.ReelId, i.CountedQuantity, i.SystemQuantity, r.CurrentQuantity, r.WarehouseId, r.Status
                  FROM StockCountItems i JOIN Reels r WITH (UPDLOCK) ON r.Id = i.ReelId
                  WHERE i.StockCountId = @id ORDER BY r.Id", new { id }, scope.Transaction);
            foreach (var row in rows)
            {
                if (row.Counted is null) return Failure("VALIDATION_ERROR", "Count all reels first.", 422);
                if (row.Current != row.Snapshot || row.Warehouse != warehouse || row.Status != "Active")
                    return Failure("CONCURRENCY_CONFLICT", "Stock changed during count.", 409);
                if (row.Counted == row.Current) continue;
                var result = await ApplyAdjustmentAsync(scope, new StockAdjustRequest
                {
                    ReelId = row.Reel, QuantityDelta = row.Counted.Value - row.Current, Reason = $"Stock count {id}"
                }, user);
                if (!result.Succeeded)
                    return Failure(result.Code ?? "CONFLICT", "Count adjustment rejected.", result.StatusCode);
            }
            await scope.Connection.ExecuteAsync(
                "UPDATE StockCounts SET Status = 'Completed', CompletedBy = @user, CompletedAt = SYSUTCDATETIME() WHERE Id = @id",
                new { id, user }, scope.Transaction);
        }
        await scope.CommitAsync(ct);
        return Success("Count saved.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListStockCountsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT sc.Id, sc.CountNumber, sc.WarehouseId, w.Name AS WarehouseName, sc.Status, sc.Notes, sc.CreatedAt, sc.CompletedAt,
                     (SELECT COUNT(1) FROM StockCountItems i WHERE i.StockCountId = sc.Id) AS ItemCount
              FROM StockCounts sc INNER JOIN Warehouses w ON w.Id = sc.WarehouseId ORDER BY sc.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
