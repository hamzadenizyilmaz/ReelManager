using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.BOM;
using ReelManager.Services.Production;
using ReelManager.Services.Purchasing;

namespace ReelManager.Controllers.API;

[Route("api/projects")]
public sealed class ProjectsController : BaseApiController
{
    private readonly EngineeringService _eng;
    public ProjectsController(EngineeringService eng) => _eng = eng;

    [HttpGet]
    [RequirePermission(Permissions.ProjectsView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _eng.ListProjectsAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ProjectsManage)]
    public async Task<IActionResult> Create([FromBody] SaveProjectRequest req, CancellationToken ct) => FromResult(await _eng.CreateProjectAsync(req, CurrentUserId, ct));
}

[Route("api/bom")]
public sealed class BomController : BaseApiController
{
    private readonly EngineeringService _eng;
    public BomController(EngineeringService eng) => _eng = eng;

    [HttpGet]
    [RequirePermission(Permissions.ProjectsView)]
    public async Task<IActionResult> List([FromQuery] long? projectId, CancellationToken ct) => FromResult(await _eng.ListBomsAsync(projectId, ct));

    [HttpPost]
    [RequirePermission(Permissions.BomManage)]
    public async Task<IActionResult> Create([FromBody] CreateBomRequest req, CancellationToken ct) => FromResult(await _eng.CreateBomAsync(req, CurrentUserId, ct));

    [HttpGet("{id:long}/requirements")]
    [HttpGet("{id:long}/cost")]
    [HttpGet("{id:long}/validate")]
    [RequirePermission(Permissions.ProjectsView)]
    public async Task<IActionResult> Requirements(long id, [FromQuery] int quantity = 1, CancellationToken ct = default) =>
        FromResult(await _eng.CalculateBomRequirementsAsync(id, quantity, ct));
}

[Route("api/production")]
public sealed class ProductionController : BaseApiController
{
    private readonly ProductionService _prod;
    public ProductionController(ProductionService prod) => _prod = prod;

    [HttpGet("orders")]
    [RequirePermission(Permissions.ProductionView)]
    public async Task<IActionResult> ListOrders(CancellationToken ct) => FromResult(await _prod.ListOrdersAsync(ct));

    [HttpPost("orders")]
    [RequirePermission(Permissions.ProductionManage)]
    public async Task<IActionResult> CreateOrder([FromBody] CreateProductionOrderRequest req, CancellationToken ct) => FromResult(await _prod.CreateOrderAsync(req, CurrentUserId, ct));

    [HttpPost("orders/{id:long}/complete")]
    [RequirePermission(Permissions.ProductionManage)]
    public async Task<IActionResult> CompleteOrder(long id, [FromBody] CompleteProductionRequest req, CancellationToken ct) => FromResult(await _prod.CompleteOrderAsync(id, req, CurrentUserId, ct));

    [HttpPost("orders/{id:long}/cancel")]
    [RequirePermission(Permissions.ProductionManage)]
    public async Task<IActionResult> CancelOrder(long id, CancellationToken ct) => FromResult(await _prod.CancelOrderAsync(id, ct));
}

[Route("api/suppliers")]
public sealed class SuppliersController : BaseApiController
{
    private readonly ProcurementService _proc;
    public SuppliersController(ProcurementService proc) => _proc = proc;

    [HttpGet]
    [RequirePermission(Permissions.ProcurementView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _proc.ListSuppliersAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Create([FromBody] SaveSupplierRequest req, CancellationToken ct) => FromResult(await _proc.CreateSupplierAsync(req, ct));
}

[Route("api/purchase-orders")]
public sealed class PurchaseOrdersController : BaseApiController
{
    private readonly ProcurementService _proc;
    public PurchaseOrdersController(ProcurementService proc) => _proc = proc;

    [HttpGet]
    [RequirePermission(Permissions.ProcurementView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _proc.ListPurchaseOrdersAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderRequest req, CancellationToken ct) => FromResult(await _proc.CreatePurchaseOrderAsync(req, CurrentUserId, ct));
}

[Route("api/goods-receipts")]
public sealed class GoodsReceiptsController : BaseApiController
{
    private readonly ProcurementService _proc;
    public GoodsReceiptsController(ProcurementService proc) => _proc = proc;

    [HttpPost]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Receive([FromBody] ReceiveGoodsRequest req, CancellationToken ct) => FromResult(await _proc.ReceiveGoodsAsync(req, CurrentUserId, ct));
}
