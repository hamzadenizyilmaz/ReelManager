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
}
