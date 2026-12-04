using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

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
        var revId = req.BomRevisionId ?? await scope.Connection.ExecuteScalarAsync<long?>(
            "SELECT ActiveRevisionId FROM Boms WHERE Id = @BomId", new { req.BomId }, scope.Transaction);

        if (!revId.HasValue)
            return Failure<object>("BOM_REVISION_REQUIRED", "Selected BOM does not have an active revision.", 422);

        var bomItems = (await scope.Connection.QueryAsync<dynamic>(
            @"SELECT bi.ComponentId, bi.ReferenceDesignators, bi.QuantityPerBoard, bi.ScrapPercentage, bi.IsDnp, COALESCE(c.UnitCost, 0) AS UnitCost
              FROM BomItems bi
              LEFT JOIN Components c ON c.Id = bi.ComponentId
              WHERE bi.BomRevisionId = @RevId AND bi.IsDnp = 0 AND bi.ComponentId IS NOT NULL",
            new { RevId = revId.Value }, scope.Transaction)).ToList();

        decimal estimatedCost = 0;
        var now = DateTime.UtcNow;
        var orderNum = SecurityHelper.GenerateCode("PRD", 4);

        var orderId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO ProductionOrders (OrderNumber, ProjectId, BomId, BomRevisionId, WarehouseId, PlannedQuantity, Status, EstimatedCost, ActualCost, Currency, PlannedStartDate, Notes, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@Num, @ProjectId, @BomId, @RevId, @WhId, @Qty, 'Planned', 0, 0, 'USD', @Start, @Notes, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Num = orderNum, req.ProjectId, req.BomId, RevId = revId.Value, WhId = req.WarehouseId, Qty = req.PlannedQuantity, Start = req.PlannedStartDate, req.Notes, UserId = userId, Now = now },
            scope.Transaction);

        foreach (var item in bomItems)
        {
            int reqQty = (int)Math.Ceiling(Convert.ToInt32(item.QuantityPerBoard) * req.PlannedQuantity * (1m + Convert.ToDecimal(item.ScrapPercentage) / 100m));
            decimal unitCost = Convert.ToDecimal(item.UnitCost);
            estimatedCost += reqQty * unitCost;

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
            "SELECT * FROM ProductionOrders WHERE Id = @Id", new { Id = orderId }, scope.Transaction);
        if (order is null) return Failure<object>("NOT_FOUND", "Production order not found.", 404);
        if ((string)order.Status is "Completed" or "Cancelled")
            return Failure<object>("INVALID_STATE", $"Production order is already {order.Status}.", 409);

        var items = (await scope.Connection.QueryAsync<dynamic>(
            "SELECT * FROM ProductionItems WHERE ProductionOrderId = @Id", new { Id = orderId }, scope.Transaction)).ToList();

        var now = DateTime.UtcNow;
        decimal actualCost = 0;

        foreach (var item in items)
        {
            long compId = (long)item.ComponentId;
            int needed = (int)item.RequiredQuantity - (int)item.ConsumedQuantity;
            if (needed <= 0) continue;

            var reels = (await scope.Connection.QueryAsync<dynamic>(
                @"SELECT Id, CurrentQuantity, AvailableQuantity, UnitCost, Currency, LotNumber, StorageLocationId, RowVersion
                  FROM Reels WHERE ComponentId = @CompId AND WarehouseId = @WhId AND Status = 'Active' AND AvailableQuantity > 0
                  ORDER BY CASE WHEN ExpirationDate IS NULL THEN 1 ELSE 0 END, ExpirationDate ASC, ReceivedDate ASC",
                new { CompId = compId, WhId = (long)order.WarehouseId }, scope.Transaction)).ToList();

            int availTotal = reels.Sum(r => (int)r.AvailableQuantity);
            if (availTotal < needed)
                return Failure<object>("INSUFFICIENT_STOCK", $"Insufficient stock for ComponentId {compId}. Required: {needed}, Available: {availTotal}.", 409);

            int rem = needed;
            foreach (var r in reels)
            {
                if (rem <= 0) break;
                int take = Math.Min(rem, (int)r.AvailableQuantity);
                int before = (int)r.CurrentQuantity;
                int after = before - take;

                var updated = await scope.Connection.ExecuteAsync(
                    @"UPDATE Reels SET CurrentQuantity = CurrentQuantity - @Take, AvailableQuantity = AvailableQuantity - @Take,
                                       Status = @Status, RowVersion = RowVersion + 1, UpdatedAt = @Now
                      WHERE Id = @Id AND RowVersion = @Ver AND AvailableQuantity >= @Take",
                    new { Take = take, Status = after == 0 ? "Depleted" : "Active", Now = now, Id = (long)r.Id, Ver = (int)r.RowVersion },
                    scope.Transaction);
                if (updated == 0) return Failure<object>("CONCURRENCY_CONFLICT", "Concurrent reel update during production consumption.", 409);

                decimal cost = Convert.ToDecimal(r.UnitCost);
                actualCost += take * cost;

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
                                          ActualCost = @Cost, CompletedAt = @Now, UpdatedAt = @Now WHERE Id = @Id",
            new { Completed = req.CompletedQuantity, Failed = req.FailedQuantity, Cost = actualCost, Now = now, Id = orderId },
            scope.Transaction);

        await scope.CommitAsync(ct);
        return Success<object>(new { OrderId = orderId, Status = "Completed", ActualCost = actualCost }, "Production order completed and stock consumed.");
    }

    public async Task<ServiceResult> CancelOrderAsync(long orderId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;

        // Release any active stock reservations tied to this production order
        var reservations = (await scope.Connection.QueryAsync<dynamic>(
            "SELECT Id, ReelId, Quantity, ReleasedQuantity, ConsumedQuantity FROM StockReservations WHERE ReferenceType = 'ProductionOrder' AND ReferenceId = @Id AND Status = 'Active'",
            new { Id = orderId }, scope.Transaction)).ToList();

        foreach (var r in reservations)
        {
            int rem = (int)r.Quantity - (int)r.ReleasedQuantity - (int)r.ConsumedQuantity;
            if (rem > 0 && r.ReelId is not null)
            {
                await scope.Connection.ExecuteAsync(
                    "UPDATE Reels SET AvailableQuantity = AvailableQuantity + @Qty, ReservedQuantity = ReservedQuantity - @Qty, RowVersion = RowVersion + 1, UpdatedAt = @Now WHERE Id = @Id AND ReservedQuantity >= @Qty",
                    new { Qty = rem, Now = now, Id = (long)r.ReelId }, scope.Transaction);
            }
            await scope.Connection.ExecuteAsync(
                "UPDATE StockReservations SET Status = 'Released', ReleasedQuantity = ReleasedQuantity + @Qty, UpdatedAt = @Now WHERE Id = @Id",
                new { Qty = rem, Now = now, Id = (long)r.Id }, scope.Transaction);
        }

        await scope.Connection.ExecuteAsync(
            "UPDATE ProductionOrders SET Status = 'Cancelled', UpdatedAt = @Now WHERE Id = @Id",
            new { Now = now, Id = orderId }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Success("Production order cancelled and reservations released.");
    }
}
