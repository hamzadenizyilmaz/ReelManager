using ReelManager.Services.BOM;
using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;
using ReelManager.Services.Inventory;
using ReelManager.Services.Webhooks;

namespace ReelManager.Services.Production;

public sealed class CreateProductionOrderRequest
{
    [Required] public long ProjectId { get; set; }
    [Required] public long BomId { get; set; }
    public long? BomRevisionId { get; set; }
    [Required] public long WarehouseId { get; set; }
    [Range(1, int.MaxValue)] public int PlannedQuantity { get; set; }
    public DateTime? PlannedStartDate { get; set; }
    public string? Notes { get; set; }
}

public sealed class CompleteProductionRequest
{
    [Range(0, int.MaxValue)] public int CompletedQuantity { get; set; }
    [Range(0, int.MaxValue)] public int FailedQuantity { get; set; }
    public string? SerialBatchCode { get; set; }
    public string? Notes { get; set; }
}

public sealed class ProductionService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public ProductionService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListOrdersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT po.*, p.Code AS ProjectCode, p.Name AS ProjectName, b.Name AS BomName, br.RevisionCode, w.Name AS WarehouseName
              FROM ProductionOrders po
              INNER JOIN Projects p ON p.Id = po.ProjectId
              INNER JOIN Boms b ON b.Id = po.BomId
              INNER JOIN BomRevisions br ON br.Id = po.BomRevisionId
              INNER JOIN Warehouses w ON w.Id = po.WarehouseId
              ORDER BY po.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateOrderAsync(CreateProductionOrderRequest req, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var revId = await scope.Connection.ExecuteScalarAsync<long?>(
            @"SELECT r.Id FROM Boms b JOIN BomRevisions r ON r.BomId = b.Id
              WHERE b.Id = @BomId AND b.ProjectId = @ProjectId AND r.Id = COALESCE(@BomRevisionId, b.ActiveRevisionId)",
            new { req.BomId, req.ProjectId, req.BomRevisionId }, scope.Transaction);

        if (!revId.HasValue)
            return Failure<object>("BOM_REVISION_REQUIRED", "Selected BOM does not have an active revision.", 422);

        var bomItems = (await scope.Connection.QueryAsync<dynamic>(
            @"SELECT bi.ComponentId, bi.ReferenceDesignators, bi.QuantityPerBoard, bi.ScrapPercentage, bi.IsDnp, c.Currency, c.Status AS ComponentStatus, COALESCE(c.UnitCost, 0) AS UnitCost
              FROM BomItems bi
              LEFT JOIN Components c ON c.Id = bi.ComponentId
              WHERE bi.BomRevisionId = @RevId AND bi.IsDnp = 0 ORDER BY bi.ComponentId, bi.Id",
            new { RevId = revId.Value }, scope.Transaction)).ToList();

        if (bomItems.Count == 0 || bomItems.Any(i => i.ComponentId is null || i.ComponentStatus == "Archived"))
            return Failure<object>("BOM_UNMATCHED", "Match all required components before production.", 422);
        var currencies = bomItems.Select(i => (string)i.Currency).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (currencies.Length > 1) return Failure<object>("CURRENCY_MISMATCH", "Inconsistent component currencies.", 422);
        if (!await Inventory.StockGuard.ValidLocationAsync(scope, req.WarehouseId, null))
            return Failure<object>("INVALID_LOCATION", "Choose an active warehouse.", 422);
        decimal estimatedCost = 0;
        var now = DateTime.UtcNow;
        var orderNum = SecurityHelper.GenerateCode("PRD", 4);

        var orderId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO ProductionOrders (OrderNumber, ProjectId, BomId, BomRevisionId, WarehouseId, PlannedQuantity, Status, EstimatedCost, ActualCost, Currency, PlannedStartDate, Notes, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@Num, @ProjectId, @BomId, @RevId, @WhId, @Qty, 'Planned', 0, 0, @currency, @Start, @Notes, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { currency=currencies[0], Num = orderNum, req.ProjectId, req.BomId, RevId = revId.Value, WhId = req.WarehouseId, Qty = req.PlannedQuantity, Start = req.PlannedStartDate, req.Notes, UserId = userId, Now = now },
            scope.Transaction);

        foreach (var item in bomItems)
        {
            var required = EngineeringService.RequiredQuantity((int)item.QuantityPerBoard, req.PlannedQuantity, (decimal)item.ScrapPercentage);
            if (required is not int reqQty)
                return Failure<object>("INVALID_QTY", "BOM quantity outside supported range.", 422);
            decimal unitCost = Convert.ToDecimal(item.UnitCost);
            estimatedCost += reqQty * unitCost;
            if (estimatedCost is < 0 or >= 100000000000000m)
                return Failure<object>("INVALID_PRICE", "Estimated cost exceeds supported range.", 422);

            await scope.Connection.ExecuteAsync(
                @"INSERT INTO ProductionItems (ProductionOrderId, ComponentId, ReferenceDesignators, RequiredQuantity, ReservedQuantity, ConsumedQuantity, ScrapPercentage, UnitCost)
                  VALUES (@OrderId, @CompId, @RefDes, @ReqQty, 0, 0, @Scrap, @Cost)",
                new { OrderId = orderId, CompId = (long)item.ComponentId, RefDes = (string)item.ReferenceDesignators, ReqQty = reqQty, Scrap = Convert.ToDecimal(item.ScrapPercentage), Cost = unitCost },
                scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            "UPDATE ProductionOrders SET EstimatedCost = @Cost WHERE Id = @Id",
            new { Cost = estimatedCost, Id = orderId }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Created<object>(new { Id = orderId, OrderNumber = orderNum, BomRevisionId = revId.Value, EstimatedCost = estimatedCost }, "Production order created.");
    }

    public async Task<ServiceResult<object>> CompleteOrderAsync(long orderId, CompleteProductionRequest req, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var order = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM ProductionOrders WITH (UPDLOCK) WHERE Id = @Id", new { Id = orderId }, scope.Transaction);
        if (order is null) return Failure<object>("NOT_FOUND", "Production order not found.", 404);
        if ((string)order.Status is "Completed" or "Cancelled")
            return Failure<object>("INVALID_STATE", $"Production order is already {order.Status}.", 409);

        if (req.CompletedQuantity < 0 || req.FailedQuantity < 0 ||
            (long)req.CompletedQuantity + req.FailedQuantity != (int)order.PlannedQuantity)
            return Failure<object>("PRODUCTION_OUTPUT", "Passed and failed totals must match planned quantity.", 422);

        var items = (await scope.Connection.QueryAsync<dynamic>(
            "SELECT * FROM ProductionItems WHERE ProductionOrderId = @Id ORDER BY ComponentId, Id", new { Id = orderId }, scope.Transaction)).ToList();

        var now = DateTime.UtcNow;
        if (items.Count == 0) return Failure<object>("BOM_UNMATCHED", "Missing production items.", 422);
        decimal actualCost = 0;

        foreach (var item in items)
        {
            long compId = (long)item.ComponentId;
            int needed = (int)item.RequiredQuantity - (int)item.ConsumedQuantity;
            if (needed <= 0) continue;

            // Re-read after each deduction. A reel can contain several reservations plus free stock.
            int rem = needed;
            while (rem > 0)
            {
                var r = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                    @"SELECT TOP (1) r.Id, r.CurrentQuantity, r.UnitCost, r.Currency, r.LotNumber, r.StorageLocationId, r.RowVersion,
                             s.Id AS ReservationId, COALESCE(s.Quantity - s.ReleasedQuantity - s.ConsumedQuantity, r.AvailableQuantity) AS Usable,
                             CAST(CASE WHEN u.IsExpired = 1 OR u.IsFloorLifeExceeded = 1 THEN 1 ELSE 0 END AS BIT) AS Blocked
                      FROM Reels r WITH (UPDLOCK)
                      JOIN vw_ReelUsability u ON u.ReelId = r.Id
                      LEFT JOIN StockReservations s WITH (UPDLOCK) ON s.ReelId = r.Id AND s.Status = 'Active'
                        AND s.ReferenceType = 'ProductionOrder' AND s.ReferenceId = @orderId AND s.ComponentId = r.ComponentId
                      WHERE r.ComponentId = @compId AND r.WarehouseId = @warehouse AND r.Status = 'Active'
                        AND (s.Id IS NOT NULL OR (r.AvailableQuantity > 0 AND u.IsExpired = 0 AND u.IsFloorLifeExceeded = 0))
                      ORDER BY CASE WHEN s.Id IS NULL THEN 1 ELSE 0 END,
                        CASE WHEN r.ExpirationDate IS NULL THEN 1 ELSE 0 END, r.ExpirationDate, r.ReceivedDate, r.Id, s.Id",
                    new { compId, orderId, warehouse = (long)order.WarehouseId }, scope.Transaction);
                if (r is null) return Failure<object>("INSUFFICIENT_STOCK", "Stock insufficient for production.", 409);
                if ((bool)r.Blocked) return Failure<object>("MATERIAL_BLOCKED", "Reserved material expired or exceeded its floor life.", 409);
                int take = Math.Min(rem, (int)r.Usable);
                if (take <= 0) return Failure<object>("CONCURRENCY_CONFLICT", "Invalid reservation balance.", 409);
                int reserved = r.ReservationId is null ? 0 : take;
                int before = (int)r.CurrentQuantity;
                int after = before - take;

                var updated = await scope.Connection.ExecuteAsync(
                    @"UPDATE Reels SET CurrentQuantity = CurrentQuantity - @Take, AvailableQuantity = AvailableQuantity - @Free,
                                       ReservedQuantity = ReservedQuantity - @reserved,
                                       Status = @Status, RowVersion = RowVersion + 1, UpdatedAt = @Now
                      WHERE Id = @Id AND RowVersion = @Ver AND AvailableQuantity >= @Free AND ReservedQuantity >= @reserved AND CurrentQuantity >= @Take",
                    new { Take = take, reserved, Free = take - reserved, Status = after == 0 ? "Depleted" : "Active", Now = now, Id = (long)r.Id, Ver = (int)r.RowVersion },
                    scope.Transaction);
                if (updated == 0) return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent reel update during production consumption.", 409);

                if (r.ReservationId is long reservationId)
                {
                    await scope.Connection.ExecuteAsync(
                        @"UPDATE StockReservations SET ConsumedQuantity = ConsumedQuantity + @take, UpdatedAt = @now,
                          Status = CASE WHEN ConsumedQuantity + ReleasedQuantity + @take = Quantity THEN 'Consumed' ELSE 'Active' END
                          WHERE Id = @reservationId", new { reservationId, take, now }, scope.Transaction);
                }
                decimal cost = Convert.ToDecimal(r.UnitCost);
                if (!string.Equals((string)r.Currency, (string)order.Currency, StringComparison.OrdinalIgnoreCase))
                    return Failure<object>("CURRENCY_MISMATCH", "Stock currency differs from order.", 422);
                actualCost += take * cost;
                if (actualCost is < 0 or >= 100000000000000m)
                    return Failure<object>("INVALID_PRICE", "Actual cost exceeds supported range.", 422);

                await scope.Connection.ExecuteAsync(
                    @"INSERT INTO ProductionConsumption (ProductionOrderId, ComponentId, ReelId, QuantityConsumed, UnitCost, LotNumber, ConsumedBy, ConsumedAt)
                      VALUES (@OrderId, @CompId, @ReelId, @Take, @Cost, @Lot, @UserId, @Now)",
                    new { OrderId = orderId, CompId = compId, ReelId = (long)r.Id, Take = take, Cost = cost, Lot = (string?)r.LotNumber, UserId = userId, Now = now },
                    scope.Transaction);

                await scope.Connection.ExecuteAsync(
                    @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, Reason, PerformedBy, CreatedAt)
                      VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'PRODUCTION_CONSUME', @NegTake, @Before, @After, @Cost, @Cur, 'ProductionOrder', @OrderId, @Reason, @UserId, @Now)",
                    new
                    {
                        Num = SecurityHelper.GenerateCode("MOV", 5),
                        CompId = compId,
                        ReelId = (long)r.Id,
                        WhId = (long)order.WarehouseId,
                        LocId = (long?)r.StorageLocationId,
                        NegTake = -take,
                        Before = before,
                        After = after,
                        Cost = cost,
                        Cur = (string)r.Currency,
                        OrderId = orderId,
                        Reason = $"Production {order.OrderNumber}",
                        UserId = userId,
                        Now = now
                    }, scope.Transaction);

                rem -= take;
            }

            await scope.Connection.ExecuteAsync(
                "UPDATE ProductionItems SET ConsumedQuantity = ConsumedQuantity + @Qty WHERE Id = @Id",
                new { Qty = needed, Id = (long)item.Id }, scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            @"INSERT INTO ProductionOutputs (ProductionOrderId, SerialBatchCode, QuantityProduced, QuantityPassed, QuantityFailed, Notes, RecordedBy, RecordedAt)
              VALUES (@OrderId, @Batch, @Produced, @Passed, @Failed, @Notes, @UserId, @Now)",
            new
            {
                OrderId = orderId,
                Batch = string.IsNullOrWhiteSpace(req.SerialBatchCode) ? SecurityHelper.GenerateCode("LOT", 4) : req.SerialBatchCode.Trim(),
                Produced = req.CompletedQuantity + req.FailedQuantity,
                Passed = req.CompletedQuantity,
                Failed = req.FailedQuantity,
                req.Notes,
                UserId = userId,
                Now = now
            }, scope.Transaction);

        await scope.Connection.ExecuteAsync(
            @"UPDATE ProductionOrders SET Status = 'Completed', CompletedQuantity = @Completed, FailedQuantity = @Failed,
                                          ActualCost = @Cost, StartedAt = COALESCE(StartedAt, @Now), CompletedAt = @Now, UpdatedAt = @Now WHERE Id = @Id",
            new { Completed = req.CompletedQuantity, Failed = req.FailedQuantity, Cost = actualCost, Now = now, Id = orderId },
            scope.Transaction);

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.ProductionCompleted,
            new { OrderId = orderId, OrderNumber = (string)order.OrderNumber, req.CompletedQuantity, req.FailedQuantity, ActualCost = actualCost, Currency = (string)order.Currency });
        await scope.CommitAsync(ct);
        return Success<object>(new { OrderId = orderId, Status = "Completed", ActualCost = actualCost }, "Production order completed and stock consumed.");
    }

    /// <summary>
    /// Reserves everything the order still needs and moves it to InProgress. Either all material is reserved or nothing changes.
    /// </summary>
    public async Task<ServiceResult<object>> StartOrderAsync(long orderId, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var (db, tx) = (scope.Connection, scope.Transaction);
        var order = await db.QuerySingleOrDefaultAsync<(long Id, string Number, string Status, long Warehouse)>(
            "SELECT Id, OrderNumber, Status, WarehouseId FROM ProductionOrders WITH (UPDLOCK) WHERE Id = @orderId", new { orderId }, tx);
        if (order.Id == 0) return Failure<object>("NOT_FOUND", "Production order not found.", 404);
        if (order.Status != "Planned") return Failure<object>("INVALID_STATE", "Only planned orders can start.", 409);
        var now = DateTime.UtcNow;
        var needs = (await db.QueryAsync<(long Component, long Quantity)>(
            @"SELECT i.ComponentId, SUM(CONVERT(BIGINT, i.RequiredQuantity) - i.ConsumedQuantity) - COALESCE((
                  SELECT SUM(CONVERT(BIGINT, s.Quantity) - s.ReleasedQuantity - s.ConsumedQuantity) FROM StockReservations s
                  WHERE s.ReferenceType = N'ProductionOrder' AND s.ReferenceId = @orderId AND s.ComponentId = i.ComponentId AND s.Status = N'Active'), 0)
              FROM ProductionItems i WHERE i.ProductionOrderId = @orderId GROUP BY i.ComponentId ORDER BY i.ComponentId", new { orderId }, tx)).ToList();
        var reservations = 0;
        foreach (var need in needs)
        {
            var left = need.Quantity;
            while (left > 0)
            {
                var reel = await db.QueryFirstOrDefaultAsync<(long Id, int Free)>(
                    $@"SELECT TOP (1) r.Id, r.AvailableQuantity FROM Reels r WITH (UPDLOCK) {StockGuard.Usable}
                       WHERE r.ComponentId = @Component AND r.WarehouseId = @Warehouse AND r.Status = N'Active' AND r.AvailableQuantity > 0
                       ORDER BY CASE WHEN r.ExpirationDate IS NULL THEN 1 ELSE 0 END, r.ExpirationDate, r.ReceivedDate, r.Id",
                    new { need.Component, order.Warehouse }, tx);
                if (reel.Id == 0) return Failure<object>("INSUFFICIENT_STOCK", "Not all material is available.", 409);
                var take = (int)Math.Min(left, reel.Free);
                await db.ExecuteAsync(
                    @"UPDATE Reels SET AvailableQuantity = AvailableQuantity - @take, ReservedQuantity = ReservedQuantity + @take,
                          RowVersion = RowVersion + 1, UpdatedAt = @now WHERE Id = @reel;
                      INSERT INTO StockReservations (ReservationCode, ComponentId, ReelId, WarehouseId, Quantity, ReferenceType, ReferenceId, Status, ReservedBy, CreatedAt, UpdatedAt)
                      VALUES (@code, @Component, @reel, @Warehouse, @take, N'ProductionOrder', @orderId, N'Active', @userId, @now, @now);",
                    new { take, now, reel = reel.Id, code = SecurityHelper.GenerateCode("RES", 4), need.Component, order.Warehouse, orderId, userId }, tx);
                left -= take;
                reservations++;
            }
        }
        await db.ExecuteAsync("UPDATE ProductionOrders SET Status = N'InProgress', StartedAt = @now, UpdatedAt = @now WHERE Id = @orderId", new { orderId, now }, tx);
        await WebhookEvents.EnqueueAsync(db, tx, WebhookEvents.ProductionStarted, new { OrderId = orderId, OrderNumber = order.Number });
        await scope.CommitAsync(ct);
        return Success<object>(new { OrderId = orderId, Status = "InProgress", Reservations = reservations }, "Material reserved and order started.");
    }

    /// <summary>Order detail with the reels to fetch. Reserved reels come first, then the reels FEFO would pick next.</summary>
    public async Task<ServiceResult<object>> GetPickListAsync(long orderId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        using var result = await conn.QueryMultipleAsync(new CommandDefinition(
            @"SELECT po.Id, po.OrderNumber, po.Status, po.PlannedQuantity, po.CompletedQuantity, po.FailedQuantity, po.EstimatedCost, po.ActualCost, po.Currency,
                     po.StartedAt, po.CompletedAt, p.Name AS ProjectName, b.Name AS BomName, r.RevisionCode, w.Name AS WarehouseName
              FROM ProductionOrders po JOIN Projects p ON p.Id = po.ProjectId JOIN Boms b ON b.Id = po.BomId
              JOIN BomRevisions r ON r.Id = po.BomRevisionId JOIN Warehouses w ON w.Id = po.WarehouseId WHERE po.Id = @orderId;
              SELECT i.Id, i.ComponentId, c.Sku, c.ManufacturerPartNumber, c.Name, i.ReferenceDesignators, i.RequiredQuantity, i.ConsumedQuantity
              FROM ProductionItems i JOIN Components c ON c.Id = i.ComponentId WHERE i.ProductionOrderId = @orderId ORDER BY c.ManufacturerPartNumber, i.Id;
              SELECT s.ComponentId, r.Id AS ReelId, r.ReelCode, l.Code AS LocationCode, r.LotNumber, r.ExpirationDate, s.Quantity - s.ReleasedQuantity - s.ConsumedQuantity AS Quantity,
                     CAST(CASE WHEN u.IsExpired = 1 OR u.IsFloorLifeExceeded = 1 THEN 1 ELSE 0 END AS BIT) AS IsBlocked
              FROM StockReservations s JOIN Reels r ON r.Id = s.ReelId JOIN vw_ReelUsability u ON u.ReelId = r.Id LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE s.ReferenceType = N'ProductionOrder' AND s.ReferenceId = @orderId AND s.Status = N'Active' ORDER BY l.Code, r.ReelCode;
              SELECT pc.ComponentId, r.ReelCode, pc.QuantityConsumed AS Quantity, pc.LotNumber, pc.UnitCost, pc.ConsumedAt
              FROM ProductionConsumption pc JOIN Reels r ON r.Id = pc.ReelId WHERE pc.ProductionOrderId = @orderId ORDER BY pc.Id;",
            new { orderId }, cancellationToken: ct));
        var order = await result.ReadSingleOrDefaultAsync();
        if (order is null) return Failure<object>("NOT_FOUND", "Production order not found.", 404);
        return Success<object>(new { Order = order, Items = (await result.ReadAsync()).ToList(), Picks = (await result.ReadAsync()).ToList(), Consumption = (await result.ReadAsync()).ToList() });
    }

    public async Task<ServiceResult> CancelOrderAsync(long orderId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;

        var status = await scope.Connection.ExecuteScalarAsync<string>(
            "SELECT Status FROM ProductionOrders WITH (UPDLOCK) WHERE Id = @orderId", new { orderId }, scope.Transaction);
        if (status is null) return Failure("NOT_FOUND", "Production order not found.", 404);
        if (status is "Completed" or "Cancelled") return Failure("INVALID_STATE", "Order already closed.", 409);

        // Release any active stock reservations tied to this production order
        var reservations = (await scope.Connection.QueryAsync<dynamic>(
            "SELECT Id, ReelId, Quantity, ReleasedQuantity, ConsumedQuantity FROM StockReservations WITH (UPDLOCK) WHERE ReferenceType = 'ProductionOrder' AND ReferenceId = @Id AND Status = 'Active'",
            new { Id = orderId }, scope.Transaction)).ToList();

        foreach (var r in reservations)
        {
            int rem = (int)r.Quantity - (int)r.ReleasedQuantity - (int)r.ConsumedQuantity;
            if (rem <= 0 || r.ReelId is null) return Failure("CONCURRENCY_CONFLICT", "Invalid reservation balance.", 409);
            var released = await scope.Connection.ExecuteAsync(
                    "UPDATE Reels SET AvailableQuantity = AvailableQuantity + @Qty, ReservedQuantity = ReservedQuantity - @Qty, RowVersion = RowVersion + 1, UpdatedAt = @Now WHERE Id = @Id AND ReservedQuantity >= @Qty",
                    new { Qty = rem, Now = now, Id = (long)r.ReelId }, scope.Transaction);
            if (released != 1) return Failure("CONCURRENCY_CONFLICT", "Invalid reel balance.", 409);
            await scope.Connection.ExecuteAsync(
                "UPDATE StockReservations SET Status = 'Released', ReleasedQuantity = ReleasedQuantity + @Qty, UpdatedAt = @Now WHERE Id = @Id",
                new { Qty = rem, Now = now, Id = (long)r.Id }, scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            "UPDATE ProductionOrders SET Status = 'Cancelled', UpdatedAt = @Now WHERE Id = @Id",
            new { Now = now, Id = orderId }, scope.Transaction);
        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.ProductionCancelled, new { OrderId = orderId });

        await scope.CommitAsync(ct);
        return Success("Production order cancelled and reservations released.");
    }
}
