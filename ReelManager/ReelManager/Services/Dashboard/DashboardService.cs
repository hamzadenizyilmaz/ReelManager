using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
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
    long MoistureAlerts,
    decimal? TotalInventoryValue,
    IReadOnlyList<CurrencyValue> InventoryValues,
    long ActiveProjects,
    long ActiveProductionOrders,
    long PendingPurchaseOrders,
    IReadOnlyList<DistributionItemDto> WarehouseDistribution,
    IReadOnlyList<DistributionItemDto> CategoryDistribution,
    IReadOnlyList<MonthlyMovementDto> MonthlyStockMovements,
    IReadOnlyList<RecentMovementSummaryDto> RecentMovements,
    IReadOnlyList<AlertItemDto> CriticalAlerts);

public sealed record CurrencyValue(string Currency, decimal Amount);

public sealed class DistributionItemDto
{
    public string Label { get; set; } = string.Empty;
    public string? LabelTr { get; set; }
    public long Count { get; set; }
    public long Quantity { get; set; }
    public decimal? Value { get; set; }
    public string? Currency { get; set; }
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

internal sealed class StockTotal
{
    public long WarehouseId { get; set; }
    public string Currency { get; set; } = string.Empty;
    public long Quantity { get; set; }
    public long Available { get; set; }
    public long Reserved { get; set; }
    public long Reels { get; set; }
    public long ActiveReels { get; set; }
    public decimal Value { get; set; }
}

public sealed record AlertItemDto(string AlertType, string Severity, string Title, string Description, string LinkUrl);

public sealed class DashboardService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IOptionsMonitor<InventoryOptions> _options;

    private readonly IMemoryCache _cache;
    internal const string MonthsKey = "dashboard-months";

    public DashboardService(IDbConnectionFactory dbFactory, IOptionsMonitor<InventoryOptions> options, IMemoryCache cache) =>
        (_dbFactory, _options, _cache) = (dbFactory, options, cache);

