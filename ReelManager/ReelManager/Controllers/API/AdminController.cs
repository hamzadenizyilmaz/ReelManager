using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Backup;
using ReelManager.Services.Database;
using ReelManager.Services.System;
using ReelManager.Services.Updates;
using ReelManager.Services.Operations;
using ReelManager.Services.Webhooks;

namespace ReelManager.Controllers.API;

[Route("api/users")]
[RequirePermission(Permissions.UsersManage)]
public sealed class UsersController : BaseApiController
{
    private readonly SystemAdminService _admin;
    private readonly UserAdminService _accounts;
    public UsersController(SystemAdminService admin, UserAdminService accounts) => (_admin, _accounts) = (admin, accounts);

    public sealed record ActiveState(bool IsActive);

    [HttpPut("{userId:long}")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Update(long userId, [FromBody] UserEdit edit, CancellationToken ct) => FromResult(await _accounts.UpdateAsync(CurrentUserId!.Value, userId, edit, ct));

    [HttpPut("{userId:long}/active")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> SetActive(long userId, [FromBody] ActiveState state, CancellationToken ct) => FromResult(await _accounts.SetActiveAsync(CurrentUserId!.Value, userId, state.IsActive, ct));

    [HttpPost("{userId:long}/unlock")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Unlock(long userId, CancellationToken ct) => FromResult(await _accounts.UnlockAsync(CurrentUserId!.Value, userId, ct));

    [HttpPost("{userId:long}/password")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> ResetPassword(long userId, [FromBody] TemporaryPassword request, CancellationToken ct) => FromResult(await _accounts.ResetPasswordAsync(CurrentUserId!.Value, userId, request.Password, ct));

    [HttpPost("{userId:long}/mfa/reset")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> ResetMfa(long userId, CancellationToken ct) => FromResult(await _accounts.ResetMfaAsync(CurrentUserId!.Value, userId, ct));

    [HttpDelete("{userId:long}/sessions")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> EndSessions(long userId, CancellationToken ct) => FromResult(await _accounts.EndSessionsAsync(CurrentUserId!.Value, userId, ct));

    [HttpGet("sessions")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Sessions(CancellationToken ct) => FromResult(await _accounts.ListSessionsAsync(ct));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListUsersAsync(ct));

    [HttpPut("{userId:long}/role")]
    [RequirePermission(Permissions.RolesManage)]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> AssignRole(long userId, [FromBody] RoleAssignment request, CancellationToken ct) =>
        CurrentUserId is long actor ? FromResult(await _admin.AssignRoleAsync(actor, userId, request, ct)) : Forbid();

    [HttpPost]
    [Authorize(Policy = "UserSession")]
    [RequirePermission(Permissions.RolesManage)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest req, CancellationToken ct) =>
        CurrentUserId is long actor ? FromResult(await _admin.CreateUserAsync(req, actor, ct)) : Forbid();
}

[Route("api/roles")]
[RequirePermission(Permissions.RolesManage)]
public sealed class RolesController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public RolesController(SystemAdminService admin) => _admin = admin;

    [HttpPost]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> Create([FromBody] RoleEdit request, CancellationToken ct) =>
        FromResult(await _admin.SaveRoleAsync(null, request, ct));

    [HttpPut("{id:long}")]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> Edit(long id, [FromBody] RoleEdit request, CancellationToken ct) =>
        FromResult(await _admin.SaveRoleAsync(id, request, ct));

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => FromResult(await _admin.DeleteRoleAsync(id, ct));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListRolesAsync(ct));
}

[Route("api/permissions")]
[RequirePermission(Permissions.RolesManage)]
public sealed class PermissionsController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public PermissionsController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListPermissionsAsync(ct));
}

[Route("api/api-keys")]
[RequirePermission(Permissions.ApiKeysManage)]
[Authorize(Policy = "UserSession")]
public sealed class ApiKeysController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public ApiKeysController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListApiKeysAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateApiKeyRequest req, CancellationToken ct) => FromResult(await _admin.CreateApiKeyAsync(CurrentUserId!.Value, req, ct));

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Revoke(long id, CancellationToken ct) => FromResult(await _admin.RevokeApiKeyAsync(id, ct));
}

