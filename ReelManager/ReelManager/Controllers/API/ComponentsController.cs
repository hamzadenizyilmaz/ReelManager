using ReelManager.DTOs;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Components;

namespace ReelManager.Controllers.API;

[Route("api/components")]
public sealed class ComponentsController : BaseApiController
{
    private readonly ComponentService _components;

    public ComponentsController(ComponentService components) => _components = components;

    [HttpGet]
    [HttpGet("search")]
    [RequirePermission(Permissions.ComponentsView)]
    public async Task<IActionResult> List([FromQuery] ComponentFilterRequest filter, CancellationToken ct) =>
        FromResult(await _components.ListAsync(filter, ct));

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ComponentsView)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct) =>
        FromResult(await _components.GetByIdAsync(id, ct));

    [HttpPost]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Create([FromBody] SaveComponentRequest request, CancellationToken ct) =>
        FromResult(await _components.CreateAsync(request, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveComponentRequest request, CancellationToken ct) =>
        FromResult(await _components.UpdateAsync(id, request, ct));

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.ComponentsDelete)]
    public async Task<IActionResult> Archive(long id, CancellationToken ct) =>
        FromResult(await _components.ArchiveAsync(id, ct));

    [HttpPut("{id:long}/attributes")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> SaveAttributes(long id, [FromBody] List<SaveAttributeItem> attributes, CancellationToken ct) =>
        FromResult(await _components.SaveAttributesAsync(id, attributes, ct));

    [HttpPost("{id:long}/alternatives")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> AddAlternative(long id, [FromBody] AddAlternativeRequest request, CancellationToken ct) =>
        FromResult(await _components.AddAlternativeAsync(id, request, ct));

    [HttpPost("{id:long}/datasheets")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> AddDatasheet(long id, [FromBody] AddDatasheetRequest request, CancellationToken ct) =>
        FromResult(await _components.AddDatasheetAsync(id, request, ct));

    [HttpDelete("{id:long}/alternatives/{linkId:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> RemoveAlternative(long id, long linkId, CancellationToken ct) => FromResult(await _components.RemoveLinkAsync(id, linkId, false, ct));

    [HttpDelete("{id:long}/datasheets/{linkId:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> RemoveDatasheet(long id, long linkId, CancellationToken ct) => FromResult(await _components.RemoveLinkAsync(id, linkId, true, ct));
}

[Route("api/categories")]
public sealed class CategoriesController : BaseApiController
{
    private readonly ComponentService _components;
    public CategoriesController(ComponentService components) => _components = components;

    [HttpGet]
    [RequirePermission(Permissions.ComponentsView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _components.ListCategoriesAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Create([FromBody] SaveCategoryRequest request, CancellationToken ct) => FromResult(await _components.CreateCategoryAsync(request, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveCategoryRequest request, CancellationToken ct) => FromResult(await _components.UpdateCategoryAsync(id, request, ct));
}

[Route("api/manufacturers")]
public sealed class ManufacturersController : BaseApiController
{
    private readonly ComponentService _components;
    public ManufacturersController(ComponentService components) => _components = components;

    [HttpGet]
    [RequirePermission(Permissions.ComponentsView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _components.ListManufacturersAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Create([FromBody] SaveManufacturerRequest request, CancellationToken ct) => FromResult(await _components.CreateManufacturerAsync(request, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SaveManufacturerRequest request, CancellationToken ct) => FromResult(await _components.UpdateManufacturerAsync(id, request, ct));
}

[Route("api/packages")]
public sealed class PackagesController : BaseApiController
{
    private readonly ComponentService _components;
    public PackagesController(ComponentService components) => _components = components;

    [HttpGet]
    [RequirePermission(Permissions.ComponentsView)]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _components.ListPackagesAsync(ct));

    [HttpPost]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Create([FromBody] SavePackageRequest request, CancellationToken ct) => FromResult(await _components.CreatePackageAsync(request, ct));

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.ComponentsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SavePackageRequest request, CancellationToken ct) => FromResult(await _components.UpdatePackageAsync(id, request, ct));
}

[Route("api/import")]
[RequirePermission(Permissions.ToolsImport)]
[RequirePermission(Permissions.ComponentsManage)]
[RequirePermission(Permissions.InventoryOperate)]
public sealed class ImportController(ComponentImportService importer) : BaseApiController
{
    [HttpPost("components")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2200000)]
    public async Task<IActionResult> Import(IFormFile file, [FromForm] long warehouseId, CancellationToken ct)
    {
        var result = await importer.ImportAsync(file, warehouseId, CurrentUserId, ct);
        return FromResult(result);
    }
}
