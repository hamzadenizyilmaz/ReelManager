using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Inventory;

public sealed class InventoryService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public InventoryService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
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

    public async Task<ServiceResult<long>> CreateWarehouseAsync(SaveWarehouseRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Warehouses (Code, Name, Description, Address, IsDefault, IsActive, CreatedAt, UpdatedAt)
              VALUES (@Code, @Name, @Description, @Address, @IsDefault, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.Description, req.Address, IsDefault = req.IsDefault ? 1 : 0, IsActive = req.IsActive ? 1 : 0, Now = now });
        return Created(id, "Warehouse created.");
    }

    public async Task<ServiceResult<IReadOnlyList<StorageLocationDto>>> ListLocationsAsync(long? warehouseId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = warehouseId.HasValue ? "WHERE l.WarehouseId = @WhId" : string.Empty;
        var list = (await conn.QueryAsync<StorageLocationDto>(
            $@"SELECT l.Id, l.WarehouseId, w.Name AS WarehouseName, l.ParentId, l.Code, l.Name, l.LocationType, l.QrCode, l.Description, l.IsActive
               FROM StorageLocations l
               INNER JOIN Warehouses w ON w.Id = l.WarehouseId
               {where}
               ORDER BY w.Name, l.Code", new { WhId = warehouseId })).ToList();
        return Success<IReadOnlyList<StorageLocationDto>>(list);
    }

    public async Task<ServiceResult<long>> CreateLocationAsync(SaveLocationRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var code = req.Code.Trim().ToUpperInvariant();
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO StorageLocations (WarehouseId, ParentId, Code, Name, LocationType, QrCode, Description, IsActive, CreatedAt, UpdatedAt)
              VALUES (@WarehouseId, @ParentId, @Code, @Name, @LocationType, @QrCode, @Description, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { req.WarehouseId, req.ParentId, Code = code, Name = req.Name.Trim(), req.LocationType, QrCode = code, req.Description, IsActive = req.IsActive ? 1 : 0, Now = now });
        return Created(id, "Storage location created.");
    }

    // Inventory Summary & Movements
    public async Task<ServiceResult<IReadOnlyList<object>>> GetInventorySummaryAsync(long? warehouseId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var whFilter = warehouseId.HasValue ? "AND r.WarehouseId = @WhId" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT c.Id AS ComponentId, c.Sku, c.ManufacturerPartNumber, c.Name, c.MinimumStock, c.UnitCost, c.Currency,
                      COALESCE(SUM(r.CurrentQuantity), 0) AS TotalQuantity,
                      COALESCE(SUM(r.AvailableQuantity), 0) AS AvailableQuantity,
                      COALESCE(SUM(r.ReservedQuantity), 0) AS ReservedQuantity,
                      COALESCE(SUM(r.QuarantineQuantity), 0) AS QuarantineQuantity,
                      COUNT(r.Id) AS ReelCount
               FROM Components c
               LEFT JOIN Reels r ON r.ComponentId = c.Id AND r.Status != 'Archived' {whFilter}
               WHERE c.Status != 'Archived'
               GROUP BY c.Id, c.Sku, c.ManufacturerPartNumber, c.Name, c.MinimumStock, c.UnitCost, c.Currency
               ORDER BY c.Name", new { WhId = warehouseId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> StockInAsync(StockOperationRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            var existing = await scope.Connection.QuerySingleOrDefaultAsync<long?>(
                "SELECT Id FROM StockMovements WHERE IdempotencyKey = @Key", new { Key = req.IdempotencyKey }, scope.Transaction);
            if (existing.HasValue)
                return Success<object>(new { MovementId = existing.Value, Deduplicated = true }, "Idempotent stock-in already applied.");
        }

        var now = DateTime.UtcNow;
        long reelId;
        int beforeQty = 0;

        if (req.ReelId.HasValue)
        {
            var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                "SELECT Id, CurrentQuantity, RowVersion FROM Reels WHERE Id = @Id", new { Id = req.ReelId.Value }, scope.Transaction);
            if (reel is null) return Failure<object>("NOT_FOUND", "Target reel not found.", 404);
            beforeQty = (int)reel.CurrentQuantity;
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
                                     ReceivedDate, Status, Notes, RowVersion, CreatedAt, UpdatedAt)
                  VALUES (@Code, @CompId, 'Reel', @Code, @Code, @Qty, @Qty, @Qty, 0, 0, 0, @Cost, @Cur, @WhId, @LocId, @Now, 'Active', @Notes, 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new
                {
                    Code = reelCode,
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
            @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, IdempotencyKey, Reason, Notes, PerformedBy, CreatedAt)
              VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'IN', @Qty, @Before, @After, @Cost, @Cur, @RefType, @RefId, @Key, @Reason, @Notes, @UserId, @Now)",
            new
            {
                Num = movNumber,
                CompId = req.ComponentId,
                ReelId = reelId,
                WhId = req.WarehouseId,
                LocId = req.StorageLocationId,
                Qty = req.Quantity,
                Before = beforeQty,
                After = beforeQty + req.Quantity,
                Cost = req.UnitCost ?? 0m,
                Cur = (req.Currency ?? "USD").ToUpperInvariant(),
                RefType = req.ReferenceType ?? "Manual",
                RefId = req.ReferenceId,
                Key = req.IdempotencyKey,
                Reason = req.Reason ?? "Stock In",
                req.Notes,
                UserId = performedBy,
                Now = now
            }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Created<object>(new { MovementNumber = movNumber, ReelId = reelId, QuantityAfter = beforeQty + req.Quantity }, "Stock added.");
    }

    public async Task<ServiceResult<object>> StockOutAsync(StockOperationRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            var existing = await scope.Connection.QuerySingleOrDefaultAsync<long?>(
                "SELECT Id FROM StockMovements WHERE IdempotencyKey = @Key", new { Key = req.IdempotencyKey }, scope.Transaction);
            if (existing.HasValue)
                return Success<object>(new { MovementId = existing.Value, Deduplicated = true }, "Idempotent stock-out already applied.");
        }

        // Select candidate reels (explicit reel or FIFO/FEFO across warehouse)
        var orderClause = string.Equals(req.Strategy, "FIFO", StringComparison.OrdinalIgnoreCase)
            ? "ORDER BY ReceivedDate ASC, Id ASC"
            : "ORDER BY CASE WHEN ExpirationDate IS NULL THEN 1 ELSE 0 END, ExpirationDate ASC, ReceivedDate ASC";

        var candidates = req.ReelId.HasValue
            ? (await scope.Connection.QueryAsync<dynamic>(
                "SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, AvailableQuantity, UnitCost, Currency, RowVersion FROM Reels WHERE Id = @Id AND Status = 'Active'",
                new { Id = req.ReelId.Value }, scope.Transaction)).ToList()
            : (await scope.Connection.QueryAsync<dynamic>(
                $@"SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, AvailableQuantity, UnitCost, Currency, RowVersion
                   FROM Reels WHERE ComponentId = @CompId AND WarehouseId = @WhId AND Status = 'Active' AND AvailableQuantity > 0 {orderClause}",
                new { CompId = req.ComponentId, WhId = req.WarehouseId }, scope.Transaction)).ToList();

        var totalAvailable = candidates.Sum(r => (int)r.AvailableQuantity);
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
                @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, IdempotencyKey, Reason, Notes, PerformedBy, CreatedAt)
                  VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'OUT', @NegTake, @Before, @After, @Cost, @Cur, @RefType, @RefId, @Key, @Reason, @Notes, @UserId, @Now)",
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
                    Key = movements.Count == 1 ? req.IdempotencyKey : null,
                    Reason = req.Reason ?? "Stock Out",
                    req.Notes,
                    UserId = performedBy,
                    Now = now
                }, scope.Transaction);

            remaining -= take;
        }

        await scope.CommitAsync(ct);
        return Success<object>(new { Movements = movements, QuantityDeducted = req.Quantity }, "Stock deducted.");
    }

    public async Task<ServiceResult<object>> AdjustStockAsync(StockAdjustRequest req, long? performedBy, CancellationToken ct)
    {
        if (req.QuantityDelta == 0) return Failure<object>("INVALID_DELTA", "Quantity delta cannot be zero.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, AvailableQuantity, UnitCost, Currency, RowVersion FROM Reels WHERE Id = @Id",
            new { Id = req.ReelId }, scope.Transaction);
        if (reel is null) return Failure<object>("NOT_FOUND", "Reel not found.", 404);

        int curr = (int)reel.CurrentQuantity;
        int avail = (int)reel.AvailableQuantity;
        if (curr + req.QuantityDelta < 0 || avail + req.QuantityDelta < 0)
            return Failure<object>("NEGATIVE_STOCK", "Adjustment would result in negative stock.", 409);

        var now = DateTime.UtcNow;
        var updated = await scope.Connection.ExecuteAsync(
            @"UPDATE Reels SET CurrentQuantity = CurrentQuantity + @Delta, AvailableQuantity = AvailableQuantity + @Delta,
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

        await scope.CommitAsync(ct);
        return Success<object>(new { AdjustmentNumber = adjNum, QuantityAfter = curr + req.QuantityDelta }, "Stock adjusted.");
    }

    public async Task<ServiceResult<object>> ReserveStockAsync(ReserveStockRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = req.ReelId.HasValue
            ? await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                "SELECT Id, ComponentId, WarehouseId, CurrentQuantity, AvailableQuantity, RowVersion FROM Reels WHERE Id = @Id AND Status = 'Active'",
                new { Id = req.ReelId.Value }, scope.Transaction)
            : await scope.Connection.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT Id, ComponentId, WarehouseId, CurrentQuantity, AvailableQuantity, RowVersion FROM Reels WHERE ComponentId = @CompId AND WarehouseId = @WhId AND Status = 'Active' AND AvailableQuantity >= @Qty ORDER BY ReceivedDate ASC",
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
            new { Code = code, CompId = req.ComponentId, ReelId = (long)reel.Id, WhId = req.WarehouseId, Qty = req.Quantity, RefType = req.ReferenceType, RefId = req.ReferenceId, UserId = performedBy, Exp = req.ExpiresAt, Now = now },
            scope.Transaction);

        await scope.CommitAsync(ct);
        return Created<object>(new { Id = resId, ReservationCode = code, ReelId = (long)reel.Id, req.Quantity }, "Stock reserved.");
    }

    public async Task<ServiceResult> ReleaseReservationAsync(long reservationId, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var res = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM StockReservations WHERE Id = @Id AND Status = 'Active'", new { Id = reservationId }, scope.Transaction);
        if (res is null) return Failure("NOT_FOUND", "Active reservation not found.", 404);

        int remaining = (int)res.Quantity - (int)res.ReleasedQuantity - (int)res.ConsumedQuantity;
        var now = DateTime.UtcNow;

        if (remaining > 0 && res.ReelId is not null)
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET AvailableQuantity = AvailableQuantity + @Qty, ReservedQuantity = ReservedQuantity - @Qty,
                                   RowVersion = RowVersion + 1, UpdatedAt = @Now
                  WHERE Id = @Id AND ReservedQuantity >= @Qty",
                new { Qty = remaining, Now = now, Id = (long)res.ReelId }, scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            "UPDATE StockReservations SET Status = 'Released', ReleasedQuantity = ReleasedQuantity + @Qty, UpdatedAt = @Now WHERE Id = @Id",
            new { Qty = remaining, Now = now, Id = reservationId }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Success("Reservation released.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListMovementsAsync(long? componentId, int limit, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = componentId.HasValue ? "WHERE m.ComponentId = @CompId" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT TOP (@Limit) m.Id, m.MovementNumber, m.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                      m.ReelId, r.ReelCode, m.WarehouseId, w.Name AS WarehouseName, m.MovementType, m.Quantity,
                      m.QuantityBefore, m.QuantityAfter, m.UnitCost, m.Currency, m.Reason, m.Notes, m.CreatedAt,
                      u.Username AS PerformedByUsername
               FROM StockMovements m
               INNER JOIN Components c ON c.Id = m.ComponentId
               INNER JOIN Warehouses w ON w.Id = m.WarehouseId
               LEFT JOIN Reels r ON r.Id = m.ReelId
               LEFT JOIN Users u ON u.Id = m.PerformedBy
               {where}
               ORDER BY m.CreatedAt DESC", new { CompId = componentId, Limit = Math.Clamp(limit, 1, 500) })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListReservationsAsync(string? status, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = !string.IsNullOrWhiteSpace(status) ? "WHERE s.Status = @Status" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT s.Id, s.ReservationCode, s.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                      s.ReelId, r.ReelCode, s.WarehouseId, w.Name AS WarehouseName,
                      s.Quantity, s.ReleasedQuantity, s.ConsumedQuantity, s.ReferenceType, s.ReferenceId, s.Status, s.CreatedAt
               FROM StockReservations s
               INNER JOIN Components c ON c.Id = s.ComponentId
               INNER JOIN Warehouses w ON w.Id = s.WarehouseId
               LEFT JOIN Reels r ON r.Id = s.ReelId
               {where}
               ORDER BY s.CreatedAt DESC", new { Status = status })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateStockCountAsync(CreateStockCountRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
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
