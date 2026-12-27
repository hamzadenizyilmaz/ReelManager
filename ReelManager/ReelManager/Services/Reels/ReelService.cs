using ReelManager.Contracts.Database;
using ReelManager.DTOs;

using ReelManager.Services.Inventory;
using ReelManager.Services.Webhooks;

namespace ReelManager.Services.Reels;

public sealed class ReelService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;
    private readonly IOptionsMonitor<InventoryOptions> _options;

    // J-STD-020 moisture sensitivity levels. The floor life of each level is defined in vw_ReelUsability.
    private static readonly string[] MslLevels = ["1", "2", "2a", "3", "4", "5", "5a", "6"];

    /// <summary>Accepts "3", "MSL3" or "msl 3" and stores "MSL 3".</summary>
    internal static bool TryNormalizeMsl(string? input, out string? level)
    {
        level = null;
        if (string.IsNullOrWhiteSpace(input)) return true;
        var text = input.Replace(" ", "").ToLowerInvariant();
        if (text.StartsWith("msl", StringComparison.Ordinal)) text = text[3..];
        if (!MslLevels.Contains(text)) return false;
        level = "MSL " + text;
        return true;
    }

    public ReelService(IDbConnectionFactory dbFactory, ITransactionManager txManager, IOptionsMonitor<InventoryOptions> options)
    {
        _options = options;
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
            where.Add($@"r.Id IN (SELECT x.Id FROM Reels x WHERE {SqlText.Matches("x", "@Q")}
                         UNION ALL SELECT x.Id FROM Reels x INNER JOIN Components c ON c.Id = x.ComponentId WHERE {SqlText.Matches("c", "@Q")})");
            p.Add("Q", SqlText.Contains(filter.Search));
        }
        if (filter.ComponentId.HasValue) { where.Add("r.ComponentId = @ComponentId"); p.Add("ComponentId", filter.ComponentId.Value); }
        if (filter.WarehouseId.HasValue) { where.Add("r.WarehouseId = @WarehouseId"); p.Add("WarehouseId", filter.WarehouseId.Value); }
        if (filter.StorageLocationId.HasValue) { where.Add("r.StorageLocationId = @StorageLocationId"); p.Add("StorageLocationId", filter.StorageLocationId.Value); }
        if (!string.IsNullOrWhiteSpace(filter.Status)) { where.Add("r.Status = @Status"); p.Add("Status", filter.Status); }
        else { where.Add("r.Status != 'Archived'"); }
        if (!string.IsNullOrWhiteSpace(filter.StockForm)) { where.Add("r.StockForm = @StockForm"); p.Add("StockForm", filter.StockForm); }
        if (filter.ExpiringOnly == true) { where.Add("r.ExpirationDate <= @ExpHorizon AND r.CurrentQuantity > 0"); p.Add("ExpHorizon", DateTime.UtcNow.Date.AddDays(Math.Clamp(_options.CurrentValue.ExpirationWarningDays, 1, 365))); }
        if (filter.QuarantineOnly == true) { where.Add("(r.Status = 'Quarantine' OR r.QuarantineQuantity > 0)"); }

        if (filter.MoistureOnly == true) { where.Add("r.CurrentQuantity > 0 AND u.FloorLifeHours IS NOT NULL AND u.ExposureHours > 0 AND u.ExposureHours >= u.FloorLifeHours * 0.8"); }

        var whereSql = string.Join(" AND ", where);
        var usability = filter.MoistureOnly == true ? "INNER JOIN vw_ReelUsability u ON u.ReelId = r.Id" : string.Empty;
        // A text search or the moisture rule reads every row, so the matching ids are collected once for the count and the page.
        var narrowed = filter.MoistureOnly == true || !string.IsNullOrWhiteSpace(filter.Search);
        p.Add("Limit", filter.PageSize);
        p.Add("Offset", filter.Offset);

        await using var result = await conn.QueryMultipleAsync(new CommandDefinition(
            $@"{(narrowed ? $@"SELECT r.Id INTO #hits FROM Reels r {usability} WHERE {whereSql};
               SELECT COUNT_BIG(*) FROM #hits;" : $"SELECT COUNT_BIG(*) FROM Reels r WHERE {whereSql};")}
               WITH PageIds AS (
                 SELECT r.Id FROM Reels r {(narrowed ? "INNER JOIN #hits h ON h.Id = r.Id" : $"WHERE {whereSql}")}
                 ORDER BY r.UpdatedAt DESC, r.Id DESC OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY
               )
               SELECT
                 r.Id, r.ReelCode, r.ComponentId, c.Name AS ComponentName, c.ManufacturerPartNumber AS ComponentMpn, c.Sku AS ComponentSku,
                 r.ParentReelId, r.StockForm, r.Barcode, r.QrCode, r.LotNumber, r.BatchNumber, r.DateCode, r.SerialNumber,
                 r.InitialQuantity, r.CurrentQuantity, r.AvailableQuantity, r.ReservedQuantity, r.DamagedQuantity, r.QuarantineQuantity,
                 r.UnitCost, r.Currency, r.WarehouseId, w.Name AS WarehouseName, r.StorageLocationId, l.Code AS LocationCode,
                 r.ReceivedDate, r.ManufacturingDate, r.ExpirationDate, r.MslLevel, r.OpenedDate, r.MoistureExposureHours,
                 u.FloorLifeHours, u.ExposureHours, u.IsExpired, u.IsFloorLifeExceeded,
                 r.Status, r.IsLegacyInventory, r.Notes, r.RowVersion, r.UpdatedAt
               FROM PageIds page
               INNER JOIN Reels r ON r.Id = page.Id
               INNER JOIN Components c ON c.Id = r.ComponentId
               INNER JOIN Warehouses w ON w.Id = r.WarehouseId
               INNER JOIN vw_ReelUsability u ON u.ReelId = r.Id
               LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
               ORDER BY r.UpdatedAt DESC, r.Id DESC", p, cancellationToken: ct));
        var total = await result.ReadSingleAsync<long>();
        var items = (await result.ReadAsync<ReelDto>()).ToList();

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
                u.FloorLifeHours, u.ExposureHours, u.IsExpired, u.IsFloorLifeExceeded,
                 r.Status, r.IsLegacyInventory, r.Notes, r.RowVersion, r.UpdatedAt
              FROM Reels r
              INNER JOIN Components c ON c.Id = r.ComponentId
              INNER JOIN Warehouses w ON w.Id = r.WarehouseId
               INNER JOIN vw_ReelUsability u ON u.ReelId = r.Id
              LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE r.Id = @Id", new { Id = id });

        return reel is null ? Failure<ReelDto>("NOT_FOUND", "Reel not found.", 404) : Success(reel);
    }

    public async Task<ServiceResult<ReelDto>> CreateAsync(CreateReelRequest req, long? performedBy, CancellationToken ct)
    {
        if (!TryNormalizeMsl(req.MslLevel, out var msl)) return Failure<ReelDto>("MSL_LEVEL", "Unknown moisture sensitivity level.", 422);
        if (req.InitialQuantity < 0 || req.UnitCost < 0 || req.Currency.Length != 3)
            return Failure<ReelDto>("VALIDATION_ERROR", "Check quantity, cost and currency.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, req.StorageLocationId))
            return Failure<ReelDto>("INVALID_LOCATION", "Invalid warehouse or location.", 422);
        if (await scope.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Components WITH (HOLDLOCK) WHERE Id = @ComponentId AND Status <> N'Archived'", new { req.ComponentId }, scope.Transaction) == 0)
            return Failure<ReelDto>("NOT_FOUND", "No active component.", 404);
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
                MslLevel = msl,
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

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.ReelCreated, new { ReelId = reelId, ReelCode = reelCode, req.ComponentId, req.WarehouseId, req.InitialQuantity });
        await scope.CommitAsync(ct);
        var created = await GetByIdAsync(reelId, ct);
        return created.Succeeded ? Created(created.Data!, "Reel created.") : created;
    }

    public async Task<ServiceResult<ReelDto>> SplitAsync(long parentReelId, SplitReelRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var parent = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM Reels WITH (UPDLOCK) WHERE Id = @Id", new { Id = parentReelId }, scope.Transaction);

        if (parent is null)
            return Failure<ReelDto>("NOT_FOUND", "Parent reel not found.", 404);

        if ((string)parent.Status != "Active")
            return Failure<ReelDto>("INVALID_STATE", "Only active reels can be split.", 409);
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
        var targetLoc = req.TargetLocationId ?? (targetWh == (long)parent.WarehouseId ? (long?)parent.StorageLocationId : null);
        if (!await StockGuard.ValidLocationAsync(scope, targetWh, targetLoc))
            return Failure<ReelDto>("INVALID_LOCATION", "Invalid split destination.", 422);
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

        var splitId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO ReelSplits (ParentReelId, ChildReelId, SplitQuantity, PerformedBy, Notes, CreatedAt) OUTPUT INSERTED.Id
              VALUES (@ParentId, @ChildId, @Qty, @UserId, @Notes, @Now)",
            new { ParentId = parentReelId, ChildId = childId, Qty = req.SplitQuantity, UserId = performedBy, req.Notes, Now = now },
            scope.Transaction);
        await StockGuard.RecordAsync(scope, parent, "SPLIT_OUT", -req.SplitQuantity, current, (long)parent.WarehouseId, (long?)parent.StorageLocationId,
            "ReelSplit", splitId, "Split into " + childCode, req.Notes, performedBy, now);
        await StockGuard.RecordAsync(scope, new { Id = childId, ComponentId = (long)parent.ComponentId, UnitCost = (decimal)parent.UnitCost, Currency = (string)parent.Currency },
            "SPLIT_IN", req.SplitQuantity, 0, targetWh, targetLoc, "ReelSplit", splitId, "Split from " + (string)parent.ReelCode, req.Notes, performedBy, now);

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

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.ReelSplit, new { ParentReelId = parentReelId, ChildReelId = childId, ChildReelCode = childCode, req.SplitQuantity });
        await scope.CommitAsync(ct);
        var child = await GetByIdAsync(childId, ct);
        return child.Succeeded ? Created(child.Data!, "Reel split completed.") : child;
    }

    public async Task<ServiceResult<ReelDto>> TransferAsync(long reelId, TransferReelRequest req, long? performedBy, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, ReelCode, ComponentId, WarehouseId, StorageLocationId, CurrentQuantity, ReservedQuantity, UnitCost, Currency, Status, RowVersion FROM Reels WITH (UPDLOCK) WHERE Id = @Id",
            new { Id = reelId }, scope.Transaction);

        if (reel is null) return Failure<ReelDto>("NOT_FOUND", "Reel not found.", 404);

        if ((string)reel.Status is "Archived" or "Scrapped")
            return Failure<ReelDto>("INVALID_STATE", "Closed reels cannot move.", 409);
        if (req.TargetWarehouseId == (long)reel.WarehouseId && req.TargetLocationId == (long?)reel.StorageLocationId)
            return await GetByIdAsync(reelId, ct);
        if ((int)reel.ReservedQuantity > 0 && req.TargetWarehouseId != (long)reel.WarehouseId)
            return Failure<ReelDto>("REEL_RESERVED", "Release reservations before transfer.", 409);
        if (!await StockGuard.ValidLocationAsync(scope, req.TargetWarehouseId, req.TargetLocationId))
            return Failure<ReelDto>("INVALID_LOCATION", "Invalid transfer destination.", 422);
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

        // Two ledger lines keep the balance of each warehouse and location reconcilable.
        int moved = (int)reel.CurrentQuantity;
        if (moved > 0)
        {
            await StockGuard.RecordAsync(scope, reel, "TRANSFER_OUT", -moved, moved, (long)reel.WarehouseId, (long?)reel.StorageLocationId,
                "ReelTransfer", reelId, "Reel transfer", req.Notes, performedBy, now);
            await StockGuard.RecordAsync(scope, reel, "TRANSFER_IN", moved, 0, req.TargetWarehouseId, req.TargetLocationId,
                "ReelTransfer", reelId, "Reel transfer", req.Notes, performedBy, now);
        }
        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.ReelTransferred,
            new { ReelId = reelId, ReelCode = (string)reel.ReelCode, FromWarehouseId = (long)reel.WarehouseId, req.TargetWarehouseId, req.TargetLocationId, Quantity = moved });
        await scope.CommitAsync(ct);
        return await GetByIdAsync(reelId, ct);
    }

    /// <summary>
    /// Tracks moisture exposure. OPEN starts the floor-life clock, SEAL stops it and keeps the hours used, BAKE resets them.
    /// </summary>
    public async Task<ServiceResult<ReelDto>> RecordExposureAsync(long reelId, ReelExposureRequest req, long? performedBy, CancellationToken ct)
    {
        var action = req.Action.Trim().ToUpperInvariant();
        if (action is not ("OPEN" or "SEAL" or "BAKE")) return Failure<ReelDto>("VALIDATION_ERROR", "Use OPEN, SEAL or BAKE.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<(long Id, string? Msl, DateTime? Opened, decimal Hours, int Quantity, string Status)>(
            "SELECT Id, MslLevel, OpenedDate, MoistureExposureHours, CurrentQuantity, Status FROM Reels WITH (UPDLOCK) WHERE Id = @reelId", new { reelId }, scope.Transaction);
        if (reel.Id == 0) return Failure<ReelDto>("NOT_FOUND", "Reel not found.", 404);
        if (reel.Status is "Archived" or "Scrapped") return Failure<ReelDto>("INVALID_STATE", "Closed reel.", 409);
        if (reel.Msl is null) return Failure<ReelDto>("MSL_LEVEL", "The reel has no moisture sensitivity level.", 422);
        if ((action == "OPEN" && reel.Opened is not null) || (action == "SEAL" && reel.Opened is null))
            return Failure<ReelDto>("EXPOSURE_STATE", "Bag state does not allow this action.", 409);
        var now = DateTime.UtcNow;
        var elapsed = reel.Opened is null ? 0m : Math.Round((decimal)(now - reel.Opened.Value).TotalHours, 4);
        await scope.Connection.ExecuteAsync(
            "UPDATE Reels SET OpenedDate = @opened, MoistureExposureHours = @hours, RowVersion = RowVersion + 1, UpdatedAt = @now WHERE Id = @reelId",
            new { reelId, now, opened = action == "OPEN" ? now : (DateTime?)null, hours = action switch { "OPEN" => reel.Hours, "SEAL" => reel.Hours + elapsed, _ => 0m } }, scope.Transaction);
        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ReelExposureHistory (ReelId, Action, AmbientTempC, AmbientHumidityPct, DurationHours, PerformedBy, Notes, RecordedAt)
              VALUES (@reelId, @action, @AmbientTempC, @AmbientHumidityPct, @duration, @performedBy, @Notes, @now);
              INSERT INTO ReelHistory (ReelId, EventType, QuantityDelta, QuantityBefore, QuantityAfter, PerformedBy, Notes, CreatedAt)
              VALUES (@reelId, @evt, 0, @Quantity, @Quantity, @performedBy, @Notes, @now)",
            new { reelId, action, evt = "MSL_" + action, req.AmbientTempC, req.AmbientHumidityPct, duration = action == "BAKE" ? req.DurationHours : elapsed,
                performedBy, req.Notes, now, reel.Quantity }, scope.Transaction);
        await scope.CommitAsync(ct);
        return await GetByIdAsync(reelId, ct);
    }

    /// <summary>All ancestors and descendants of a reel, with the production orders that consumed them.</summary>
    public async Task<ServiceResult<object>> GetGenealogyAsync(long reelId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        using var result = await conn.QueryMultipleAsync(new CommandDefinition(
            @"DECLARE @family TABLE (Id BIGINT PRIMARY KEY);
              WITH up AS (SELECT Id, ParentReelId FROM Reels WHERE Id = @reelId
                          UNION ALL SELECT r.Id, r.ParentReelId FROM Reels r JOIN up ON r.Id = up.ParentReelId),
                   down AS (SELECT Id FROM up WHERE ParentReelId IS NULL
                          UNION ALL SELECT r.Id FROM Reels r JOIN down ON r.ParentReelId = down.Id)
              INSERT @family SELECT DISTINCT Id FROM down OPTION (MAXRECURSION 1000);
              SELECT r.Id, r.ReelCode, r.ParentReelId, r.InitialQuantity, r.CurrentQuantity, r.LotNumber, r.Status, w.Name AS WarehouseName, r.CreatedAt
              FROM Reels r JOIN @family f ON f.Id = r.Id JOIN Warehouses w ON w.Id = r.WarehouseId ORDER BY r.Id;
              SELECT pc.ReelId, po.Id AS OrderId, po.OrderNumber, pc.QuantityConsumed, pc.LotNumber, pc.ConsumedAt
              FROM ProductionConsumption pc JOIN @family f ON f.Id = pc.ReelId JOIN ProductionOrders po ON po.Id = pc.ProductionOrderId ORDER BY pc.Id;",
            new { reelId }, cancellationToken: ct));
        var reels = (await result.ReadAsync()).ToList();
        if (reels.Count == 0) return Failure<object>("NOT_FOUND", "Reel not found.", 404);
        return Success<object>(new { Reels = reels, Consumption = (await result.ReadAsync()).ToList() });
    }

    public async Task<ServiceResult> ChangeStatusAsync(long reelId, string newStatus, string? notes, long? performedBy, CancellationToken ct)
    {
        var allowed = new[] { "Active", "Quarantine", "Depleted", "Scrapped", "Archived" };
        if (!allowed.Contains(newStatus, StringComparer.OrdinalIgnoreCase))
            return Failure("INVALID_STATUS", $"Status must be one of: {string.Join(", ", allowed)}", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var reel = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, CurrentQuantity, AvailableQuantity, QuarantineQuantity, ReservedQuantity FROM Reels WITH (UPDLOCK) WHERE Id = @Id",
            new { Id = reelId }, scope.Transaction);
        if (reel is null) return Failure("NOT_FOUND", "Reel not found.", 404);

        var now = DateTime.UtcNow;
        newStatus = allowed.Single(s => string.Equals(s, newStatus, StringComparison.OrdinalIgnoreCase));
        if ((int)reel.ReservedQuantity > 0 && newStatus != "Active")
            return Failure("REEL_RESERVED", "Release reservations first.", 409);
        if ((int)reel.CurrentQuantity != 0 && newStatus is "Archived" or "Scrapped" or "Depleted")
            return Failure("INVALID_STATE", "Remove stock before closing a reel.", 409);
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
              ORDER BY h.Id DESC", new { ReelId = reelId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
