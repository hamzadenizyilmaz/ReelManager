using System.Globalization;
using ReelManager.Contracts.Database;
using ReelManager.DTOs;
using ReelManager.Services.Inventory;

namespace ReelManager.Services.Components;

public sealed class ComponentImportService(ITransactionManager transactions) : BaseService
{
    private static readonly string[] Columns = "SKU,MPN,Name,Category,Manufacturer,Package,Mounting,UnitCost,Currency,MinStock,TotalQty,AvailableQty".Split(',');

    public async Task<ServiceResult<object>> ImportAsync(IFormFile file, long warehouseId, long? userId, CancellationToken ct)
    {
        var rows = SpreadsheetReader.Read(file, Columns);
        if (rows is null) return Failure<object>("IMPORT_FORMAT", "Invalid file.", 400);

        await using var scope = await transactions.BeginAsync(ct: ct);
        if (!await StockGuard.ValidLocationAsync(scope, warehouseId, null))
            return Failure<object>("INVALID_LOCATION", "Choose an active warehouse.", 422);
        for (var index = 1; index < rows.Count; index++)
        {
            ct.ThrowIfCancellationRequested();
            var fields = rows[index].Select(field => field.Trim()).ToArray();
            var invalid = Failure<object>("IMPORT_ROW", "Invalid row.", 422, [(index + 1).ToString(CultureInfo.InvariantCulture)]);
            if (fields.Length != Columns.Length || fields.Any(f => f.Length > 191) ||
                fields.Take(4).Any(string.IsNullOrWhiteSpace) || fields[6].Length == 0 ||
                !decimal.TryParse(fields[7], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var cost) ||
                cost < 0 || cost >= 100000000000000m || decimal.Round(cost, 4) != cost ||
                fields[8].Length != 3 || !fields[8].All(char.IsAsciiLetter) ||
                !int.TryParse(fields[9], out var minimum) || minimum < 0 ||
                !int.TryParse(fields[10], out var quantity) || quantity < 0 ||
                !int.TryParse(fields[11], out var available) || available != quantity) return invalid;

            var lookup = await scope.Connection.QuerySingleAsync<(long? Category, long? Manufacturer, long? Package, int Existing)>(
                @"SELECT (SELECT MIN(Id) FROM Categories WHERE NameEn = @category HAVING COUNT(*) = 1),
                         (SELECT MIN(Id) FROM Manufacturers WHERE Name = @manufacturer HAVING COUNT(*) = 1),
                         (SELECT MIN(Id) FROM Packages WHERE Name = @package HAVING COUNT(*) = 1),
                         (SELECT COUNT(*) FROM Components WITH (UPDLOCK,HOLDLOCK) WHERE Sku = @sku OR InternalPartNumber = @sku)",
                new { category = fields[3], manufacturer = fields[4], package = fields[5], sku = fields[0] }, scope.Transaction);
            if (!lookup.Category.HasValue || lookup.Existing != 0 ||
                (fields[4].Length > 0 && !lookup.Manufacturer.HasValue) ||
                (fields[5].Length > 0 && !lookup.Package.HasValue)) return invalid;

            var component = new SaveComponentRequest
            {
                Sku = fields[0], ManufacturerPartNumber = fields[1], Name = fields[2],
                CategoryId = lookup.Category.Value, ManufacturerId = lookup.Manufacturer, PackageId = lookup.Package,
                MountingType = fields[6], UnitCost = cost, Currency = fields[8].ToUpperInvariant(), MinimumStock = minimum
            };
            if (await ComponentService.IsDuplicateAsync(scope, component, null)) return invalid;
            var id = await ComponentService.InsertAsync(scope, component);
            if (quantity == 0) continue;
            var result = await InventoryService.ApplyStockInAsync(scope, new StockOperationRequest
            {
                ComponentId = id, WarehouseId = warehouseId, Quantity = quantity,
                UnitCost = cost, Currency = component.Currency, ReferenceType = "Import"
            }, userId);
            if (!result.Succeeded) return invalid;
        }
        await scope.CommitAsync(ct);
        return Created<object>(new { Imported = rows.Count - 1 });
    }
}
