using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Reels;

public sealed class ReelService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public ReelService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<PagedResponse<ReelDto>>> ListAsync(ReelFilterRequest filter, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = new List<string> { "1 = 1" };
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            where.Add("(r.ReelCode LIKE @Q OR r.Barcode LIKE @Q OR r.LotNumber LIKE @Q OR c.ManufacturerPartNumber LIKE @Q OR c.Name LIKE @Q)");
            p.Add("Q", $"%{filter.Search.Trim()}%");
        }
        if (filter.ComponentId.HasValue) { where.Add("r.ComponentId = @ComponentId"); p.Add("ComponentId", filter.ComponentId.Value); }
        if (filter.WarehouseId.HasValue) { where.Add("r.WarehouseId = @WarehouseId"); p.Add("WarehouseId", filter.WarehouseId.Value); }
        if (filter.StorageLocationId.HasValue) { where.Add("r.StorageLocationId = @StorageLocationId"); p.Add("StorageLocationId", filter.StorageLocationId.Value); }
        if (!string.IsNullOrWhiteSpace(filter.Status)) { where.Add("r.Status = @Status"); p.Add("Status", filter.Status); }
        else { where.Add("r.Status != 'Archived'"); }
        if (!string.IsNullOrWhiteSpace(filter.StockForm)) { where.Add("r.StockForm = @StockForm"); p.Add("StockForm", filter.StockForm); }
        if (filter.ExpiringOnly == true) { where.Add("r.ExpirationDate IS NOT NULL AND r.ExpirationDate <= @ExpHorizon AND r.CurrentQuantity > 0"); p.Add("ExpHorizon", DateTime.UtcNow.AddDays(30)); }
        if (filter.QuarantineOnly == true) { where.Add("(r.Status = 'Quarantine' OR r.QuarantineQuantity > 0)"); }

        var whereSql = string.Join(" AND ", where);
        var total = await conn.ExecuteScalarAsync<long>(
            $"SELECT COUNT(1) FROM Reels r INNER JOIN Components c ON c.Id = r.ComponentId WHERE {whereSql}", p);

        p.Add("Limit", filter.PageSize);
        p.Add("Offset", filter.Offset);

        var items = (await conn.QueryAsync<ReelDto>(
            $@"SELECT
                 r.Id, r.ReelCode, r.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS ComponentMpn, c.Sku AS ComponentSku,
                 r.ParentReelId, r.StockForm, r.Barcode, r.QrCode, r.LotNumber, r.BatchNumber, r.DateCode, r.SerialNumber,
                 r.InitialQuantity, r.CurrentQuantity, r.AvailableQuantity, r.ReservedQuantity, r.DamagedQuantity, r.QuarantineQuantity,
                 r.UnitCost, r.Currency, r.WarehouseId, w.Name AS WarehouseName, r.StorageLocationId, l.Code AS LocationCode,
                 r.ReceivedDate, r.ManufacturingDate, r.ExpirationDate, r.MslLevel, r.OpenedDate, r.MoistureExposureHours,
                 r.Status, r.IsLegacyInventory, r.Notes, r.RowVersion, r.UpdatedAt
               FROM Reels r
               INNER JOIN Components c ON c.Id = r.ComponentId
               INNER JOIN Warehouses w ON w.Id = r.WarehouseId
               LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
               WHERE {whereSql}
               ORDER BY r.UpdatedAt DESC
               OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY", p)).ToList();

        return Success(PagedResponse<ReelDto>.Create(items, filter.Page, filter.PageSize, total));
    }

    public async Task<ServiceResult<ReelDto>> GetByIdAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var reel = await conn.QuerySingleOrDefaultAsync<ReelDto>(
            @"SELECT
                r.Id, r.ReelCode, r.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS ComponentMpn, c.Sku AS ComponentSku,
                r.ParentReelId, r.StockForm, r.Barcode, r.QrCode, r.LotNumber, r.BatchNumber, r.DateCode, r.SerialNumber,
                r.InitialQuantity, r.CurrentQuantity, r.AvailableQuantity, r.ReservedQuantity, r.DamagedQuantity, r.QuarantineQuantity,
                r.UnitCost, r.Currency, r.WarehouseId, w.Name AS WarehouseName, r.StorageLocationId, l.Code AS LocationCode,
                r.ReceivedDate, r.ManufacturingDate, r.ExpirationDate, r.MslLevel, r.OpenedDate, r.MoistureExposureHours,
                r.Status, r.IsLegacyInventory, r.Notes, r.RowVersion, r.UpdatedAt
              FROM Reels r
              INNER JOIN Components c ON c.Id = r.ComponentId
              INNER JOIN Warehouses w ON w.Id = r.WarehouseId
              LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE r.Id = @Id", new { Id = id });

        return reel is null ? Failure<ReelDto>("NOT_FOUND", "Reel not found.", 404) : Success(reel);
    }

    public async Task<ServiceResult<ReelDto>> CreateAsync(CreateReelRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var reelCode = string.IsNullOrWhiteSpace(req.ReelCode) ? SecurityHelper.GenerateCode("RL", 4) : req.ReelCode.Trim();
        var barcode = string.IsNullOrWhiteSpace(req.Barcode) ? reelCode : req.Barcode.Trim();

        var reelId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Reels (
                ReelCode, ComponentId, StockForm, Barcode, QrCode, ManufacturerId, SupplierId, PurchaseOrderId,
                LotNumber, BatchNumber, DateCode, SerialNumber,
                InitialQuantity, CurrentQuantity, AvailableQuantity, ReservedQuantity, DamagedQuantity, QuarantineQuantity,
                UnitCost, Currency, WarehouseId, StorageLocationId, ReceivedDate, ManufacturingDate, ExpirationDate,
                MslLevel, Status, Notes, RowVersion, CreatedAt, UpdatedAt)
              VALUES (
                @ReelCode, @ComponentId, @StockForm, @Barcode, @QrCode, @ManufacturerId, @SupplierId, @PurchaseOrderId,
                @LotNumber, @BatchNumber, @DateCode, @SerialNumber,
                @Qty, @Qty, @Qty, 0, 0, 0,
                @UnitCost, @Currency, @WarehouseId, @StorageLocationId, @Now, @ManufacturingDate, @ExpirationDate,
                @MslLevel, 'Active', @Notes, 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new
            {
                ReelCode = reelCode,
                req.ComponentId,
                req.StockForm,
                Barcode = barcode,
                QrCode = reelCode,
                req.ManufacturerId,
                req.SupplierId,
                req.PurchaseOrderId,
                req.LotNumber,
                req.BatchNumber,
                req.DateCode,
                req.SerialNumber,
                Qty = req.InitialQuantity,
                req.UnitCost,
                Currency = req.Currency.ToUpperInvariant(),
                req.WarehouseId,
                req.StorageLocationId,
                req.ManufacturingDate,
                req.ExpirationDate,
                req.MslLevel,
                req.Notes,
                Now = now
            }, scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, ToLocationId, PerformedBy, Notes, CreatedAt)
              VALUES (@ReelId, 'CREATED', @Qty, 0, @Qty, @LocId, @UserId, @Notes, @Now)",
            new { ReelId = reelId, Qty = req.InitialQuantity, LocId = req.StorageLocationId, UserId = performedBy, req.Notes, Now = now },
            scope.Transaction);

        if (req.InitialQuantity > 0)
        {
            await scope.Connection.ExecuteAsync(
                @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, Reason, Notes, PerformedBy, CreatedAt)
                  VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'IN', @Qty, 0, @Qty, @Cost, @Cur, 'Reel', @ReelId, 'Initial Reel Receipt', @Notes, @UserId, @Now)",
                new
                {
                    Num = SecurityHelper.GenerateCode("MOV", 5),
                    CompId = req.ComponentId,
                    ReelId = reelId,
                    WhId = req.WarehouseId,
                    LocId = req.StorageLocationId,
                    Qty = req.InitialQuantity,
                    Cost = req.UnitCost,
                    Cur = req.Currency.ToUpperInvariant(),
                    req.Notes,
                    UserId = performedBy,
                    Now = now
                }, scope.Transaction);
        }

        await scope.CommitAsync(ct);
        var created = await GetByIdAsync(reelId, ct);
        return created.Succeeded ? Created(created.Data!, "Reel created.") : created;
    }

    public async Task<ServiceResult<ReelDto>> SplitAsync(long parentReelId, SplitReelRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var parent = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM Reels WHERE Id = @Id", new { Id = parentReelId }, scope.Transaction);

        if (parent is null)
            return Failure<ReelDto>("NOT_FOUND", "Parent reel not found.", 404);

        int available = (int)parent.AvailableQuantity;
        int current = (int)parent.CurrentQuantity;
        int rowVersion = (int)parent.RowVersion;

        if (req.SplitQuantity <= 0 || req.SplitQuantity >= available)
            return Failure<ReelDto>("INVALID_SPLIT_QUANTITY", $"Split quantity must be between 1 and {Math.Max(0, available - 1)} (available stock).", 422);

        var now = DateTime.UtcNow;
        var updated = await scope.Connection.ExecuteAsync(
            @"UPDATE Reels
              SET CurrentQuantity = CurrentQuantity - @Qty,
                  AvailableQuantity = AvailableQuantity - @Qty,
                  RowVersion = RowVersion + 1,
                  UpdatedAt = @Now
              WHERE Id = @Id AND RowVersion = @Ver AND AvailableQuantity >= @Qty",
            new { Qty = req.SplitQuantity, Now = now, Id = parentReelId, Ver = rowVersion }, scope.Transaction);

        if (updated == 0)
            return Failure<ReelDto>("CONCURRENCY_CONFLICT", "Reel was modified concurrently. Please retry.", 409);

        var childCode = SecurityHelper.GenerateCode("RL", 4);
        var targetWh = req.TargetWarehouseId ?? (long)parent.WarehouseId;
        var targetLoc = req.TargetLocationId ?? (long?)parent.StorageLocationId;
        var stockForm = string.IsNullOrWhiteSpace(req.NewStockForm) ? (string)parent.StockForm : req.NewStockForm.Trim();

        var childId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Reels (
                ReelCode, ComponentId, ParentReelId, ReelLotId, StockForm, Barcode, QrCode, ManufacturerId, SupplierId, PurchaseOrderId,
                LotNumber, BatchNumber, DateCode, InitialQuantity, CurrentQuantity, AvailableQuantity, ReservedQuantity, DamagedQuantity, QuarantineQuantity,
                UnitCost, Currency, WarehouseId, StorageLocationId, ReceivedDate, ManufacturingDate, ExpirationDate,
                MslLevel, OpenedDate, MoistureExposureHours, Status, Notes, RowVersion, CreatedAt, UpdatedAt)
              VALUES (
                @ReelCode, @ComponentId, @ParentReelId, @ReelLotId, @StockForm, @Barcode, @QrCode, @ManufacturerId, @SupplierId, @PurchaseOrderId,
                @LotNumber, @BatchNumber, @DateCode, @Qty, @Qty, @Qty, 0, 0, 0,
                @UnitCost, @Currency, @WarehouseId, @StorageLocationId, @ReceivedDate, @ManufacturingDate, @ExpirationDate,
                @MslLevel, @OpenedDate, @MoistureExposureHours, 'Active', @Notes, 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new
            {
                ReelCode = childCode,
                ComponentId = (long)parent.ComponentId,
                ParentReelId = parentReelId,
                ReelLotId = (long?)parent.ReelLotId,
                StockForm = stockForm,
                Barcode = childCode,
                QrCode = childCode,
                ManufacturerId = (long?)parent.ManufacturerId,
                SupplierId = (long?)parent.SupplierId,
                PurchaseOrderId = (long?)parent.PurchaseOrderId,
                LotNumber = (string?)parent.LotNumber,
                BatchNumber = (string?)parent.BatchNumber,
                DateCode = (string?)parent.DateCode,
                Qty = req.SplitQuantity,
                UnitCost = Convert.ToDecimal(parent.UnitCost),
                Currency = (string)parent.Currency,
                WarehouseId = targetWh,
                StorageLocationId = targetLoc,
                ReceivedDate = parent.ReceivedDate,
                ManufacturingDate = parent.ManufacturingDate,
                ExpirationDate = parent.ExpirationDate,
                MslLevel = (string?)parent.MslLevel,
                OpenedDate = parent.OpenedDate,
                MoistureExposureHours = Convert.ToDecimal(parent.MoistureExposureHours),
                Notes = req.Notes ?? $"Split from {parent.ReelCode}",
                Now = now
            }, scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelSplits (ParentReelId, ChildReelId, SplitQuantity, PerformedBy, Notes, CreatedAt)
              VALUES (@ParentId, @ChildId, @Qty, @UserId, @Notes, @Now)",
            new { ParentId = parentReelId, ChildId = childId, Qty = req.SplitQuantity, UserId = performedBy, req.Notes, Now = now },
            scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, ReferenceType, ReferenceId, PerformedBy, Notes, CreatedAt)
              VALUES (@ReelId, 'SPLIT_OUT', @NegQty, @Before, @After, 'Reel', @ChildId, @UserId, @Notes, @Now)",
            new { ReelId = parentReelId, NegQty = -req.SplitQuantity, Before = current, After = current - req.SplitQuantity, ChildId = childId, UserId = performedBy, req.Notes, Now = now },
            scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, ReferenceType, ReferenceId, PerformedBy, Notes, CreatedAt)
              VALUES (@ReelId, 'SPLIT_IN', @Qty, 0, @Qty, 'Reel', @ParentId, @UserId, @Notes, @Now)",
            new { ReelId = childId, Qty = req.SplitQuantity, ParentId = parentReelId, UserId = performedBy, req.Notes, Now = now },
            scope.Transaction);

        await scope.CommitAsync(ct);
        var child = await GetByIdAsync(childId, ct);
        return child.Succeeded ? Created(child.Data!, "Reel split completed.") : child;
    }

    public async Task<ServiceResult<ReelDto>> TransferAsync(long reelId, TransferReelRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, RowVersion FROM Reels WHERE Id = @Id",
            new { Id = reelId }, scope.Transaction);

        if (reel is null) return Failure<ReelDto>("NOT_FOUND", "Reel not found.", 404);

        var now = DateTime.UtcNow;
        var updated = await scope.Connection.ExecuteAsync(
            @"UPDATE Reels SET WarehouseId = @WhId, StorageLocationId = @LocId, RowVersion = RowVersion + 1, UpdatedAt = @Now
              WHERE Id = @Id AND RowVersion = @Ver",
            new { WhId = req.TargetWarehouseId, LocId = req.TargetLocationId, Now = now, Id = reelId, Ver = (int)reel.RowVersion },
            scope.Transaction);

        if (updated == 0) return Failure<ReelDto>("CONCURRENCY_CONFLICT", "Reel modified concurrently.", 409);

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, FromLocationId, ToLocationId, PerformedBy, Notes, CreatedAt)
              VALUES (@ReelId, 'TRANSFER', 0, @Qty, @Qty, @FromLoc, @ToLoc, @UserId, @Notes, @Now)",
            new
            {
                ReelId = reelId,
                Qty = (int)reel.CurrentQuantity,
                FromLoc = (long?)reel.StorageLocationId,
                ToLoc = req.TargetLocationId,
                UserId = performedBy,
                req.Notes,
                Now = now
            }, scope.Transaction);

        await scope.CommitAsync(ct);
        return await GetByIdAsync(reelId, ct);
    }

    public async Task<ServiceResult> ChangeStatusAsync(long reelId, string newStatus, string? notes, long? performedBy, CancellationToken ct)
    {
        var allowed = new[] { "Active", "Quarantine", "Depleted", "Scrapped", "Archived" };
        if (!allowed.Contains(newStatus, StringComparer.OrdinalIgnoreCase))
            return Failure("INVALID_STATUS", $"Status must be one of: {string.Join(", ", allowed)}", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, CurrentQuantity, AvailableQuantity, QuarantineQuantity FROM Reels WHERE Id = @Id",
            new { Id = reelId }, scope.Transaction);
        if (reel is null) return Failure("NOT_FOUND", "Reel not found.", 404);

        var now = DateTime.UtcNow;
        if (string.Equals(newStatus, "Quarantine", StringComparison.OrdinalIgnoreCase))
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET Status = 'Quarantine', QuarantineQuantity = QuarantineQuantity + AvailableQuantity, AvailableQuantity = 0, RowVersion = RowVersion + 1, UpdatedAt = @Now WHERE Id = @Id",
                new { Now = now, Id = reelId }, scope.Transaction);
        }
        else if (string.Equals(newStatus, "Active", StringComparison.OrdinalIgnoreCase))
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET Status = 'Active', AvailableQuantity = AvailableQuantity + QuarantineQuantity, QuarantineQuantity = 0, RowVersion = RowVersion + 1, UpdatedAt = @Now WHERE Id = @Id",
                new { Now = now, Id = reelId }, scope.Transaction);
        }
        else
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Reels SET Status = @Status, RowVersion = RowVersion + 1, UpdatedAt = @Now WHERE Id = @Id",
                new { Status = newStatus, Now = now, Id = reelId }, scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, PerformedBy, Notes, CreatedAt)
              VALUES (@ReelId, @Evt, 0, @Qty, @Qty, @UserId, @Notes, @Now)",
            new { ReelId = reelId, Evt = $"STATUS_{newStatus.ToUpperInvariant()}", Qty = (int)reel.CurrentQuantity, UserId = performedBy, Notes = notes, Now = now },
            scope.Transaction);

        await scope.CommitAsync(ct);
        return Success($"Reel status changed to {newStatus}.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> GetHistoryAsync(long reelId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT h.Id, h.EventType, h.QuantityDelta, h.QuantityBefore, h.QuantityAfter,
                     h.FromLocationId, h.ToLocationId, h.ReferenceType, h.ReferenceId, h.Notes, h.CreatedAt,
                     u.Username AS PerformedByUsername
              FROM ReelHistory h
              LEFT JOIN Users u ON u.Id = h.PerformedBy
              WHERE h.ReelId = @ReelId
              ORDER BY h.CreatedAt DESC", new { ReelId = reelId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
