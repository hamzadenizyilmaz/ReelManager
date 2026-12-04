namespace ReelManager.Options;

public sealed class InventoryOptions
{
    public const string Section = "Inventory";
    public bool AllowNegativeStock { get; set; }
    public string DefaultAllocationStrategy { get; set; } = "FEFO";
    public bool EnableReservations { get; set; } = true;
    public bool EnableLowStockNotifications { get; set; } = true;
    public bool EnableExpirationNotifications { get; set; } = true;
    public int ExpirationWarningDays { get; set; } = 30;
}

public sealed class ComponentOptions
{
    public const string Section = "Components";
    public string IdPrefix { get; set; } = "CMP";
    public bool EnableDynamicAttributes { get; set; } = true;
}

public sealed class ReelOptions
{
    public const string Section = "Reels";
    public string IdPrefix { get; set; } = "RL";
    public bool EnableLotTracking { get; set; } = true;
    public bool EnableMslTracking { get; set; } = true;
    public bool EnableSplitTracking { get; set; } = true;
}

public sealed class ProductionOptions
{
    public const string Section = "Production";
    public string OrderPrefix { get; set; } = "PRD";
    public decimal DefaultScrapPercentage { get; set; } = 2.0m;
}

public sealed class ProcurementOptions
{
    public const string Section = "Procurement";
    public string OrderPrefix { get; set; } = "PO";
}
