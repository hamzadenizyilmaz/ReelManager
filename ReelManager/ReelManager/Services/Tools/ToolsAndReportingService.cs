using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using QRCoder;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Tools;

public sealed class SaveLabelTemplateRequest
{
    [Required, MaxLength(191)] public string Name { get; set; } = string.Empty;
    /// <summary>Reel, Component or Location.</summary>
    [Required] public string TargetType { get; set; } = "Reel";
    public decimal WidthMm { get; set; } = 50;
    public decimal HeightMm { get; set; } = 25;
    public int Dpi { get; set; } = 203;
    [Required, MaxLength(8000)] public string ZplTemplate { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed partial class ToolsAndReportingService(IDbConnectionFactory dbFactory, IOptionsMonitor<ReportingOptions> reporting) : BaseService
{
    private readonly IDbConnectionFactory _dbFactory = dbFactory;
    private readonly IOptionsMonitor<ReportingOptions> _reporting = reporting;

    public async Task<ServiceResult<object>> LookupBarcodeAsync(string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return Failure<object>("EMPTY_CODE", "Barcode or QR value is required.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var q = code.Trim();

        // Part numbers repeat across manufacturers and location codes across labels. Exact codes come first, all candidates are returned.
        var reels = (await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (20) r.Id, r.ReelCode, r.Barcode, r.ComponentId, r.StockForm, r.LotNumber, r.DateCode, r.CurrentQuantity, r.AvailableQuantity, r.ReservedQuantity,
                     r.Status, r.MslLevel, r.ExpirationDate, c.Name AS ComponentName, c.ManufacturerPartNumber, c.Sku, w.Name AS WarehouseName, l.Code AS LocationCode
              FROM Reels r
              INNER JOIN Components c ON c.Id = r.ComponentId
              INNER JOIN Warehouses w ON w.Id = r.WarehouseId
              LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE r.ReelCode = @Q OR r.Barcode = @Q OR r.QrCode = @Q
              ORDER BY CASE WHEN r.ReelCode = @Q THEN 0 WHEN r.Barcode = @Q THEN 1 ELSE 2 END, r.Id", new { Q = q }, cancellationToken: ct))).ToList();
        if (reels.Count > 0) return Match("Reel", reels);

        var parts = (await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (20) c.Id, c.Sku, c.ManufacturerPartNumber, c.Name, c.Barcode, c.Status, m.Name AS ManufacturerName,
                     COALESCE(s.TotalQuantity, 0) AS TotalQuantity, COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity
              FROM Components c LEFT JOIN Manufacturers m ON m.Id = c.ManufacturerId LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
              WHERE c.Sku = @Q OR c.Barcode = @Q OR c.QrCode = @Q OR c.ManufacturerPartNumber = @Q
              ORDER BY CASE WHEN c.Status = N'Archived' THEN 1 ELSE 0 END, CASE WHEN c.Sku = @Q THEN 0 WHEN c.Barcode = @Q THEN 1 ELSE 2 END, c.Id",
            new { Q = q }, cancellationToken: ct))).ToList();
        if (parts.Count > 0) return Match("Component", parts);

        var places = (await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (20) l.Id, l.Code, l.Name, l.LocationType, l.IsActive, w.Name AS WarehouseName,
                     (SELECT COUNT(*) FROM Reels r WHERE r.StorageLocationId = l.Id AND r.CurrentQuantity > 0) AS ReelCount
              FROM StorageLocations l INNER JOIN Warehouses w ON w.Id = l.WarehouseId WHERE l.Code = @Q OR l.QrCode = @Q ORDER BY l.Id",
            new { Q = q }, cancellationToken: ct))).ToList();
        if (places.Count > 0) return Match("Location", places);

        return Failure<object>("NOT_FOUND", $"No reel, component, or location matched '{q}'.", 404);
    }

    private static ServiceResult<object> Match(string type, List<dynamic> items) =>
        Success<object>(new { MatchType = type, Item = (object)items[0], Matches = items, items.Count });

