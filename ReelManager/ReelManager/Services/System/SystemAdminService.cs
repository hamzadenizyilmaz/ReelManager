using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.System;

public sealed class CreateUserRequest
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required] public string FirstName { get; set; } = string.Empty;
    [Required] public string LastName { get; set; } = string.Empty;
    [Required, MinLength(10)] public string Password { get; set; } = string.Empty;
    public string RoleName { get; set; } = "Engineer";
    public bool MustChangePassword { get; set; }
}

public sealed class CreateApiKeyRequest
{
    [Required] public string Name { get; set; } = string.Empty;
    public string[] Scopes { get; set; } = new[] { Permissions.ComponentsView, Permissions.InventoryView };
    public DateTime? ExpiresAt { get; set; }
}

public sealed class CreateWebhookRequest
{
    [Required] public string Name { get; set; } = string.Empty;
    [Required, Url] public string Url { get; set; } = string.Empty;
    public string[] Events { get; set; } = new[] { "stock.low", "reel.created" };
}

public sealed class UpdateSettingRequest
{
    [Required] public string SettingKey { get; set; } = string.Empty;
    public string? SettingValue { get; set; }
}

public sealed class SystemAdminService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public SystemAdminService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListUsersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT u.Id, u.Username, u.Email, u.FirstName, u.LastName, u.IsActive, u.IsLockedOut,
                     u.MfaEnabled, u.MustChangePassword, u.LastLoginAt, u.CreatedAt,
                     (SELECT STRING_AGG(r.Name, ',') FROM Roles r INNER JOIN UserRoles ur ON ur.RoleId = r.Id WHERE ur.UserId = u.Id) AS Roles
              FROM Users u ORDER BY u.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<long>> CreateUserAsync(CreateUserRequest req, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var hash = SecurityHelper.HashPassword(req.Password);
        var stamp = SecurityHelper.GenerateSecureToken(16);

        var userId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Users (Username, Email, FirstName, LastName, PasswordHash, SecurityStamp, IsActive, IsLockedOut, FailedLoginCount, MustChangePassword, MfaEnabled, Language, Theme, CreatedAt, UpdatedAt)
              VALUES (@Username, @Email, @FirstName, @LastName, @Hash, @Stamp, 1, 0, 0, @MustChange, 0, 'en', 'system', @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Username = req.Username.Trim(), Email = req.Email.Trim().ToLowerInvariant(), FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), Hash = hash, Stamp = stamp, MustChange = req.MustChangePassword ? 1 : 0, Now = now },
            scope.Transaction);

        var roleId = await scope.Connection.ExecuteScalarAsync<long?>("SELECT Id FROM Roles WHERE Name = @Name", new { Name = req.RoleName }, scope.Transaction);
        if (roleId.HasValue)
        {
            await scope.Connection.ExecuteAsync(
                "INSERT INTO UserRoles (UserId, RoleId, AssignedAt) VALUES (@UserId, @RoleId, @Now)",
                new { UserId = userId, RoleId = roleId.Value, Now = now }, scope.Transaction);
        }

        await scope.CommitAsync(ct);
        return Created(userId, "User created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListRolesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT r.*, (SELECT COUNT(1) FROM RolePermissions rp WHERE rp.RoleId = r.Id) AS PermissionCount,
                     (SELECT COUNT(1) FROM UserRoles ur WHERE ur.RoleId = r.Id) AS UserCount
              FROM Roles r ORDER BY r.Id")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListPermissionsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT * FROM Permissions ORDER BY Module, Code")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateApiKeyAsync(long userId, CreateApiKeyRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var plainKey = $"rmk_{SecurityHelper.GenerateSecureToken(32)}";
        var prefix = plainKey[..12];
        var hash = SecurityHelper.Sha256Hex(plainKey);
        var now = DateTime.UtcNow;

        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO ApiKeys (UserId, Name, KeyPrefix, KeyHash, ScopesJson, IsActive, ExpiresAt, CreatedAt)
              VALUES (@UserId, @Name, @Prefix, @Hash, @Scopes, 1, @Exp, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { UserId = userId, Name = req.Name.Trim(), Prefix = prefix, Hash = hash, Scopes = JsonSerializer.Serialize(req.Scopes), Exp = req.ExpiresAt, Now = now });
        return Created<object>(new { Id = id, req.Name, KeyPrefix = prefix, ApiKey = plainKey, Note = "Store this API key securely; it will not be shown again." }, "API key created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListApiKeysAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT k.Id, k.Name, k.KeyPrefix, k.ScopesJson, k.IsActive, k.ExpiresAt, k.LastUsedAt, k.CreatedAt, u.Username
              FROM ApiKeys k INNER JOIN Users u ON u.Id = k.UserId ORDER BY k.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult> RevokeApiKeyAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("UPDATE ApiKeys SET IsActive = 0 WHERE Id = @Id", new { Id = id });
        return Success("API key revoked.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListWebhooksAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT Id, Name, Url, EventsJson, IsActive, CreatedAt, UpdatedAt FROM Webhooks ORDER BY CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<long>> CreateWebhookAsync(long userId, CreateWebhookRequest req, CancellationToken ct)
    {
        var (safe, reason) = await SecurityHelper.ValidateExternalUrlAsync(req.Url, ct);
        if (!safe) return Failure<long>("UNSAFE_WEBHOOK_URL", reason ?? "Webhook URL blocked by SSRF policy.", 422);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Webhooks (Name, Url, EventsJson, IsActive, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@Name, @Url, @Events, 1, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Name = req.Name.Trim(), Url = req.Url.Trim(), Events = JsonSerializer.Serialize(req.Events), UserId = userId, Now = now });
        return Created(id, "Webhook created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListAuditLogsAsync(int limit, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT TOP (@Limit) a.*, u.Username FROM AuditLogs a LEFT JOIN Users u ON u.Id = a.UserId ORDER BY a.CreatedAt DESC",
            new { Limit = Math.Clamp(limit, 1, 500) })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListSecurityEventsAsync(int limit, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT TOP (@Limit) s.*, u.Username FROM SecurityEvents s LEFT JOIN Users u ON u.Id = s.UserId ORDER BY s.CreatedAt DESC",
            new { Limit = Math.Clamp(limit, 1, 500) })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListSettingsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<dynamic>("SELECT Id, Category, SettingKey, SettingValue, IsSecret, UpdatedAt FROM Settings ORDER BY Category, SettingKey")).ToList();
        var masked = rows.Select(r => (object)new
        {
            Id = (long)r.Id,
            Category = (string)r.Category,
            SettingKey = (string)r.SettingKey,
            SettingValue = Convert.ToInt32(r.IsSecret) == 1 ? "********" : (string?)r.SettingValue,
            IsSecret = Convert.ToInt32(r.IsSecret) == 1,
            UpdatedAt = r.UpdatedAt
        }).ToList();
        return Success<IReadOnlyList<object>>(masked);
    }

    public async Task<ServiceResult> UpdateSettingsAsync(IEnumerable<UpdateSettingRequest> updates, long? userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var item in updates)
        {
            await conn.ExecuteAsync(
                "UPDATE Settings SET SettingValue = @Val, UpdatedBy = @UserId, UpdatedAt = @Now WHERE SettingKey = @Key",
                new { Val = item.SettingValue, UserId = userId, Now = now, Key = item.SettingKey });
        }
        return Success("Settings updated.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListNotificationsAsync(long userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            "SELECT TOP 100 * FROM Notifications WHERE UserId = @UserId OR UserId IS NULL ORDER BY CreatedAt DESC",
            new { UserId = userId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult> MarkNotificationReadAsync(long userId, long notificationId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            "UPDATE Notifications SET IsRead = 1, ReadAt = @Now WHERE Id = @Id AND (UserId = @UserId OR UserId IS NULL)",
            new { Now = DateTime.UtcNow, Id = notificationId, UserId = userId });
        return Success("Marked as read.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListIntegrationsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT * FROM IntegrationProviders ORDER BY Priority")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}
