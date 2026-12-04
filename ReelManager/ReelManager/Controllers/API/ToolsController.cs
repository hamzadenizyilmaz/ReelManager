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
    public async Task<IActionResult> Lookup([FromQuery] string code, CancellationToken ct) =>
        FromResult(await _tools.LookupBarcodeAsync(code, ct));

    [HttpGet("qr")]
    [RequirePermission(Permissions.ToolsBarcode)]
    public IActionResult QrPng([FromQuery] string content, [FromQuery] int ppm = 6)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > 512)
            return BadRequest(new ErrorResponse { Status = 400, Code = "INVALID_QR_CONTENT", Title = "Invalid QR Content", Detail = "Content must be 1..512 characters.", CorrelationId = CorrelationId });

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
        FromResult(await _tools.RenderZplForReelAsync(reelId, templateId, ct));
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
        var (bytes, contentType, fileName) = await _tools.ExportComponentsAsync(format, ct);
        return File(bytes, contentType, fileName);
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
}

[Route("api/component-search")]
public sealed class ComponentSearchController : BaseApiController
{
    private readonly ToolsAndReportingService _tools;
    public ComponentSearchController(ToolsAndReportingService tools) => _tools = tools;

    [HttpGet]
    [RequirePermission(Permissions.IntegrationsView)]
    public async Task<IActionResult> Search([FromQuery] string q, CancellationToken ct) =>
        FromResult(await _tools.SearchExternalProvidersAsync(q, ct));
}
