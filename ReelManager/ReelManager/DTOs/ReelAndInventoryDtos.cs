using System.ComponentModel.DataAnnotations;

namespace ReelManager.DTOs;

public sealed class WarehouseDto
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Address { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public long LocationCount { get; set; }
    public long ReelCount { get; set; }
}

public sealed class SaveWarehouseRequest
{
    [Required] public string Code { get; set; } = string.Empty;
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Address { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class StorageLocationDto
{
    public long Id { get; set; }
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public long? ParentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LocationType { get; set; } = "Bin";
    public string? QrCode { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public long ReelCount { get; set; }
}

public sealed class SaveLocationRequest
{
    [Required] public long WarehouseId { get; set; }
    public long? ParentId { get; set; }
    [Required] public string Code { get; set; } = string.Empty;
    [Required] public string Name { get; set; } = string.Empty;
    public string LocationType { get; set; } = "Bin";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ReelDto
{
    public long Id { get; set; }
    public string ReelCode { get; set; } = string.Empty;
    public long ComponentId { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public string ComponentMpn { get; set; } = string.Empty;
    public string ComponentSku { get; set; } = string.Empty;
    public long? ParentReelId { get; set; }
    public string StockForm { get; set; } = "Reel";
    public string? Barcode { get; set; }
    public string? QrCode { get; set; }
    public string? LotNumber { get; set; }
    public string? BatchNumber { get; set; }
    public string? DateCode { get; set; }
    public string? SerialNumber { get; set; }
    public int InitialQuantity { get; set; }
    public int CurrentQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int DamagedQuantity { get; set; }
    public int QuarantineQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public string Currency { get; set; } = "USD";
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public long? StorageLocationId { get; set; }
    public string? LocationCode { get; set; }
    public DateTime ReceivedDate { get; set; }
    public DateTime? ManufacturingDate { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? MslLevel { get; set; }
    public DateTime? OpenedDate { get; set; }
    public decimal MoistureExposureHours { get; set; }
    public int? FloorLifeHours { get; set; }
    public decimal ExposureHours { get; set; }
    public bool IsExpired { get; set; }
    public bool IsFloorLifeExceeded { get; set; }
    public string Status { get; set; } = "Active";
    public bool IsLegacyInventory { get; set; }
    public string? Notes { get; set; }
    public int RowVersion { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class CreateReelRequest
{
    [Required] public long ComponentId { get; set; }
    public string? ReelCode { get; set; }
    public string StockForm { get; set; } = "Reel"; // Reel, CutTape, Tray, Tube, Bag, Box, Loose
    public string? Barcode { get; set; }
    public long? ManufacturerId { get; set; }
    public long? SupplierId { get; set; }
    public long? PurchaseOrderId { get; set; }
    public string? LotNumber { get; set; }
    public string? BatchNumber { get; set; }
    public string? DateCode { get; set; }
    public string? SerialNumber { get; set; }
    [Range(0, int.MaxValue)] public int InitialQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public string Currency { get; set; } = "USD";
    [Required] public long WarehouseId { get; set; }
    public long? StorageLocationId { get; set; }
    public DateTime? ManufacturingDate { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? MslLevel { get; set; }
    public string? Notes { get; set; }
}

public sealed class SplitReelRequest
{
    [Range(1, int.MaxValue)] public int SplitQuantity { get; set; }
    public long? TargetWarehouseId { get; set; }
    public long? TargetLocationId { get; set; }
    public string? NewStockForm { get; set; }
    public string? Notes { get; set; }
}

public sealed class TransferReelRequest
{
    [Required] public long TargetWarehouseId { get; set; }
    public long? TargetLocationId { get; set; }
    public string? Notes { get; set; }
}

public sealed class StockOperationRequest
{
    [Required] public long ComponentId { get; set; }
    public long? ReelId { get; set; }
    [Required] public long WarehouseId { get; set; }
    public long? StorageLocationId { get; set; }
    [Range(1, int.MaxValue)] public int Quantity { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Currency { get; set; }
    public string? Strategy { get; set; } // FIFO | FEFO. Empty uses Inventory:DefaultAllocationStrategy.
    public string? Reason { get; set; }
    public string? Notes { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? ReferenceType { get; set; }
    public long? ReferenceId { get; set; }
}

public sealed class StockAdjustRequest
{
    [Required] public long ReelId { get; set; }
    public int QuantityDelta { get; set; }
    [Required] public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public sealed class ReserveStockRequest
{
    [Required] public long ComponentId { get; set; }
    public long? ReelId { get; set; }
    [Required] public long WarehouseId { get; set; }
    [Range(1, int.MaxValue)] public int Quantity { get; set; }
    [Required] public string ReferenceType { get; set; } = "Manual";
    public long ReferenceId { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

public sealed class CreateStockCountRequest
{
    [Required] public long WarehouseId { get; set; }
    public string? Notes { get; set; }
}

public sealed class SubmitStockCountItemsRequest
{
    public List<StockCountItemUpdate> Items { get; set; } = new();
    public bool CompleteAndReconcile { get; set; }
}

public sealed class StockCountItemUpdate
{
    public long ItemId { get; set; }
    public int CountedQuantity { get; set; }
    public string? Notes { get; set; }
}

public sealed class MovementFilter
{
    public long? ComponentId { get; set; }
    public long? ReelId { get; set; }
    public long? WarehouseId { get; set; }
    public string? Type { get; set; }
    /// <summary>Returns entries older than this identifier.</summary>
    public long? BeforeId { get; set; }
    public int Limit { get; set; } = 100;
}

public sealed class ReelExposureRequest
{
    /// <summary>OPEN, SEAL or BAKE.</summary>
    [Required] public string Action { get; set; } = string.Empty;
    [Range(-50, 200)] public decimal? AmbientTempC { get; set; }
    [Range(0, 100)] public decimal? AmbientHumidityPct { get; set; }
    /// <summary>Bake duration.</summary>
    [Range(0, 10000)] public decimal DurationHours { get; set; }
    public string? Notes { get; set; }
}

public sealed class ReelFilterRequest : PagedRequest
{
    public long? ComponentId { get; set; }
    public long? WarehouseId { get; set; }
    public long? StorageLocationId { get; set; }
    public string? Status { get; set; }
    public string? StockForm { get; set; }
    public bool? ExpiringOnly { get; set; }
    public bool? QuarantineOnly { get; set; }
    /// <summary>Reels that used at least 80 % of their floor life.</summary>
    public bool? MoistureOnly { get; set; }
}
