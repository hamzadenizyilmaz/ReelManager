using ReelManager.DTOs;
using ReelManager.Services.Installer;

namespace ReelManager.Controllers.Installer;

[Route("api/installer")]
[AllowAnonymous]
public sealed class InstallerController : BaseApiController
{
    private readonly InstallerService _installer;

    public InstallerController(InstallerService installer)
    {
        _installer = installer;
    }

    [HttpGet("status")]
    public IActionResult GetStatus() =>
        Ok(ApiResponse<InstallerStatusDto>.Ok(_installer.GetStatus(), correlationId: CorrelationId));

    [HttpGet("requirements")]
    public IActionResult GetRequirements()
    {
        var status = _installer.GetStatus();
        if (status.IsLocked)
            return StatusCode(403, new ErrorResponse { Status = 403, Code = "INSTALLER_LOCKED", Title = "Installer Locked", Detail = "ReelManager is already installed.", CorrelationId = CorrelationId });

        return Ok(ApiResponse<SystemRequirementsDto>.Ok(_installer.CheckRequirements(), correlationId: CorrelationId));
    }

    [HttpPost("database/test")]
    public async Task<IActionResult> TestDatabase([FromBody] DatabaseConfigRequest request, CancellationToken ct)
    {
        var result = await _installer.TestDatabaseAsync(request, bypassTokenCheck: false, ct);
        return FromResult(result);
    }

    [HttpPost("configure")]
    public async Task<IActionResult> Configure([FromBody] DatabaseConfigRequest request, CancellationToken ct)
    {
        var result = await _installer.TestDatabaseAsync(request, bypassTokenCheck: false, ct);
        return FromResult(result);
    }

    [HttpPost("install")]
    public async Task<IActionResult> Install([FromBody] InstallExecuteRequest request, CancellationToken ct)
    {
        var result = await _installer.ExecuteInstallAsync(request, bypassTokenCheck: false, ct);
        return FromResult(result);
    }
}