[Route("api/webhooks")]
[RequirePermission(Permissions.WebhooksManage)]
public sealed class WebhooksController : BaseApiController
{
    private readonly WebhookService _hooks;
    public WebhooksController(WebhookService hooks) => _hooks = hooks;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _hooks.ListAsync(ct));

    [HttpGet("events")]
    public IActionResult Events() => FromResult(ServiceResult<IReadOnlyList<string>>.Ok(WebhookEvents.All));

    [HttpGet("deliveries")]
    public async Task<IActionResult> Deliveries([FromQuery] long? webhookId, [FromQuery] bool failedOnly, CancellationToken ct) => FromResult(await _hooks.DeliveriesAsync(webhookId, failedOnly, ct));

    [HttpPost]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Create([FromBody] SaveWebhookRequest req, CancellationToken ct) => FromResult(await _hooks.CreateAsync(CurrentUserId!.Value, req, ct));

    [HttpPut("{id:long}")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Update(long id, [FromBody] SaveWebhookRequest req, CancellationToken ct) => FromResult(await _hooks.UpdateAsync(id, req, ct));

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => FromResult(await _hooks.DeleteAsync(id, ct));

    [HttpPost("{id:long}/test")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Test(long id, CancellationToken ct) => FromResult(await _hooks.TestAsync(id, ct));
}

[Route("api/audit")]
[RequirePermission(Permissions.AuditView)]
public sealed class AuditController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public AuditController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> AuditLogs([FromQuery] AuditFilter filter, CancellationToken ct) => FromResult(await _admin.ListAuditLogsAsync(filter, ct));

    [HttpGet("security")]
    public async Task<IActionResult> SecurityEvents([FromQuery] int limit = 100, CancellationToken ct = default) => FromResult(await _admin.ListSecurityEventsAsync(limit, ct));
}

[Route("api/settings")]
[RequirePermission(Permissions.SettingsManage)]
public sealed class SettingsController : BaseApiController
{
    private readonly IAppSettingsService _settings;
    public SettingsController(IAppSettingsService settings) => _settings = settings;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var entries = await _settings.GetMaskedSettingsAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<MaskedSettingEntry>>.Ok(entries, correlationId: CorrelationId));
    }

    [HttpPut]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Update([FromBody] List<UpdateSettingRequest> updates, CancellationToken ct)
    {
        if (updates.Any(u => u?.SettingKey is null)) return FromResult(ServiceResult.Fail("BAD_REQUEST", "Every item needs a setting key.", 400));
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in updates)
            dict[item.SettingKey] = item.SettingValue;

        var res = await _settings.UpdateSettingsAsync(dict, ct);
        if (!res.Succeeded) return FromResult(ServiceResult.Fail("SETTING_INVALID", "Settings were not saved.", 422));
        return Ok(ApiResponse<SettingsPatchResult>.Ok(res, res.RestartRequired ? "Settings saved. Restart required for some changes." : "Settings saved to appsettings.json.", CorrelationId));
    }
}

[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public NotificationsController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListNotificationsAsync(CurrentUserId!.Value,
        User.IsInRole("SuperAdmin") || User.HasClaim("perm", Permissions.InventoryView), ct));

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct) => FromResult(await _admin.MarkNotificationReadAsync(CurrentUserId!.Value, id, ct));
}

[Route("api/integrations")]
[RequirePermission(Permissions.IntegrationsView)]
public sealed class IntegrationsController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public IntegrationsController(SystemAdminService admin) => _admin = admin;

    [HttpPut("{id:long}")]
    [Authorize(Policy = "UserSession")]
    [RequirePermission(Permissions.IntegrationsManage)]
    public async Task<IActionResult> Update(long id, [FromBody] SystemAdminService.ProviderOptions options, CancellationToken ct) =>
        FromResult(await _admin.UpdateProviderAsync(id, options, ct));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListIntegrationsAsync(ct));
}

[Route("api/backup")]
[RequirePermission(Permissions.BackupManage)]
public sealed class BackupController : BaseApiController
{
    private readonly BackupService _backup;
    public BackupController(BackupService backup) => _backup = backup;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _backup.ListBackupsAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(CancellationToken ct) => FromResult(await _backup.CreateBackupAsync(CurrentUserId, ct));

    [HttpGet("{id:long}/download")]
    public async Task<IActionResult> Download(long id, CancellationToken ct)
    {
        var res = await _backup.GetBackupFileAsync(id, ct);
        if (!res.Succeeded) return FromResult(res);
        return File(res.Data.Stream, "application/octet-stream", res.Data.FileName);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) => FromResult(await _backup.DeleteBackupAsync(id, ct));

    [HttpPost("{id:long}/verify")]
    public async Task<IActionResult> Verify(long id, CancellationToken ct) => FromResult(await _backup.VerifyBackupAsync(id, ct));

