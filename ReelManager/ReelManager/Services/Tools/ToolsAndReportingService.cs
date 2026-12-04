using System.Text;
using ClosedXML.Excel;
using QRCoder;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Tools;

public sealed class ToolsAndReportingService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;

    public ToolsAndReportingService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task<ServiceResult<object>> LookupBarcodeAsync(string code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return Failure<object>("EMPTY_CODE", "Barcode or QR value is required.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var q = code.Trim();

        var reel = await conn.QuerySingleOrDefaultAsync(
            @"SELECT r.*, c.Name AS ComponentName, c.ManufacturerPartNumber, c.Sku, w.Name AS WarehouseName, l.Code AS LocationCode
              FROM Reels r
              INNER JOIN Components c ON c.Id = r.ComponentId
              INNER JOIN Warehouses w ON w.Id = r.WarehouseId
              LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE r.ReelCode = @Q OR r.Barcode = @Q OR r.QrCode = @Q", new { Q = q });
        if (reel is not null)
            return Success<object>(new { MatchType = "Reel", Item = reel });

        var comp = await conn.QuerySingleOrDefaultAsync(
            "SELECT * FROM Components WHERE Sku = @Q OR Barcode = @Q OR QrCode = @Q OR ManufacturerPartNumber = @Q", new { Q = q });
        if (comp is not null)
            return Success<object>(new { MatchType = "Component", Item = comp });

        var loc = await conn.QuerySingleOrDefaultAsync(
            "SELECT l.*, w.Name AS WarehouseName FROM StorageLocations l INNER JOIN Warehouses w ON w.Id = l.WarehouseId WHERE l.Code = @Q OR l.QrCode = @Q", new { Q = q });
        if (loc is not null)
            return Success<object>(new { MatchType = "Location", Item = loc });

        return Failure<object>("NOT_FOUND", $"No reel, component, or location matched '{q}'.", 404);
    }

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

    public async Task<ServiceResult<object>> RenderZplForReelAsync(long reelId, long? templateId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var reel = await conn.QuerySingleOrDefaultAsync<dynamic>(
            @"SELECT r.ReelCode, r.CurrentQuantity, r.LotNumber, c.Name, c.ManufacturerPartNumber, c.Sku, w.Name AS WarehouseName, l.Code AS LocationCode
              FROM Reels r
              INNER JOIN Components c ON c.Id = r.ComponentId
              INNER JOIN Warehouses w ON w.Id = r.WarehouseId
              LEFT JOIN StorageLocations l ON l.Id = r.StorageLocationId
              WHERE r.Id = @Id", new { Id = reelId });
        if (reel is null) return Failure<object>("NOT_FOUND", "Reel not found.", 404);

        var tpl = templateId.HasValue
            ? await conn.QuerySingleOrDefaultAsync<string>("SELECT ZplTemplate FROM LabelTemplates WHERE Id = @Id", new { Id = templateId.Value })
            : await conn.QueryFirstOrDefaultAsync<string>("SELECT ZplTemplate FROM LabelTemplates WHERE TargetType = 'Reel' ORDER BY IsDefault DESC");

        var zpl = (tpl ?? "^XA^FO20,20^BQN,2,4^FDQA,{{reelCode}}^FS^FO130,20^A0N,22,22^FD{{mpn}}^FS^XZ")
            .Replace("{{reelCode}}", (string)reel.ReelCode)
            .Replace("{{mpn}}", (string)reel.ManufacturerPartNumber)
            .Replace("{{name}}", (string)reel.Name)
            .Replace("{{sku}}", (string)reel.Sku)
            .Replace("{{quantity}}", Convert.ToString(reel.CurrentQuantity) ?? "0")
            .Replace("{{lotNumber}}", (string?)reel.LotNumber ?? "-")
            .Replace("{{warehouse}}", (string)reel.WarehouseName)
            .Replace("{{location}}", (string?)reel.LocationCode ?? "-");

        return Success<object>(new { ReelId = reelId, ReelCode = (string)reel.ReelCode, Zpl = zpl });
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> ExportComponentsAsync(string format, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<dynamic>(
            @"SELECT c.Sku, c.ManufacturerPartNumber, c.Name, cat.NameEn AS Category, m.Name AS Manufacturer,
                     pkg.Name AS Package, c.MountingType, c.UnitCost, c.Currency, c.MinimumStock,
                     COALESCE(s.TotalQuantity, 0) AS TotalQuantity, COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity
              FROM Components c
              INNER JOIN Categories cat ON cat.Id = c.CategoryId
              LEFT JOIN Manufacturers m ON m.Id = c.ManufacturerId
              LEFT JOIN Packages pkg ON pkg.Id = c.PackageId
              LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
              WHERE c.Status != 'Archived'
              ORDER BY c.Sku")).ToList();

        var fmt = format.Trim().ToLowerInvariant();
        if (fmt == "json")
        {
            var json = JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true });
            return (Encoding.UTF8.GetBytes(json), "application/json", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.json");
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
            return (ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        // Default: CSV with UTF-8 BOM + spreadsheet formula injection protection
        var sb = new StringBuilder();
        sb.AppendLine("SKU,MPN,Name,Category,Manufacturer,Package,Mounting,UnitCost,Currency,MinStock,TotalQty,AvailableQty");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape((string?)r.Sku),
                CsvEscape((string?)r.ManufacturerPartNumber),
                CsvEscape((string?)r.Name),
                CsvEscape((string?)r.Category),
                CsvEscape((string?)r.Manufacturer),
                CsvEscape((string?)r.Package),
                CsvEscape((string?)r.MountingType),
                Convert.ToDecimal(r.UnitCost).ToString(global::System.Globalization.CultureInfo.InvariantCulture),
                CsvEscape((string?)r.Currency),
                Convert.ToInt32(r.MinimumStock),
                Convert.ToInt64(r.TotalQuantity),
                Convert.ToInt64(r.AvailableQuantity)));
        }
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var combined = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, combined, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, combined, preamble.Length, body.Length);
        return (combined, "text/csv; charset=utf-8", $"reelmanager-components-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    public async Task<ServiceResult<object>> GenerateReportAsync(string reportType, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var type = reportType.Trim().ToLowerInvariant();
        object data = type switch
        {
            "valuation" => (await conn.QueryAsync(
                @"SELECT w.Name AS Warehouse, COUNT(r.Id) AS Reels, COALESCE(SUM(r.CurrentQuantity), 0) AS TotalQty,
                         COALESCE(SUM(r.CurrentQuantity * r.UnitCost), 0) AS TotalValue
                  FROM Warehouses w LEFT JOIN Reels r ON r.WarehouseId = w.Id AND r.Status = 'Active'
                  GROUP BY w.Id, w.Name")).ToList(),
            "low-stock" => (await conn.QueryAsync("SELECT * FROM vw_LowStockComponents ORDER BY AvailableQuantity ASC")).ToList(),
            "expiring" => (await conn.QueryAsync(
                @"SELECT r.ReelCode, c.Name AS ComponentName, c.ManufacturerPartNumber, r.CurrentQuantity, r.ExpirationDate, r.MslLevel, w.Name AS WarehouseName
                  FROM Reels r INNER JOIN Components c ON c.Id = r.ComponentId INNER JOIN Warehouses w ON w.Id = r.WarehouseId
                  WHERE r.ExpirationDate IS NOT NULL AND r.CurrentQuantity > 0 ORDER BY r.ExpirationDate ASC")).ToList(),
            _ => (await conn.QueryAsync("SELECT * FROM vw_ComponentStockSummary ORDER BY Name")).ToList()
        };

        return Success<object>(new { ReportType = type, GeneratedAtUtc = DateTime.UtcNow, Rows = data });
    }

    public async Task<ServiceResult<object>> SearchExternalProvidersAsync(string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return Failure<object>("EMPTY_QUERY", "Search query is required.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        var localMatches = (await conn.QueryAsync(
            @"SELECT TOP 25 Id, Sku, ManufacturerPartNumber, Name, Description, MountingType, LifecycleStatus, UnitCost, Currency, DatasheetUrl
              FROM Components
              WHERE ManufacturerPartNumber LIKE @Q OR Name LIKE @Q OR Sku LIKE @Q
              ORDER BY Name ASC", new { Q = $"%{query.Trim()}%" })).ToList();

        var providers = (await conn.QueryAsync(
            "SELECT Code, Name, IsEnabled, Priority FROM IntegrationProviders ORDER BY Priority")).ToList();

        return Success<object>(new
        {
            Query = query.Trim(),
            LocalMatches = localMatches,
            ConfiguredProviders = providers,
            Note = "External distributor APIs (Nexar, DigiKey, Mouser, LCSC, Farnell, RS) require valid API credentials configured under Integrations."
        });
    }

    private static string CsvEscape(string? val)
    {
        var safe = SecurityHelper.SanitizeSpreadsheetCell(val);
        if (safe.Contains(',') || safe.Contains('"') || safe.Contains('\n'))
            return $"\"{safe.Replace("\"", "\"\"")}\"";
        return safe;
    }
}
