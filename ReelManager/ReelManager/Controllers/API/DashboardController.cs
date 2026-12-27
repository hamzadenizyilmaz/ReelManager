using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Dashboard;

namespace ReelManager.Controllers.API;

[Route("api/dashboard")]
[RequirePermission(Permissions.DashboardView)]
public sealed class DashboardController : BaseApiController
{
    private readonly DashboardService _dashboard;

    public DashboardController(DashboardService dashboard) => _dashboard = dashboard;

    [HttpGet]
    [HttpGet("statistics")]
    public async Task<IActionResult> GetStatistics([FromQuery] long? warehouseId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        var result = await _dashboard.GetStatisticsAsync(warehouseId, days, ct);
        return FromResult(result);
    }

    [HttpGet("activity")]
    public async Task<IActionResult> GetActivity([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var result = await _dashboard.GetRecentActivityAsync(limit,
            User.IsInRole("SuperAdmin") || User.HasClaim("perm", Permissions.AuditView) ? null : CurrentUserId, ct);
        return FromResult(result);
    }
}