    public byte[] GenerateQrPng(string content, int pixelsPerModule = 6)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(Math.Clamp(pixelsPerModule, 2, 20));
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListLabelTemplatesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT * FROM LabelTemplates ORDER BY IsDefault DESC, Name")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    private static readonly Dictionary<string, (string Sql, string[] Fields)> LabelSources = new(StringComparer.Ordinal)
    {
        ["Reel"] = (@"SELECT r.ReelCode AS Code, r.ReelCode AS reelCode, r.CurrentQuantity AS quantity, r.LotNumber AS lotNumber, r.DateCode AS dateCode, r.MslLevel AS mslLevel,
                          c.Name AS name, c.ManufacturerPartNumber AS mpn, c.Sku AS sku, p.Name AS package, w.Name AS warehouse, l.Code AS location
                      FROM Reels r JOIN Components c ON c.Id = r.ComponentId JOIN Warehouses w ON w.Id = r.WarehouseId
                      LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId LEFT JOIN Packages p ON p.Id = c.PackageId WHERE r.Id = @id",
            ["reelCode", "quantity", "lotNumber", "dateCode", "mslLevel", "name", "mpn", "sku", "package", "warehouse", "location"]),
        ["Component"] = ("SELECT c.Sku AS Code, c.Sku AS sku, c.ManufacturerPartNumber AS mpn, c.Name AS name, p.Name AS package FROM Components c LEFT JOIN Packages p ON p.Id = c.PackageId WHERE c.Id = @id",
            ["sku", "mpn", "name", "package"]),
        ["Location"] = ("SELECT l.Code AS Code, l.Code AS code, l.Name AS name, w.Name AS warehouse FROM StorageLocations l JOIN Warehouses w ON w.Id = l.WarehouseId WHERE l.Id = @id",
            ["code", "name", "warehouse"])
    };

