using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Tools;

namespace ReelManager.Controllers.API;

[Route("api/barcode")]
public sealed class BarcodeController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public BarcodeController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet("lookup")]
    [RequirePermission(Permissions.ToolsBarcode)]
    public async Task<IActionResult> Lookup([FromQuery] string? code, CancellationToken ct) =>
        FromResult(await _tools.LookupBarcodeAsync(code, ct));

    [HttpGet("qr")]
    [RequirePermission(Permissions.ToolsBarcode)]
    public IActionResult QrPng([FromQuery] string? content, [FromQuery] int ppm = 6)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > 512)
            return FailureResponse("INVALID_QR_CONTENT", 400);

        var png = _tools.GenerateQrPng(content, ppm);
        return File(png, "image/png");
    }
}

[Route("api/labels")]
public sealed class LabelsController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public LabelsController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet("templates")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> Templates(CancellationToken ct) =>
        FromResult(await _tools.ListLabelTemplatesAsync(ct));

    [HttpGet("zpl/reel/{reelId:long}")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> ReelZpl(long reelId, [FromQuery] long? templateId, CancellationToken ct) =>
        FromResult(await _tools.RenderZplAsync("Reel", reelId, templateId, ct));

    [HttpGet("zpl/component/{id:long}")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> ComponentZpl(long id, [FromQuery] long? templateId, CancellationToken ct) => FromResult(await _tools.RenderZplAsync("Component", id, templateId, ct));

    [HttpGet("zpl/location/{id:long}")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> LocationZpl(long id, [FromQuery] long? templateId, CancellationToken ct) => FromResult(await _tools.RenderZplAsync("Location", id, templateId, ct));

    [HttpPost("templates")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> CreateTemplate([FromBody] SaveLabelTemplateRequest req, CancellationToken ct) => FromResult(await _tools.SaveLabelTemplateAsync(null, req, ct));

    [HttpPut("templates/{id:long}")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> UpdateTemplate(long id, [FromBody] SaveLabelTemplateRequest req, CancellationToken ct) => FromResult(await _tools.SaveLabelTemplateAsync(id, req, ct));

    [HttpDelete("templates/{id:long}")]
    [RequirePermission(Permissions.ToolsLabels)]
    public async Task<IActionResult> DeleteTemplate(long id, CancellationToken ct) => FromResult(await _tools.DeleteLabelTemplateAsync(id, ct));
}

[Route("api/export")]
public sealed class ExportController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public ExportController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet("components")]
    [RequirePermission(Permissions.ToolsExport)]
    public async Task<IActionResult> ExportComponents([FromQuery] string format = "csv", CancellationToken ct = default)
    {
        var result = await _tools.ExportComponentsAsync(format, ct);
        return result.Succeeded ? File(result.Data.Bytes, result.Data.ContentType, result.Data.FileName) : FromResult(result);
    }
}

[Route("api/reports")]
public sealed class ReportsController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public ReportsController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet("{reportType}")]
    [RequirePermission(Permissions.ReportsView)]
    public async Task<IActionResult> Generate(string reportType, CancellationToken ct) =>
        FromResult(await _tools.GenerateReportAsync(reportType, ct));

    [HttpGet("{reportType}/export")]
    [RequirePermission(Permissions.ReportsView)]
    [RequirePermission(Permissions.ToolsExport)]
    public async Task<IActionResult> Export(string reportType, CancellationToken ct)
    {
        var result = await _tools.ExportReportAsync(reportType, ct);
        return result.Succeeded ? File(result.Data.Bytes, "text/csv; charset=utf-8", result.Data.FileName) : FromResult(result);
    }
}

[Route("api/component-search")]
public sealed class ComponentSearchController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public ComponentSearchController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet]
    [RequirePermission(Permissions.IntegrationsView)]
    public async Task<IActionResult> Search([FromQuery] string? q, CancellationToken ct) =>
        FromResult(await _tools.SearchExternalProvidersAsync(q, ct));
}