    public async Task<ServiceResult<DashboardStatisticsDto>> GetStatisticsAsync(long? warehouseId, int days, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 7, 365));
        var warningDays = Math.Clamp(_options.CurrentValue.ExpirationWarningDays, 1, 365);
        var expiryHorizon = DateTime.UtcNow.Date.AddDays(warningDays);

        var totalComponents = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Components WHERE Status != 'Archived'");

        // One pass over the reels supplies the totals, the values by currency and the warehouse table.
        var stock = (await conn.QueryAsync<StockTotal>(new CommandDefinition(
            @"SELECT WarehouseId, Currency, SUM(CONVERT(BIGINT, CurrentQuantity)) AS Quantity, SUM(CONVERT(BIGINT, AvailableQuantity)) AS Available,
                     SUM(CONVERT(BIGINT, ReservedQuantity)) AS Reserved, COUNT(CASE WHEN CurrentQuantity > 0 THEN 1 END) AS Reels,
                     COUNT(CASE WHEN Status = 'Active' AND CurrentQuantity > 0 THEN 1 END) AS ActiveReels, SUM(CurrentQuantity * UnitCost) AS Value
              FROM Reels WHERE Status <> 'Archived' GROUP BY WarehouseId, Currency", cancellationToken: ct))).ToList();
        var selected = stock.Where(s => warehouseId is null || s.WarehouseId == warehouseId).ToList();
        var values = selected.Where(s => s.Reels > 0).GroupBy(s => s.Currency)
            .Select(g => new CurrencyValue(g.Key, g.Sum(s => s.Value))).OrderBy(v => v.Currency, StringComparer.Ordinal).ToList();
        decimal? total = values.Count switch { 0 => 0m, 1 => values[0].Amount, _ => null };
        var lowStockCount = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM vw_LowStockComponents");

        var expiringCount = await conn.ExecuteScalarAsync<long>(
            @"SELECT COUNT(1) FROM Reels
              WHERE Status = 'Active' AND CurrentQuantity > 0 AND ExpirationDate <= @Horizon AND (@WarehouseId IS NULL OR WarehouseId = @WarehouseId)",
            new { Horizon = expiryHorizon, WarehouseId = warehouseId });
        var moistureAlerts = await conn.ExecuteScalarAsync<long>(
            @"SELECT COUNT(1) FROM Reels r JOIN vw_ReelUsability u ON u.ReelId = r.Id
              WHERE r.Status = 'Active' AND r.CurrentQuantity > 0 AND u.FloorLifeHours IS NOT NULL AND u.ExposureHours > 0
                AND u.ExposureHours >= u.FloorLifeHours * 0.8 AND (@WarehouseId IS NULL OR r.WarehouseId = @WarehouseId)", new { WarehouseId = warehouseId });

        var activeProjects = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Projects WHERE Status = 'Active'");
        var activeProd = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM ProductionOrders WHERE Status IN ('Planned', 'InProgress')");
        var pendingPos = await conn.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM PurchaseOrders WHERE Status IN ('Draft', 'Ordered', 'PartiallyReceived')");

        var held = stock.Where(s => s.Reels > 0).ToLookup(s => s.WarehouseId);
        var whDist = (await conn.QueryAsync<(long Id, string Name)>("SELECT Id, Name FROM Warehouses WHERE IsActive = 1 ORDER BY Name"))
            .Select(w => new DistributionItemDto
            {
                Label = w.Name,
                Count = held[w.Id].Sum(s => s.Reels),
                Quantity = held[w.Id].Sum(s => s.Quantity),
                Value = held[w.Id].Count() > 1 ? null : held[w.Id].Sum(s => s.Value),
                Currency = held[w.Id].Count() == 1 ? held[w.Id].Single().Currency : null
            }).OrderByDescending(w => w.Quantity).ToList();

        var catDist = (await conn.QueryAsync<DistributionItemDto>(
            @"WITH stock AS (
                SELECT ComponentId, SUM(CONVERT(BIGINT, CurrentQuantity)) AS Quantity, SUM(CurrentQuantity * UnitCost) AS Value, MIN(Currency) AS LowCurrency, MAX(Currency) AS HighCurrency
                FROM Reels WHERE Status <> 'Archived' AND CurrentQuantity > 0 GROUP BY ComponentId)
              SELECT TOP 10 cat.NameEn AS Label, cat.NameTr AS LabelTr, COUNT(*) AS Count, COALESCE(SUM(s.Quantity), 0) AS Quantity,
                     CASE WHEN COALESCE(MIN(s.LowCurrency), '') = COALESCE(MAX(s.HighCurrency), '') THEN COALESCE(SUM(s.Value), 0) END AS Value,
                     CASE WHEN MIN(s.LowCurrency) = MAX(s.HighCurrency) THEN MIN(s.LowCurrency) END AS Currency
              FROM Components c
              INNER JOIN Categories cat ON cat.Id = c.CategoryId
              LEFT JOIN stock s ON s.ComponentId = c.Id
              WHERE c.Status <> 'Archived'
              GROUP BY cat.Id, cat.NameEn, cat.NameTr
              ORDER BY Count DESC, cat.Id")).ToList();

        var recentMovements = (await conn.QueryAsync<RecentMovementSummaryDto>(
            @"SELECT TOP 15 m.Id, m.MovementNumber, m.MovementType, c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn,
                     m.Quantity, w.Name AS WarehouseName, m.CreatedAt
              FROM StockMovements m
              INNER JOIN Components c ON c.Id = m.ComponentId
              INNER JOIN Warehouses w ON w.Id = m.WarehouseId
              WHERE m.CreatedAt >= @Since
              ORDER BY m.Id DESC",
            new { Since = since })).ToList();

        var monthly = await MonthlyAsync(conn, ct);

        var alerts = new List<AlertItemDto>();
        if (lowStockCount > 0)
            alerts.Add(new("LowStock", "warning", $"{lowStockCount} Low Stock Components", "Components at or below minimum stock threshold.", "/inventory/low-stock"));
        if (expiringCount > 0)
            alerts.Add(new("Expiring", "danger", $"{expiringCount} Expiring Reels", $"Active reels expired or expiring within {warningDays} days.", "/inventory/expiring"));
        if (moistureAlerts > 0)
            alerts.Add(new("Moisture", "danger", $"{moistureAlerts} Moisture Alerts", "Open reels used at least 80% of their floor life.", "/inventory/moisture"));

        return Success(new DashboardStatisticsDto(
            totalComponents, selected.Sum(s => s.Quantity), selected.Sum(s => s.ActiveReels), selected.Sum(s => s.Available), selected.Sum(s => s.Reserved),
            lowStockCount, expiringCount, moistureAlerts, total, values, activeProjects, activeProd, pendingPos,
            whDist, catDist, monthly, recentMovements, alerts));
    }

    /// <summary>Six calendar months. The ledger never changes, so finished months are read once and kept for ten minutes. The current month is always read.</summary>
    private async Task<List<MonthlyMovementDto>> MonthlyAsync(SqlConnection conn, CancellationToken ct)
    {
        var month = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (!_cache.TryGetValue(MonthsKey, out (DateTime Until, List<MonthlyMovementDto> Rows) finished) || finished.Until != month)
            finished = _cache.Set(MonthsKey, (month, await ReadAsync(month.AddMonths(-5), month)), TimeSpan.FromMinutes(10));
        return [.. finished.Rows, .. await ReadAsync(month, DateTime.MaxValue)];

        async Task<List<MonthlyMovementDto>> ReadAsync(DateTime from, DateTime to) => (await conn.QueryAsync<MonthlyMovementDto>(new CommandDefinition(
            @"SELECT CONVERT(CHAR(7), DATEADD(MONTH, m.Number, 0), 126) AS Month,
                     SUM(CASE WHEN m.MovementType IN (N'IN', N'RETURN', N'PRODUCTION_RETURN', N'GOODS_RECEIPT') THEN m.Total ELSE 0 END) AS StockIn,
                     SUM(CASE WHEN m.MovementType IN (N'OUT', N'PRODUCTION_CONSUME', N'SCRAP') THEN m.Total ELSE 0 END) AS StockOut
              FROM (SELECT DATEDIFF(MONTH, 0, CreatedAt) AS Number, MovementType, SUM(ABS(CONVERT(BIGINT, Quantity))) AS Total
                    FROM StockMovements WHERE CreatedAt >= @from AND CreatedAt < @to GROUP BY DATEDIFF(MONTH, 0, CreatedAt), MovementType) m
              GROUP BY m.Number ORDER BY m.Number",
            new { from, to }, cancellationToken: ct))).ToList();
    }

    /// <summary>Own operations for everyone. All operations only for users who may read the audit log.</summary>
    public async Task<ServiceResult<IReadOnlyList<object>>> GetRecentActivityAsync(int limit, long? userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT TOP (@Limit) a.Id, a.Action, a.EntityType, a.EntityId, a.Method, a.Path, a.StatusCode, a.ErrorCode, a.CreatedAt, u.Username
              FROM AuditLogs a
              LEFT JOIN Users u ON u.Id = a.UserId
              WHERE @userId IS NULL OR a.UserId = @userId
              ORDER BY a.Id DESC",
            new { Limit = Math.Clamp(limit, 1, 100), userId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
