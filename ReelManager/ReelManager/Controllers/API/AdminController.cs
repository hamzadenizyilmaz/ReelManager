using System.Runtime.InteropServices;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Backup;
using ReelManager.Services.Database;
using ReelManager.Services.System;
using ReelManager.Services.Updates;

namespace ReelManager.Controllers.API;

[Route("api/users")]
[RequirePermission(Permissions.UsersManage)]
public sealed class UsersController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public UsersController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListUsersAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest req, CancellationToken ct) => FromResult(await _admin.CreateUserAsync(req, ct));
}

[Route("api/roles")]
[RequirePermission(Permissions.RolesManage)]
public sealed class RolesController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public RolesController(SystemAdminService admin) => _admin = admin;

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
    private readonly SystemAdminService _admin;
    public WebhooksController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListWebhooksAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateWebhookRequest req, CancellationToken ct) => FromResult(await _admin.CreateWebhookAsync(CurrentUserId!.Value, req, ct));
}

[Route("api/audit")]
[RequirePermission(Permissions.AuditView)]
public sealed class AuditController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public AuditController(SystemAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<IActionResult> AuditLogs([FromQuery] int limit = 100, CancellationToken ct = default) => FromResult(await _admin.ListAuditLogsAsync(limit, ct));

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
    public async Task<IActionResult> Update([FromBody] List<UpdateSettingRequest> updates, CancellationToken ct)
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in updates)
            dict[item.SettingKey] = item.SettingValue;

        var res = await _settings.UpdateSettingsAsync(dict, ct);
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
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await _admin.ListNotificationsAsync(CurrentUserId!.Value, ct));

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct) => FromResult(await _admin.MarkNotificationReadAsync(CurrentUserId!.Value, id, ct));
}

[Route("api/integrations")]
[RequirePermission(Permissions.IntegrationsView)]
public sealed class IntegrationsController : BaseApiController
{
    private readonly SystemAdminService _admin;
    public IntegrationsController(SystemAdminService admin) => _admin = admin;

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
        return PhysicalFile(res.Data.FilePath, "application/zip", res.Data.FileName);
    }

    [HttpPost("{id:long}/restore")]
    public async Task<IActionResult> Restore(long id, CancellationToken ct) =>
        FromResult(await _backup.ValidateAndRestoreBackupAsync(id, ct));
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
    public async Task<IActionResult> RunLegacy([FromBody] LegacyMigrationRequest req, CancellationToken ct) => FromResult(await _migration.RunAsync(req, ct));
}

[Route("api/system")]
public sealed class SystemController : BaseApiController
{
    private static readonly DateTime StartedAtUtc = DateTime.UtcNow;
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
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var schema = await _schema.GetSchemaStatusAsync(ct);
        sw.Stop();
        return Ok(ApiResponse<object>.Ok(new
        {
            Status = "Healthy",
            Installed = _settings.IsInstalled,
            DatabaseEngine = "Microsoft SQL Server",
            DatabaseConfigured = schema.IsConfigured,
            DatabaseReady = schema.IsInstalled,
            DatabaseName = schema.DatabaseName,
            ServerVersion = schema.ServerVersion,
            ServerEdition = schema.ServerEdition,
            CompatibilityLevel = schema.CompatibilityLevel,
            SchemaVersion = schema.CurrentVersion,
            ConnectionLatencyMs = sw.ElapsedMilliseconds,
            Version = _settings.Application.Version,
            UptimeSeconds = (long)(DateTime.UtcNow - StartedAtUtc).TotalSeconds
        }, correlationId: CorrelationId));
    }

    [HttpGet("version")]
    [AllowAnonymous]
    public IActionResult Version() =>
        Ok(ApiResponse<object>.Ok(new
        {
            Product = _settings.Application.Name,
            Version = _settings.Application.Version,
            License = "AGPL-3.0",
            Runtime = RuntimeInformation.FrameworkDescription,
            Os = RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.OSArchitecture.ToString()
        }, correlationId: CorrelationId));

    [HttpGet]
    [RequirePermission(Permissions.SystemHealthView)]
    public async Task<IActionResult> Info(CancellationToken ct)
    {
        var schema = await _schema.GetSchemaStatusAsync(ct);
        return Ok(ApiResponse<object>.Ok(new
        {
            Product = _settings.Application.Name,
            Version = _settings.Application.Version,
            Runtime = RuntimeInformation.FrameworkDescription,
            Os = RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
            UptimeSeconds = (long)(DateTime.UtcNow - StartedAtUtc).TotalSeconds,
            Schema = schema
        }, correlationId: CorrelationId));
    }
}
