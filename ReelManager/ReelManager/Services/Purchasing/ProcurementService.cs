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
    public int? LeadTimeDays { get; set; }
    public string? Notes { get; set; }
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

    public async Task<ServiceResult<object>> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest req, long? userId, CancellationToken ct)
    {
        if (req.Items.Count == 0) return Failure<object>("EMPTY_ITEMS", "Purchase order must have at least one line item.", 422);

        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var orderNum = SecurityHelper.GenerateCode("PO", 4);
        var subtotal = req.Items.Sum(i => i.OrderedQuantity * i.UnitPrice);
        var total = subtotal + req.ShippingCost + req.TaxAmount;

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
        if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            var dup = await scope.Connection.QuerySingleOrDefaultAsync<long?>(
                "SELECT Id FROM GoodsReceipts WHERE IdempotencyKey = @Key", new { Key = req.IdempotencyKey }, scope.Transaction);
            if (dup.HasValue)
                return Success<object>(new { ReceiptId = dup.Value, Deduplicated = true }, "Goods receipt already processed.");
        }

        var po = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, SupplierId, Currency, Status FROM PurchaseOrders WHERE Id = @Id", new { Id = req.PurchaseOrderId }, scope.Transaction);
        if (po is null) return Failure<object>("NOT_FOUND", "Purchase order not found.", 404);
        if ((string)po.Status == "Cancelled") return Failure<object>("PO_CANCELLED", "Cannot receive goods for a cancelled PO.", 409);

        var now = DateTime.UtcNow;
        var receiptNum = SecurityHelper.GenerateCode("GRN", 4);
        var receiptId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO GoodsReceipts (ReceiptNumber, PurchaseOrderId, WarehouseId, IdempotencyKey, ReceivedBy, ReceivedAt, Notes)
              VALUES (@Num, @PoId, @WhId, @Key, @UserId, @Now, @Notes); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Num = receiptNum, PoId = req.PurchaseOrderId, WhId = req.WarehouseId, Key = req.IdempotencyKey, UserId = userId, Now = now, req.Notes },
            scope.Transaction);
        var createdReels = new List<long>();

        foreach (var line in req.Items)
        {
            var poItem = await scope.Connection.QuerySingleOrDefaultAsync<dynamic>(
                "SELECT Id, ComponentId, OrderedQuantity, ReceivedQuantity, UnitPrice FROM PurchaseOrderItems WHERE Id = @Id AND PurchaseOrderId = @PoId",
                new { Id = line.PurchaseOrderItemId, PoId = req.PurchaseOrderId }, scope.Transaction);
            if (poItem is null) return Failure<object>("INVALID_LINE", $"PO Item {line.PurchaseOrderItemId} not found.", 404);

            var reelCode = SecurityHelper.GenerateCode("RL", 4);
            var reelId = await scope.Connection.ExecuteScalarAsync<long>(
                @"INSERT INTO Reels (ReelCode, ComponentId, StockForm, Barcode, QrCode, SupplierId, PurchaseOrderId, LotNumber, DateCode,
                                     InitialQuantity, CurrentQuantity, AvailableQuantity, ReservedQuantity, DamagedQuantity, QuarantineQuantity,
                                     UnitCost, Currency, WarehouseId, StorageLocationId, ReceivedDate, Status, RowVersion, CreatedAt, UpdatedAt)
                  VALUES (@Code, @CompId, @Form, @Code, @Code, @SupId, @PoId, @Lot, @Dc, @Qty, @Qty, @Qty, 0, 0, 0, @Cost, @Cur, @WhId, @LocId, @Now, 'Active', 1, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new
                {
                    Code = reelCode,
                    CompId = (long)poItem.ComponentId,
                    Form = line.StockForm,
                    SupId = (long)po.SupplierId,
                    PoId = req.PurchaseOrderId,
                    Lot = line.LotNumber,
                    Dc = line.DateCode,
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

        await scope.CommitAsync(ct);
        return Created<object>(new { ReceiptId = receiptId, ReceiptNumber = receiptNum, CreatedReelIds = createdReels, PurchaseOrderStatus = newStatus }, "Goods received into reels.");
    }
}
