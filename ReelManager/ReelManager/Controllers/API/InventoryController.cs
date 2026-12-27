using ReelManager.DTOs;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Inventory;

namespace ReelManager.Controllers.API;

[Route("api/warehouses")]
public sealed class WarehousesController : BaseApiController
{
    private readonly InventoryService _inventory;
    public WarehousesController(InventoryService inventory) => _inventory = inventory;

    [HttpGet]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _inventory.ListWarehousesAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Create([FromBody] SaveWarehouseRequest req, CancellationToken ct) => FromResult(await _inventory.CreateWarehouseAsync(req, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveWarehouseRequest req, CancellationToken ct) => FromResult(await _inventory.SaveWarehouseAsync(id, req, ct));

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => FromResult(await _inventory.DeleteWarehouseAsync(id, ct));
}

[Route("api/locations")]
public sealed class LocationsController : BaseApiController
{
    private readonly InventoryService _inventory;
    public LocationsController(InventoryService inventory) => _inventory = inventory;

    [HttpGet]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> List([FromQuery] long? warehouseId, CancellationToken ct) => FromResult(await _inventory.ListLocationsAsync(warehouseId, ct));

    [HttpPost]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Create([FromBody] SaveLocationRequest req, CancellationToken ct) => FromResult(await _inventory.CreateLocationAsync(req, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveLocationRequest req, CancellationToken ct) => FromResult(await _inventory.UpdateLocationAsync(id, req, ct));

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.WarehousesManage)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => FromResult(await _inventory.DeleteLocationAsync(id, ct));
}

[Route("api/inventory")]
public sealed class InventoryController : BaseApiController
{
    private readonly InventoryService _inventory;
    public InventoryController(InventoryService inventory) => _inventory = inventory;

    [HttpGet]
    [HttpGet("summary")]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> Summary([FromQuery] long? warehouseId, CancellationToken ct) => FromResult(await _inventory.GetInventorySummaryAsync(warehouseId, ct));

    [HttpGet("balances")]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> Balances([FromQuery] PagedRequest page, [FromQuery] long? warehouseId, [FromQuery] bool lowStockOnly, CancellationToken ct) =>
        FromResult(await _inventory.ListBalancesAsync(page, warehouseId, lowStockOnly, ct));
}

[Route("api/stock")]
public sealed class StockMovementsController : BaseApiController
{
    private readonly InventoryService _inventory;
    public StockMovementsController(InventoryService inventory) => _inventory = inventory;

    [HttpPost("in")]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> StockIn([FromBody] StockOperationRequest req, CancellationToken ct) => FromResult(await _inventory.StockInAsync(req, CurrentUserId, ct));

    [HttpPost("out")]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> StockOut([FromBody] StockOperationRequest req, CancellationToken ct) => FromResult(await _inventory.StockOutAsync(req, CurrentUserId, ct));

    [HttpPost("adjust")]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> Adjust([FromBody] StockAdjustRequest req, CancellationToken ct) => FromResult(await _inventory.AdjustStockAsync(req, CurrentUserId, ct));

    [HttpGet("movements")]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> Movements([FromQuery] MovementFilter filter, CancellationToken ct) =>
        FromResult(await _inventory.ListMovementsAsync(filter, ct));

    [HttpGet("reservations")]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> ListReservations([FromQuery] string? status, CancellationToken ct) => FromResult(await _inventory.ListReservationsAsync(status, ct));

    [HttpPost("reservations")]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> Reserve([FromBody] ReserveStockRequest req, CancellationToken ct) => FromResult(await _inventory.ReserveStockAsync(req, CurrentUserId, ct));

    [HttpPost("reservations/{id:long}/release")]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> Release(long id, CancellationToken ct) => FromResult(await _inventory.ReleaseReservationAsync(id, ct));

    [HttpGet("counts")]
    [RequirePermission(Permissions.InventoryView)]
    public async Task<IActionResult> ListCounts(CancellationToken ct) => FromResult(await _inventory.ListStockCountsAsync(ct));

    [HttpPost("counts")]
    [RequirePermission(Permissions.InventoryCount)]
    public async Task<IActionResult> CreateCount([FromBody] CreateStockCountRequest req, CancellationToken ct) => FromResult(await _inventory.CreateStockCountAsync(req, CurrentUserId, ct));

    [HttpPost("counts/{id:long}/cancel")]
    [RequirePermission(Permissions.InventoryCount)]
    public async Task<IActionResult> CancelCount(long id, CancellationToken ct) => FromResult(await _inventory.CancelCountAsync(id, CurrentUserId, ct));

    [HttpGet("counts/{id:long}/items")]
    [RequirePermission(Permissions.InventoryCount)]
    public async Task<IActionResult> Items(long id, CancellationToken ct) => FromResult(await _inventory.CountItemsAsync(id, ct));

    [HttpPost("counts/{id:long}/items")]
    [RequirePermission(Permissions.InventoryCount)]
    [RequirePermission(Permissions.InventoryOperate)]
    public async Task<IActionResult> Count(long id, [FromBody] SubmitStockCountItemsRequest req, CancellationToken ct) =>
        FromResult(await _inventory.SubmitCountAsync(id, req, CurrentUserId, ct));
}
