using ReelManager.Services.Inventory;
using ReelManager.Services.Reels;
using ReelManager.Services.Webhooks;
using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Purchasing;

public sealed class SaveSupplierRequest
{
    public string? Code { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? Website { get; set; }
    public string? ContactName { get; set; }
    public string? ContactEmail { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string DefaultCurrency { get; set; } = "USD";
    [Range(0, 3650)] public int? LeadTimeDays { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CreatePurchaseOrderRequest
{
    [Required] public long SupplierId { get; set; }
    public long? WarehouseId { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal ShippingCost { get; set; }
    public decimal TaxAmount { get; set; }
    public DateTime? ExpectedDeliveryDate { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseOrderItemInput> Items { get; set; } = new();
}

public sealed class PurchaseOrderItemInput
{
    [Required] public long ComponentId { get; set; }
    public string? SupplierPartNumber { get; set; }
    [Range(1, int.MaxValue)] public int OrderedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Notes { get; set; }
}

public sealed class ReceiveGoodsRequest
{
    [Required] public long PurchaseOrderId { get; set; }
    [Required] public long WarehouseId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? Notes { get; set; }
    public List<ReceiveGoodsLine> Items { get; set; } = new();
}

public sealed class ReceiveGoodsLine
{
    [Required] public long PurchaseOrderItemId { get; set; }
    [Range(1, int.MaxValue)] public int QuantityReceived { get; set; }
    public long? StorageLocationId { get; set; }
    public string StockForm { get; set; } = "Reel";
    public string? LotNumber { get; set; }
    public string? DateCode { get; set; }
    public string? MslLevel { get; set; }
    public DateTime? ExpirationDate { get; set; }
}

public sealed class ProcurementService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public ProcurementService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListSuppliersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT * FROM Suppliers ORDER BY Name")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<long>> CreateSupplierAsync(SaveSupplierRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var code = string.IsNullOrWhiteSpace(req.Code) ? SecurityHelper.GenerateCode("SUP", 3) : req.Code.Trim().ToUpperInvariant();
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Suppliers (Code, Name, Website, ContactName, ContactEmail, Phone, Address, DefaultCurrency, LeadTimeDays, Notes, IsActive, CreatedAt, UpdatedAt)
              VALUES (@Code, @Name, @Website, @ContactName, @ContactEmail, @Phone, @Address, @Cur, @Lead, @Notes, 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Code = code, Name = req.Name.Trim(), req.Website, req.ContactName, req.ContactEmail, req.Phone, req.Address, Cur = req.DefaultCurrency.ToUpperInvariant(), Lead = req.LeadTimeDays, req.Notes, Now = now });
        return Created(id, "Supplier created.");
    }

    public async Task<ServiceResult> UpdateSupplierAsync(long id, SaveSupplierRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || req.DefaultCurrency.Length != 3) return Failure("VALIDATION_ERROR", "Check name and currency.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var changed = await conn.ExecuteAsync(
            @"UPDATE Suppliers SET Code = COALESCE(@Code, Code), Name = @Name, Website = @Website, ContactName = @ContactName, ContactEmail = @ContactEmail, Phone = @Phone,
                  Address = @Address, DefaultCurrency = @Currency, LeadTimeDays = @LeadTimeDays, Notes = @Notes, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, Code = string.IsNullOrWhiteSpace(req.Code) ? null : req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.Website, req.ContactName, req.ContactEmail,
                req.Phone, req.Address, Currency = req.DefaultCurrency.ToUpperInvariant(), req.LeadTimeDays, req.Notes, req.IsActive });
        return changed == 1 ? Success("Supplier updated.") : Failure("NOT_FOUND", "Supplier not found.", 404);
    }

    /// <summary>Closes an order that still has open lines. Goods already received stay in stock.</summary>
    public async Task<ServiceResult> CancelOrderAsync(long id, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var status = await scope.Connection.ExecuteScalarAsync<string?>("SELECT Status FROM PurchaseOrders WITH (UPDLOCK) WHERE Id = @id", new { id }, scope.Transaction);
        if (status is null) return Failure("NOT_FOUND", "Purchase order not found.", 404);
        if (status is "Received" or "Cancelled") return Failure("INVALID_STATE", "Order already closed.", 409);
        await scope.Connection.ExecuteAsync("UPDATE PurchaseOrders SET Status = N'Cancelled', UpdatedAt = SYSUTCDATETIME() WHERE Id = @id", new { id }, scope.Transaction);
        await scope.CommitAsync(ct);
        return Success("Purchase order cancelled.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListPurchaseOrdersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT po.*, s.Name AS SupplierName, w.Name AS WarehouseName,
                     (SELECT COUNT(1) FROM PurchaseOrderItems i WHERE i.PurchaseOrderId = po.Id) AS ItemCount
              FROM PurchaseOrders po
              INNER JOIN Suppliers s ON s.Id = po.SupplierId
              LEFT JOIN Warehouses w ON w.Id = po.WarehouseId
              ORDER BY po.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListItemsAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var lines = await conn.QueryAsync(new CommandDefinition(
            @"SELECT i.Id, i.ComponentId, c.ManufacturerPartNumber, c.Name, i.OrderedQuantity, i.ReceivedQuantity, i.UnitPrice, i.LineTotal
              FROM PurchaseOrderItems i JOIN Components c ON c.Id = i.ComponentId
              WHERE i.PurchaseOrderId = @id ORDER BY i.Id", new { id }, cancellationToken: ct));
        return Success<IReadOnlyList<object>>(lines.ToList());
    }

    public async Task<ServiceResult<object>> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest req, long? userId, CancellationToken ct)
    {
        if (req.Items.Count == 0) return Failure<object>("EMPTY_ITEMS", "Purchase order must have at least one line item.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var orderNum = SecurityHelper.GenerateCode("PO", 4);
        if (req.ShippingCost < 0 || req.TaxAmount < 0 || req.ExchangeRate <= 0 ||
            req.Currency.Length != 3 || decimal.Round(req.ExchangeRate, 4) != req.ExchangeRate ||
            decimal.Round(req.ShippingCost, 4) != req.ShippingCost || decimal.Round(req.TaxAmount, 4) != req.TaxAmount ||
            req.Items.Any(i => i is null || i.OrderedQuantity <= 0 || i.UnitPrice < 0 || i.UnitPrice >= 100000000000000m || decimal.Round(i.UnitPrice, 4) != i.UnitPrice))
            return Failure<object>("INVALID_PRICE", "Check purchase prices and quantities.", 422);
        var subtotal = req.Items.Sum(i => i.OrderedQuantity * i.UnitPrice);
        var total = subtotal + req.ShippingCost + req.TaxAmount;
        if (total >= 100000000000000m) return Failure<object>("INVALID_PRICE", "Order total exceeds the supported range.", 422);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Suppliers WITH (HOLDLOCK) WHERE Id = @SupplierId AND IsActive = 1", new { req.SupplierId }, scope.Transaction) == 0)
            return Failure<object>("NOT_FOUND", "No active supplier.", 404);
        if (req.WarehouseId.HasValue && !await StockGuard.ValidLocationAsync(scope, req.WarehouseId.Value, null))
            return Failure<object>("INVALID_LOCATION", "Choose an active warehouse.", 422);

        var poId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO PurchaseOrders (OrderNumber, SupplierId, WarehouseId, Status, Currency, ExchangeRate, SubtotalAmount, ShippingCost, TaxAmount, TotalAmount, OrderDate, ExpectedDeliveryDate, Notes, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@Num, @SupId, @WhId, 'Ordered', @Cur, @Rate, @Sub, @Ship, @Tax, @Total, @Now, @Exp, @Notes, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Num = orderNum, SupId = req.SupplierId, WhId = req.WarehouseId, Cur = req.Currency.ToUpperInvariant(), Rate = req.ExchangeRate, Sub = subtotal, Ship = req.ShippingCost, Tax = req.TaxAmount, Total = total, Exp = req.ExpectedDeliveryDate, req.Notes, UserId = userId, Now = now },
            scope.Transaction);

        foreach (var item in req.Items)
        {
            await scope.Connection.ExecuteAsync(
                @"INSERT INTO PurchaseOrderItems (PurchaseOrderId, ComponentId, SupplierPartNumber, OrderedQuantity, ReceivedQuantity, UnitPrice, LineTotal, Notes)
                  VALUES (@PoId, @CompId, @Spn, @Qty, 0, @Price, @Total, @Notes)",
                new { PoId = poId, CompId = item.ComponentId, Spn = item.SupplierPartNumber, Qty = item.OrderedQuantity, Price = item.UnitPrice, Total = item.OrderedQuantity * item.UnitPrice, item.Notes },
                scope.Transaction);

            await scope.Connection.ExecuteAsync(
                @"INSERT INTO SupplierPriceHistory (SupplierId, ComponentId, UnitPrice, Currency, QuantityBreak, Source, RecordedAt)
                  VALUES (@SupId, @CompId, @Price, @Cur, @Qty, 'PurchaseOrder', @Now)",
                new { SupId = req.SupplierId, CompId = item.ComponentId, Price = item.UnitPrice, Cur = req.Currency.ToUpperInvariant(), Qty = item.OrderedQuantity, Now = now },
                scope.Transaction);
        }

        await scope.CommitAsync(ct);
        return Created<object>(new { Id = poId, OrderNumber = orderNum, TotalAmount = total }, "Purchase order created.");
    }

    public async Task<ServiceResult<object>> ReceiveGoodsAsync(ReceiveGoodsRequest req, long? userId, CancellationToken ct)
    {
        if (req.Items.Count == 0) return Failure<object>("EMPTY_ITEMS", "At least one receipt line is required.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (req.IdempotencyKey?.Length > 191 || req.Items.Any(i => i is null || i.QuantityReceived <= 0))
            return Failure<object>("INVALID_QTY", "Invalid receipt quantity or key length.", 422);
        req.IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        var hash = StockGuard.Fingerprint("receipt", req, userId);
        if (req.IdempotencyKey is not null)
        {
            var dup = await scope.Connection.QuerySingleOrDefaultAsync<(long Id, string? Hash)>(
                "SELECT Id, RequestHash FROM GoodsReceipts WITH (UPDLOCK, HOLDLOCK) WHERE IdempotencyKey = @Key", new { Key = req.IdempotencyKey }, scope.Transaction);
            if (dup.Id > 0 && dup.Hash != hash)
                return Failure<object>("IDEMPOTENCY_CONFLICT", "This receipt key was already used.", 409);
            if (dup.Id > 0)
                return Success<object>(new { ReceiptId = dup.Id, Deduplicated = true }, "Goods receipt already processed.");
        }

        var po = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, SupplierId, Currency, Status, WarehouseId FROM PurchaseOrders WITH (UPDLOCK) WHERE Id = @Id", new { Id = req.PurchaseOrderId }, scope.Transaction);
        if (po is null) return Failure<object>("NOT_FOUND", "Purchase order not found.", 404);
        if ((string)po.Status == "Cancelled") return Failure<object>("PO_CANCELLED", "Cannot receive goods for a cancelled PO.", 409);

        var now = DateTime.UtcNow;
        if (po.WarehouseId is not null && (long)po.WarehouseId != req.WarehouseId)
            return Failure<object>("INVALID_LOCATION", "Receipt warehouse differs from the order.", 422);
        if ((string)po.Status == "Received")
            return Failure<object>("RECEIPT_COMPLETE", "Order has already been received.", 409);
        var receiptNum = SecurityHelper.GenerateCode("GRN", 4);
        var receiptId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO GoodsReceipts (ReceiptNumber, PurchaseOrderId, WarehouseId, IdempotencyKey, RequestHash, ReceivedBy, ReceivedAt, Notes)
              VALUES (@Num, @PoId, @WhId, @Key, @hash, @UserId, @Now, @Notes); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Num = receiptNum, PoId = req.PurchaseOrderId, WhId = req.WarehouseId, Key = req.IdempotencyKey, hash, UserId = userId, Now = now, req.Notes },
            scope.Transaction);
        var createdReels = new List<long>();

        foreach (var line in req.Items)
        {
            var poItem = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                "SELECT Id, ComponentId, OrderedQuantity, ReceivedQuantity, UnitPrice FROM PurchaseOrderItems WHERE Id = @Id AND PurchaseOrderId = @PoId",
                new { Id = line.PurchaseOrderItemId, PoId = req.PurchaseOrderId }, scope.Transaction);
            if (poItem is null) return Failure<object>("INVALID_LINE", $"PO Item {line.PurchaseOrderItemId} not found.", 404);

            if (line.QuantityReceived > (int)poItem.OrderedQuantity - (int)poItem.ReceivedQuantity)
                return Failure<object>("RECEIPT_LIMIT", "Receipt exceeds the remaining quantity.", 409);
            if (!ReelService.TryNormalizeMsl(line.MslLevel, out var msl)) return Failure<object>("MSL_LEVEL", "Unknown moisture sensitivity level.", 422);
            if (!await StockGuard.ValidLocationAsync(scope, req.WarehouseId, line.StorageLocationId))
                return Failure<object>("INVALID_LOCATION", "Invalid receipt location.", 422);
            var reelCode = SecurityHelper.GenerateCode("RL", 4);
            var reelId = await scope.Connection.ExecuteScalarAsync<long>(
                @"INSERT INTO Reels (ReelCode, ComponentId, StockForm, Barcode, QrCode, SupplierId, PurchaseOrderId, LotNumber, DateCode,
                                     InitialQuantity, CurrentQuantity, AvailableQuantity, ReservedQuantity, DamagedQuantity, QuarantineQuantity,
                                     UnitCost, Currency, WarehouseId, StorageLocationId, ReceivedDate, MslLevel, ExpirationDate, Status, RowVersion, CreatedAt, UpdatedAt)
                  VALUES (@Code, @CompId, @Form, @Code, @Code, @SupId, @PoId, @Lot, @Dc, @Qty, @Qty, @Qty, 0, 0, 0, @Cost, @Cur, @WhId, @LocId, @Now, @msl, @ExpirationDate, 'Active', 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new
                {
                    Code = reelCode,
                    CompId = (long)poItem.ComponentId,
                    Form = line.StockForm,
                    SupId = (long)po.SupplierId,
                    PoId = req.PurchaseOrderId,
                    Lot = line.LotNumber,
                    Dc = line.DateCode,
                    msl, line.ExpirationDate,
                    Qty = line.QuantityReceived,
                    Cost = Convert.ToDecimal(poItem.UnitPrice),
                    Cur = (string)po.Currency,
                    WhId = req.WarehouseId,
                    LocId = line.StorageLocationId,
                    Now = now
                }, scope.Transaction);
            createdReels.Add(reelId);

            await scope.Connection.ExecuteAsync(
                @"INSERT INTO GoodsReceiptItems (GoodsReceiptId, PurchaseOrderItemId, ComponentId, QuantityReceived, StorageLocationId, CreatedReelId, LotNumber, DateCode, UnitCost)
                  VALUES (@RecId, @PoItemId, @CompId, @Qty, @LocId, @ReelId, @Lot, @Dc, @Cost)",
                new { RecId = receiptId, PoItemId = line.PurchaseOrderItemId, CompId = (long)poItem.ComponentId, Qty = line.QuantityReceived, LocId = line.StorageLocationId, ReelId = reelId, Lot = line.LotNumber, Dc = line.DateCode, Cost = Convert.ToDecimal(poItem.UnitPrice) },
                scope.Transaction);

            await scope.Connection.ExecuteAsync(
                "UPDATE PurchaseOrderItems SET ReceivedQuantity = ReceivedQuantity + @Qty WHERE Id = @Id",
                new { Qty = line.QuantityReceived, Id = line.PurchaseOrderItemId }, scope.Transaction);

            await scope.Connection.ExecuteAsync(
                @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter, UnitCost, Currency, ReferenceType, ReferenceId, Reason, PerformedBy, CreatedAt)
                  VALUES (@Num, @CompId, @ReelId, @WhId, @LocId, 'GOODS_RECEIPT', @Qty, 0, @Qty, @Cost, @Cur, 'GoodsReceipt', @RecId, @Reason, @UserId, @Now)",
                new
                {
                    Num = SecurityHelper.GenerateCode("MOV", 5),
                    CompId = (long)poItem.ComponentId,
                    ReelId = reelId,
                    WhId = req.WarehouseId,
                    LocId = line.StorageLocationId,
                    Qty = line.QuantityReceived,
                    Cost = Convert.ToDecimal(poItem.UnitPrice),
                    Cur = (string)po.Currency,
                    RecId = receiptId,
                    Reason = $"Goods Receipt {receiptNum}",
                    UserId = userId,
                    Now = now
                }, scope.Transaction);
        }

        // Update PO status (PartiallyReceived vs Received)
        var unfulfilled = await scope.Connection.ExecuteScalarAsync<long>(
            "SELECT COUNT(1) FROM PurchaseOrderItems WHERE PurchaseOrderId = @PoId AND ReceivedQuantity < OrderedQuantity",
            new { PoId = req.PurchaseOrderId }, scope.Transaction);

        var newStatus = unfulfilled == 0 ? "Received" : "PartiallyReceived";
        await scope.Connection.ExecuteAsync(
            "UPDATE PurchaseOrders SET Status = @Status, UpdatedAt = @Now WHERE Id = @PoId",
            new { Status = newStatus, Now = now, PoId = req.PurchaseOrderId }, scope.Transaction);

        await WebhookEvents.EnqueueAsync(scope.Connection, scope.Transaction, WebhookEvents.GoodsReceived, new { ReceiptNumber = receiptNum, req.PurchaseOrderId, ReelIds = createdReels, Status = newStatus });
        await scope.CommitAsync(ct);
        return Created<object>(new { ReceiptId = receiptId, ReceiptNumber = receiptNum, CreatedReelIds = createdReels, PurchaseOrderStatus = newStatus }, "Goods received into reels.");
    }
}
