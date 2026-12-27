using ReelManager.Contracts.Database;

namespace ReelManager.Services.Inventory;

internal static class StockGuard
{
    internal static async Task<bool> ValidLocationAsync(IDbTransactionScope scope, long warehouseId, long? locationId)
    {
        return await scope.Connection.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM Warehouses w WITH (HOLDLOCK)
              WHERE w.Id = @warehouseId AND w.IsActive = 1 AND (@locationId IS NULL OR EXISTS (
                SELECT 1 FROM StorageLocations l WITH (HOLDLOCK)
                WHERE l.Id = @locationId AND l.WarehouseId = w.Id AND l.IsActive = 1))",
            new { warehouseId, locationId }, scope.Transaction) == 1;
    }

    /// <summary>Joins alias r (Reels) to material that is neither expired nor past its floor life.</summary>
    internal const string Usable = "JOIN vw_ReelUsability u ON u.ReelId = r.Id AND u.IsExpired = 0 AND u.IsFloorLifeExceeded = 0";

    internal static Task RecordAsync(IDbTransactionScope scope, dynamic reel, string type, int quantity, int before, long warehouseId, long? locationId,
        string referenceType, long? referenceId, string reason, string? notes, long? userId, DateTime now) =>
        SqlMapper.ExecuteAsync(scope.Connection,
            @"INSERT INTO StockMovements (MovementNumber, ComponentId, ReelId, WarehouseId, StorageLocationId, MovementType, Quantity, QuantityBefore, QuantityAfter,
                  UnitCost, Currency, ReferenceType, ReferenceId, Reason, Notes, PerformedBy, CreatedAt)
              VALUES (@number, @component, @reelId, @warehouseId, @locationId, @type, @quantity, @before, @after, @cost, @currency,
                  @referenceType, @referenceId, @reason, @notes, @userId, @now)",
            new
            {
                number = SecurityHelper.GenerateCode("MOV", 5), component = (long)reel.ComponentId, reelId = (long)reel.Id, warehouseId, locationId, type, quantity,
                before, after = before + quantity, cost = Convert.ToDecimal(reel.UnitCost), currency = (string)reel.Currency,
                referenceType, referenceId, reason, notes, userId, now
            }, scope.Transaction);

    internal static string Fingerprint<T>(string operation, T request, long? actor) =>
        SecurityHelper.Sha256Hex(JsonSerializer.Serialize(new { operation, actor, request }, JsonDefaults.Web));
}