    public sealed record RestoreRequest(string? CurrentPassword);

    [HttpPost("{id:long}/restore")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> Restore([FromServices] MaintenanceGate gate, [FromBody] RestoreRequest request, long id, [FromHeader(Name = "X-Confirm-Restore")] string? confirmation, CancellationToken ct)
    {
        if (confirmation != $"RESTORE-{id}")
            return FromResult(ServiceResult.Fail("RESTORE_CONFIRMATION", "Explicit restore confirmation required.", 400));
        if (CurrentUserId is not long actor || !await _backup.ConfirmOperatorAsync(actor, request.CurrentPassword ?? "", ct))
            return FromResult(ServiceResult.Fail("INVALID_PASSWORD", "Incorrect password.", 400));
        if (!await gate.TryPromoteAsync(TimeSpan.FromSeconds(15), ct))
            return FromResult(ServiceResult.Fail("MAINTENANCE_BUSY", "Stop other requests before restoring.", 503));
        return FromResult(await _backup.ValidateAndRestoreBackupAsync(id, ct));
    }
}

[Route("api/updates")]
[RequirePermission(Permissions.UpdatesManage)]
public sealed class UpdatesController : BaseApiController
{
    private readonly UpdateCenterService _updates;
    public UpdatesController(UpdateCenterService updates) => _updates = updates;

    [HttpGet]
    [HttpGet("check")]
    public async Task<IActionResult> Check(CancellationToken ct) => FromResult(await _updates.CheckForUpdatesAsync(ct));
}

[Route("api/migration")]
[RequirePermission(Permissions.MigrationRun)]
public sealed class MigrationController : BaseApiController
{
    private readonly LegacyMigrationService _migration;
    public MigrationController(LegacyMigrationService migration) => _migration = migration;

    [HttpPost("legacy")]
    public async Task<IActionResult> RunLegacy([FromBody] LegacyMigrationRequest req, CancellationToken ct) => FromResult(await _migration.RunAsync(req, CurrentUserId, ct));
}

[Route("api/system")]
public sealed class SystemController : BaseApiController
{
    private readonly IAppSettingsService _settings;
    private readonly IDatabaseSchemaManager _schema;

    public SystemController(IAppSettingsService settings, IDatabaseSchemaManager schema)
    {
        _settings = settings;
        _schema = schema;
    }

    [HttpGet("health")]
    [AllowAnonymous]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var ready = !_settings.IsInstalled || (await _schema.GetSchemaStatusAsync(ct)).IsInstalled;
        return StatusCode(ready ? 200 : 503, ApiResponse<object>.Ok(new
        {
            Status = !ready ? "Unavailable" : _settings.IsInstalled ? "Healthy" : "Setup"
        }, correlationId: CorrelationId));
    }

    [HttpGet("version")]
    [AllowAnonymous]
    public IActionResult Version() =>
        Ok(ApiResponse<object>.Ok(new
        {
            Product = _settings.Application.Name,
            Version = _settings.Application.Version,
            License = "AGPL-3.0"
        }, correlationId: CorrelationId));

    [HttpGet]
    [RequirePermission(Permissions.SystemHealthView)]
    public async Task<IActionResult> Info([FromServices] HealthService health, CancellationToken ct) => FromResult(await health.SnapshotAsync(ct));

    [HttpGet("errors")]
    [Authorize]
    public IActionResult Errors() => FromResult(ServiceResult<IReadOnlyList<ErrorDefinition>>.Ok(ErrorCatalog.Entries));

    [HttpPost("maintenance")]
    [Authorize(Policy = "UserSession")]
    [RequirePermission(Permissions.SettingsManage)]
    public async Task<IActionResult> RunMaintenance([FromServices] MaintenanceService maintenance, [FromServices] JobMonitor jobs, CancellationToken ct) =>
        await maintenance.RunAsync(ct) ? FromResult(ServiceResult<IReadOnlyList<JobState>>.Ok(jobs.States)) : FailureResponse("MAINTENANCE_BUSY", 503);

    [HttpPost("migrations")]
    [Authorize(Policy = "UserSession", Roles = "SuperAdmin")]
    public async Task<IActionResult> ApplyMigrations([FromServices] HealthService health, [FromServices] MaintenanceGate gate, CancellationToken ct) =>
        await gate.TryPromoteAsync(TimeSpan.FromSeconds(15), ct) ? FromResult(await health.ApplyMigrationsAsync(ct)) : FailureResponse("MAINTENANCE_BUSY", 503);
}
