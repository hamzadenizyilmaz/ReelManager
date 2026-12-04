using ReelManager.Contracts.Database;

namespace ReelManager.Services.Dashboard;

public sealed record DashboardStatisticsDto(
    long TotalComponents,
    long TotalInventoryQuantity,
    long ActiveReels,
    long AvailableStock,
    long ReservedStock,
    long LowStockComponents,
    long ExpiringStock,
    decimal TotalInventoryValue,
    long ActiveProjects,
    long ActiveProductionOrders,
    long PendingPurchaseOrders,
    IReadOnlyList<DistributionItemDto> WarehouseDistribution,
    IReadOnlyList<DistributionItemDto> CategoryDistribution,
    IReadOnlyList<MonthlyMovementDto> MonthlyStockMovements,
    IReadOnlyList<RecentMovementSummaryDto> RecentMovements,
    IReadOnlyList<AlertItemDto> CriticalAlerts);

public sealed class DistributionItemDto
{
    public string Label { get; set; } = string.Empty;
    public long Count { get; set; }
    public long Quantity { get; set; }
    public decimal Value { get; set; }
}

public sealed record MonthlyMovementDto(string Month, long StockIn, long StockOut);

public sealed class RecentMovementSummaryDto
{
    public long Id { get; set; }
    public string MovementNumber { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string Mpn { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed record AlertItemDto(string AlertType, string Severity, string Title, string Description, string LinkUrl);

public sealed class DashboardService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;

    public DashboardService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task<ServiceResult<DashboardStatisticsDto>> GetStatisticsAsync(long? warehouseId, int days, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 7, 365));
        var expiryHorizon = DateTime.UtcNow.AddDays(30);

        var totalComponents = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Components WHERE Status != 'Archived'");

        var reelWhere = warehouseId.HasValue ? "WHERE Status != 'Archived' AND WarehouseId = @WarehouseId" : "WHERE Status != 'Archived'";
        var reelStats = await conn.QuerySingleAsync<(long TotalQty, long ActiveReels, long Available, long Reserved, decimal TotalValue)>(
            $@"SELECT
                 COALESCE(SUM(CurrentQuantity), 0),
                 COUNT(CASE WHEN Status = 'Active' AND CurrentQuantity > 0 THEN 1 END),
                 COALESCE(SUM(AvailableQuantity), 0),
                 COALESCE(SUM(ReservedQuantity), 0),
                 COALESCE(SUM(CurrentQuantity * UnitCost), 0)
               FROM Reels {reelWhere}",
            new { WarehouseId = warehouseId });

        var lowStockCount = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM vw_LowStockComponents");

        var expiringCount = await conn.ExecuteScalarAsync<long>(
            @"SELECT COUNT(1) FROM Reels
              WHERE Status = 'Active' AND CurrentQuantity > 0 AND ExpirationDate IS NOT NULL AND ExpirationDate <= @Horizon",
            new { Horizon = expiryHorizon });

        var activeProjects = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Projects WHERE Status = 'Active'");
        var activeProd = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM ProductionOrders WHERE Status IN ('Planned', 'InProgress')");
        var pendingPos = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM PurchaseOrders WHERE Status IN ('Draft', 'Ordered', 'PartiallyReceived')");

        var whDist = (await conn.QueryAsync<DistributionItemDto>(
            @"SELECT w.Name AS Label, COUNT(r.Id) AS Count, COALESCE(SUM(r.CurrentQuantity), 0) AS Quantity,
                     COALESCE(SUM(r.CurrentQuantity * r.UnitCost), 0) AS Value
              FROM Warehouses w
              LEFT JOIN Reels r ON r.WarehouseId = w.Id AND r.Status = 'Active'
              WHERE w.IsActive = 1
              GROUP BY w.Id, w.Name
              ORDER BY Quantity DESC")).ToList();

        var catDist = (await conn.QueryAsync<DistributionItemDto>(
            @"SELECT TOP 10 cat.NameEn AS Label, COUNT(DISTINCT c.Id) AS Count, COALESCE(SUM(r.CurrentQuantity), 0) AS Quantity,
                     COALESCE(SUM(r.CurrentQuantity * r.UnitCost), 0) AS Value
              FROM Categories cat
              INNER JOIN Components c ON c.CategoryId = cat.Id AND c.Status != 'Archived'
              LEFT JOIN Reels r ON r.ComponentId = c.Id AND r.Status = 'Active'
              GROUP BY cat.Id, cat.NameEn
              ORDER BY Count DESC")).ToList();

        var recentMovements = (await conn.QueryAsync<RecentMovementSummaryDto>(
            @"SELECT TOP 15 m.Id, m.MovementNumber, m.MovementType, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                     m.Quantity, w.Name AS WarehouseName, m.CreatedAt
              FROM StockMovements m
              INNER JOIN Components c ON c.Id = m.ComponentId
              INNER JOIN Warehouses w ON w.Id = m.WarehouseId
              WHERE m.CreatedAt >= @Since
              ORDER BY m.CreatedAt DESC",
            new { Since = since })).ToList();

        // Monthly stock in/out aggregated over the past 6 months
        var rawMovements = await conn.QueryAsync<(DateTime CreatedAt, string MovementType, int Quantity)>(
            "SELECT CreatedAt, MovementType, Quantity FROM StockMovements WHERE CreatedAt >= @Since",
            new { Since = DateTime.UtcNow.AddMonths(-6) });

        var monthly = rawMovements
            .GroupBy(m => m.CreatedAt.ToString("yyyy-MM"))
            .OrderBy(g => g.Key)
            .Select(g => new MonthlyMovementDto(
                g.Key,
                g.Where(x => x.MovementType is "IN" or "RETURN" or "PRODUCTION_RETURN" or "GOODS_RECEIPT").Sum(x => (long)Math.Abs(x.Quantity)),
                g.Where(x => x.MovementType is "OUT" or "PRODUCTION_CONSUME" or "SCRAP").Sum(x => (long)Math.Abs(x.Quantity))))
            .ToList();

        var alerts = new List<AlertItemDto>();
        if (lowStockCount > 0)
            alerts.Add(new("LowStock", "warning", $"{lowStockCount} Low Stock Components", "Components at or below minimum stock threshold.", "/inventory/low-stock"));
        if (expiringCount > 0)
            alerts.Add(new("Expiring", "danger", $"{expiringCount} Expiring Reels", "Active reels expiring within 30 days.", "/inventory/expiring"));

        return Success(new DashboardStatisticsDto(
            totalComponents, reelStats.TotalQty, reelStats.ActiveReels, reelStats.Available, reelStats.Reserved,
            lowStockCount, expiringCount, reelStats.TotalValue, activeProjects, activeProd, pendingPos,
            whDist, catDist, monthly, recentMovements, alerts));
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> GetRecentActivityAsync(int limit, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT TOP (@Limit) a.Id, a.Action, a.EntityType, a.EntityId, a.Method, a.Path, a.StatusCode, a.CreatedAt,
                     u.Username, u.Email
              FROM AuditLogs a
              LEFT JOIN Users u ON u.Id = a.UserId
              ORDER BY a.CreatedAt DESC",
            new { Limit = Math.Clamp(limit, 1, 100) })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