    public async Task<ServiceResult<object>> RenderZplAsync(string target, long id, long? templateId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var (sql, fields) = LabelSources[target];
        if (await conn.QuerySingleOrDefaultAsync(new CommandDefinition(sql, new { id }, cancellationToken: ct)) is not IDictionary<string, object?> row)
            return Failure<object>("NOT_FOUND", target + " not found.", 404);
        var template = await conn.QueryFirstOrDefaultAsync<(string? Zpl, int Width, int Height, int Dpi)>(new CommandDefinition(
            @"SELECT TOP (1) ZplTemplate, CONVERT(INT, WidthMm), CONVERT(INT, HeightMm), Dpi FROM LabelTemplates
              WHERE TargetType = @target AND (@templateId IS NULL OR Id = @templateId) ORDER BY IsDefault DESC, Id", new { target, templateId }, cancellationToken: ct));
        if (template.Zpl is null) return Failure<object>("NOT_FOUND", target + " template not found.", 404);
        return Success<object>(new { Target = target, Id = id, ReelCode = (string)row["Code"]!, Zpl = Render(template.Zpl, fields.ToDictionary(f => f, f => Convert.ToString(row[f], global::System.Globalization.CultureInfo.InvariantCulture))),
            WidthMm = template.Width, HeightMm = template.Height, template.Dpi });
    }

    // ^, ~ and braces are ZPL or template syntax. A lot number must never be able to add printer commands.
    internal static string Render(string template, IReadOnlyDictionary<string, string?> values) => FieldRegex().Replace(template, match =>
        values.TryGetValue(match.Groups[1].Value, out var value)
            ? string.IsNullOrEmpty(value) ? "-" : string.Concat(value.Select(c => c is '^' or '~' or '{' or '}' || char.IsControl(c) ? ' ' : c)) : "-");

    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex FieldRegex();

    public async Task<ServiceResult<long>> SaveLabelTemplateAsync(long? id, SaveLabelTemplateRequest req, CancellationToken ct)
    {
        var zpl = req.ZplTemplate.Trim();
        if (!LabelSources.TryGetValue(req.TargetType, out var source) || req.WidthMm is < 10 or > 300 || req.HeightMm is < 5 or > 500 || req.Dpi is not (203 or 300 or 600) ||
            !zpl.StartsWith("^XA", StringComparison.Ordinal) || !zpl.EndsWith("^XZ", StringComparison.Ordinal) || zpl.IndexOf("^XA", 3, StringComparison.Ordinal) >= 0 ||
            FieldRegex().Matches(zpl).Any(m => !source.Fields.Contains(m.Groups[1].Value)))
            return Failure<long>("LABEL_TEMPLATE", "Check size, resolution, ^XA/^XZ and field names.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var args = new { id, Name = req.Name.Trim(), req.TargetType, req.WidthMm, req.HeightMm, req.Dpi, zpl, req.IsDefault, fields = JsonSerializer.Serialize(new { fields = source.Fields }) };
        var created = id is null;
        if (created)
            id = await conn.ExecuteScalarAsync<long>(
                @"INSERT INTO LabelTemplates (Name, TargetType, WidthMm, HeightMm, Dpi, TemplateJson, ZplTemplate, IsDefault, CreatedAt, UpdatedAt) OUTPUT INSERTED.Id
                  VALUES (@Name, @TargetType, @WidthMm, @HeightMm, @Dpi, @fields, @zpl, 0, SYSUTCDATETIME(), SYSUTCDATETIME())", args, tx);
        else if (await conn.ExecuteAsync(
            @"UPDATE LabelTemplates SET Name = @Name, TargetType = @TargetType, WidthMm = @WidthMm, HeightMm = @HeightMm, Dpi = @Dpi, ZplTemplate = @zpl, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id", args, tx) != 1)
            return Failure<long>("NOT_FOUND", "Template not found.", 404);
        if (req.IsDefault)
            await conn.ExecuteAsync("UPDATE LabelTemplates SET IsDefault = CASE WHEN Id = @id THEN 1 ELSE 0 END WHERE TargetType = @TargetType", new { id, req.TargetType }, tx);
        await tx.CommitAsync(ct);
        return created ? Created(id!.Value, "Template created.") : Success(id!.Value, "Template updated.");
    }

    public async Task<ServiceResult> DeleteLabelTemplateAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var isDefault = await conn.ExecuteScalarAsync<bool?>("SELECT IsDefault FROM LabelTemplates WHERE Id = @id", new { id });
        if (isDefault is null) return Failure("NOT_FOUND", "Template not found.", 404);
        if (isDefault.Value) return Failure("INVALID_STATE", "The default template cannot be deleted.", 409);
        await conn.ExecuteAsync("DELETE FROM LabelTemplates WHERE Id = @id AND IsDefault = 0", new { id });
        return Success("Template deleted.");
    }

    public async Task<ServiceResult<(byte[] Bytes, string ContentType, string FileName)>> ExportComponentsAsync(string format, CancellationToken ct)
    {
        var fmt = format.Trim().ToLowerInvariant();
        if (fmt is not ("csv" or "xlsx" or "json")) return Failure<(byte[], string, string)>("EXPORT_FORMAT", "Unknown export format.", 400);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<dynamic>(
            @"SELECT TOP (@limit) c.Sku, c.ManufacturerPartNumber, c.Name, cat.NameEn AS Category, m.Name AS Manufacturer,
                     pkg.Name AS Package, c.MountingType, c.UnitCost, c.Currency, c.MinimumStock,
                     COALESCE(s.TotalQuantity, 0) AS TotalQuantity, COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity
              FROM Components c
              INNER JOIN Categories cat ON cat.Id = c.CategoryId
              LEFT JOIN Manufacturers m ON m.Id = c.ManufacturerId
              LEFT JOIN Packages pkg ON pkg.Id = c.PackageId
              LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
              WHERE c.Status != 'Archived'
              ORDER BY c.Sku", new { limit = MaximumRows + 1 })).ToList();
        if (rows.Count > MaximumRows) return Failure<(byte[], string, string)>("EXPORT_LIMIT", "Too many rows.", 422);

        if (fmt == "json")
        {
            var json = JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true });
            return Success((Encoding.UTF8.GetBytes(json), "application/json", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.json"));
        }

        if (fmt == "xlsx")
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Components");
            var headers = new[] { "SKU", "MPN", "Name", "Category", "Manufacturer", "Package", "Mounting", "UnitCost", "Currency", "MinStock", "TotalQty", "AvailableQty" };
            for (var c = 0; c < headers.Length; c++)
            {
                ws.Cell(1, c + 1).Value = headers[c];
                ws.Cell(1, c + 1).Style.Font.Bold = true;
            }
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var rowIdx = i + 2;
                ws.Cell(rowIdx, 1).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.Sku);
                ws.Cell(rowIdx, 2).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.ManufacturerPartNumber);
                ws.Cell(rowIdx, 3).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.Name);
                ws.Cell(rowIdx, 4).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.Category);
                ws.Cell(rowIdx, 5).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.Manufacturer);
                ws.Cell(rowIdx, 6).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.Package);
                ws.Cell(rowIdx, 7).Value = SecurityHelper.SanitizeSpreadsheetCell((string?)r.MountingType);
                ws.Cell(rowIdx, 8).Value = Convert.ToDecimal(r.UnitCost);
                ws.Cell(rowIdx, 9).Value = (string?)r.Currency ?? "USD";
                ws.Cell(rowIdx, 10).Value = Convert.ToInt32(r.MinimumStock);
                ws.Cell(rowIdx, 11).Value = Convert.ToInt64(r.TotalQuantity);
                ws.Cell(rowIdx, 12).Value = Convert.ToInt64(r.AvailableQuantity);
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Success((ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.xlsx"));
        }

        var bytes = Csv.Write(["SKU", "MPN", "Name", "Category", "Manufacturer", "Package", "Mounting", "UnitCost", "Currency", "MinStock", "TotalQty", "AvailableQty"],
            rows.Select(r => ((IDictionary<string, object?>)r).Values.Select(v => Convert.ToString(v, global::System.Globalization.CultureInfo.InvariantCulture))));
        return Success((bytes, "text/csv; charset=utf-8", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.csv"));
    }

    private int MaximumRows => Math.Clamp(_reporting.CurrentValue.MaximumExportRows, 100, 1_000_000);

    public async Task<ServiceResult<(byte[] Bytes, string FileName)>> ExportReportAsync(string reportType, CancellationToken ct)
    {
        var (type, rows) = await QueryReportAsync(reportType, ct);
        if (rows is null) return Failure<(byte[], string)>("NOT_FOUND", "Unknown report.", 404);
        if (rows.Count > MaximumRows) return Failure<(byte[], string)>("EXPORT_LIMIT", "Too many rows.", 422);
        var table = rows.Cast<IDictionary<string, object?>>().ToList();
        return Success((Csv.Write(table.FirstOrDefault()?.Keys ?? [], table.Select(r => r.Values.Select(v => v is DateTime d ? d.ToString("yyyy-MM-dd", global::System.Globalization.CultureInfo.InvariantCulture)
            : Convert.ToString(v, global::System.Globalization.CultureInfo.InvariantCulture)))), $"reelmanager-{type}-{DateTime.UtcNow:yyyyMMdd}.csv"));
    }

    public async Task<ServiceResult<object>> GenerateReportAsync(string reportType, CancellationToken ct)
    {
        var (type, rows) = await QueryReportAsync(reportType, ct);
        return rows is null ? Failure<object>("NOT_FOUND", "Unknown report.", 404)
            : Success<object>(new { ReportType = type, GeneratedAtUtc = DateTime.UtcNow, TotalRows = rows.Count, Rows = rows.Take(1000) });
    }

    private async Task<(string Type, List<dynamic>? Rows)> QueryReportAsync(string reportType, CancellationToken ct)
    {
        var type = reportType.Trim().ToLowerInvariant();
        var sql = type switch
        {
            "valuation" => @"SELECT w.Name AS Warehouse, r.Currency, COUNT(*) AS Reels, SUM(CONVERT(BIGINT, r.CurrentQuantity)) AS TotalQty, SUM(r.CurrentQuantity * r.UnitCost) AS TotalValue
                  FROM Warehouses w JOIN Reels r ON r.WarehouseId = w.Id AND r.Status <> N'Archived' AND r.CurrentQuantity > 0
                  GROUP BY w.Id, w.Name, r.Currency ORDER BY w.Name, r.Currency",
            "low-stock" => "SELECT TOP (@limit) Sku, ManufacturerPartNumber, Name, AvailableQuantity, ReservedQuantity, MinimumStock, ReorderLevel FROM vw_LowStockComponents ORDER BY AvailableQuantity, Sku",
            "expiring" => @"SELECT TOP (@limit) r.ReelCode, c.ManufacturerPartNumber, c.Name AS ComponentName, r.LotNumber, r.CurrentQuantity, r.ExpirationDate, r.MslLevel, w.Name AS WarehouseName
                  FROM Reels r INNER JOIN Components c ON c.Id = r.ComponentId INNER JOIN Warehouses w ON w.Id = r.WarehouseId
                  WHERE r.ExpirationDate IS NOT NULL AND r.CurrentQuantity > 0 AND r.Status <> N'Archived' ORDER BY r.ExpirationDate, r.Id",
            "summary" => @"SELECT TOP (@limit) Sku, ManufacturerPartNumber, Name, TotalQuantity, AvailableQuantity, ReservedQuantity, QuarantineQuantity, BlockedQuantity, MinimumStock
                  FROM vw_ComponentStockSummary ORDER BY Name, Sku",
            "movements" => @"SELECT TOP (@limit) m.MovementNumber, m.CreatedAt, m.MovementType, c.ManufacturerPartNumber, r.ReelCode, w.Name AS WarehouseName, m.Quantity, m.QuantityBefore, m.QuantityAfter,
                      m.UnitCost, m.Currency, m.Reason, u.Username
                  FROM StockMovements m JOIN Components c ON c.Id = m.ComponentId JOIN Warehouses w ON w.Id = m.WarehouseId LEFT JOIN Reels r ON r.Id = m.ReelId LEFT JOIN Users u ON u.Id = m.PerformedBy
                  WHERE m.CreatedAt > DATEADD(DAY, -90, SYSUTCDATETIME()) ORDER BY m.Id DESC",
            _ => null
        };
        if (sql is null) return (type, null);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        return (type, (await conn.QueryAsync(new CommandDefinition(sql, new { limit = MaximumRows + 1 }, commandTimeout: 120, cancellationToken: ct))).ToList());
    }

    public async Task<ServiceResult<object>> SearchExternalProvidersAsync(string? query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return Failure<object>("EMPTY_QUERY", "Search query is required.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        var localMatches = (await conn.QueryAsync(
            $@"SELECT TOP 25 Id, Sku, ManufacturerPartNumber, Name, Description, MountingType, LifecycleStatus, UnitCost, Currency, DatasheetUrl
              FROM Components c
              WHERE Status <> N'Archived' AND {SqlText.Matches("c", "@Q")}
              ORDER BY Name, Id", new { Q = SqlText.Contains(query) })).ToList();

        var providers = (await conn.QueryAsync(
            "SELECT Code, Name, IsEnabled, Priority FROM IntegrationProviders ORDER BY Priority")).ToList();

        return Success<object>(new
        {
            Query = query.Trim(),
            LocalMatches = localMatches,
            ConfiguredProviders = providers,
            Note = "Local matches only. No external distributor was queried."
        });
    }

}
