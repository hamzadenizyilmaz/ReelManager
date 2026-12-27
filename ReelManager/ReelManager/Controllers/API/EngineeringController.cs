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

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ProjectsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveProjectRequest req, CancellationToken ct) => FromResult(await _eng.UpdateProjectAsync(id, req, ct));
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

    [HttpPost("import")]
    [RequirePermission(Permissions.BomManage)]
    [RequirePermission(Permissions.ToolsImport)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2200000)]
    public async Task<IActionResult> Import(IFormFile file, [FromForm] long projectId, [FromForm] string name, CancellationToken ct)
    {
        var result = await _eng.ImportBomAsync(file, projectId, name, CurrentUserId, ct);
        return FromResult(result);
    }

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ProjectsView)]
    public async Task<IActionResult> Get(long id, [FromQuery] long? revisionId, CancellationToken ct) => FromResult(await _eng.GetBomAsync(id, revisionId, ct));

    [HttpPost("{id:long}/revisions")]
    [RequirePermission(Permissions.BomManage)]
    public async Task<IActionResult> CreateRevision(long id, [FromBody] CreateRevisionRequest req, CancellationToken ct) =>
        FromResult(await _eng.CreateRevisionAsync(id, req, CurrentUserId, ct));

    [HttpPost("{id:long}/revisions/{revisionId:long}/activate")]
    [RequirePermission(Permissions.BomManage)]
    public async Task<IActionResult> ActivateRevision(long id, long revisionId, CancellationToken ct) => FromResult(await _eng.ActivateRevisionAsync(id, revisionId, ct));

    [HttpGet("{id:long}/compare")]
    [RequirePermission(Permissions.ProjectsView)]
    public async Task<IActionResult> Compare(long id, [FromQuery] long from, [FromQuery] long to, CancellationToken ct) => FromResult(await _eng.CompareRevisionsAsync(id, from, to, ct));

    [HttpGet("{id:long}/export")]
    [RequirePermission(Permissions.ProjectsView)]
    [RequirePermission(Permissions.ToolsExport)]
    public async Task<IActionResult> Export(long id, [FromQuery] long? revisionId, CancellationToken ct)
    {
        var result = await _eng.ExportBomAsync(id, revisionId, ct);
        return result.Succeeded ? File(result.Data.Bytes, "text/csv; charset=utf-8", result.Data.FileName) : FromResult(result);
    }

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

    [HttpGet("orders/{id:long}")]
    [HttpGet("orders/{id:long}/pick-list")]
    [RequirePermission(Permissions.ProductionView)]
    public async Task<IActionResult> PickList(long id, CancellationToken ct) => FromResult(await _prod.GetPickListAsync(id, ct));

    [HttpPost("orders/{id:long}/start")]
    [RequirePermission(Permissions.ProductionManage)]
    public async Task<IActionResult> StartOrder(long id, CancellationToken ct) => FromResult(await _prod.StartOrderAsync(id, CurrentUserId, ct));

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

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveSupplierRequest req, CancellationToken ct) => FromResult(await _proc.UpdateSupplierAsync(id, req, ct));
}

[Route("api/purchase-orders")]
public sealed class PurchaseOrdersController : BaseApiController
{
    private readonly ProcurementService _proc;
    public PurchaseOrdersController(ProcurementService proc) => _proc = proc;

    [HttpGet]
    [RequirePermission(Permissions.ProcurementView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _proc.ListPurchaseOrdersAsync(ct));

    [HttpGet("{id:long}/items")]
    [RequirePermission(Permissions.ProcurementView)]
    public async Task<IActionResult> Items(long id, CancellationToken ct) => FromResult(await _proc.ListItemsAsync(id, ct));

    [HttpPost]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderRequest req, CancellationToken ct) => FromResult(await _proc.CreatePurchaseOrderAsync(req, CurrentUserId, ct));

    [HttpPost("{id:long}/cancel")]
    [RequirePermission(Permissions.ProcurementManage)]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct) => FromResult(await _proc.CancelOrderAsync(id, ct));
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
